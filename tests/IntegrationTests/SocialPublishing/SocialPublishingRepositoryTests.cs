using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Abstractions;
using FluentAssertions;
using IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SocialPublishing.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using SocialPublishing.Domain.Approvals;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Connections.Events;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Planning;
using SocialPublishing.Domain.Posts;
using SocialPublishing.Domain.Publications;
using SocialPublishing.Infrastructure.Persistence;
using SocialPublishing.Infrastructure.Persistence.Repositories;

namespace IntegrationTests.SocialPublishing;

/// <summary>
/// Testes de integração dos repositórios e unit of work do SocialPublishing.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class SocialPublishingRepositoryTests(SqlServerFixture fixture)
{
    /// <summary>
    /// Valida round-trip de conexão, post com mídia e brand voice via repositórios.
    /// </summary>
    [Fact]
    public async Task Repositories_Should_PersistAndReloadAggregates()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();

        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var connectionRepository = new OrganicConnectionRepository(accessor);
        var postRepository = new OrganicPostRepository(accessor);
        var brandVoiceRepository = new BrandVoiceRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var connection = OrganicConnection.Create(
            workspaceId,
            OrganicPlatform.TikTok,
            "tt-001",
            "TikTok Conta",
            "video.publish",
            "cipher-access",
            "cipher-refresh",
            DateTime.UtcNow.AddDays(14)).Value;

        await connectionRepository.AddAsync(connection, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var post = OrganicPost.Create(
            workspaceId,
            connection.Id,
            OrganicPlatform.TikTok,
            OrganicPostFormat.TikTokVideo,
            ContentPillar.Authority,
            "Legenda curta",
            new DateTime(2026, 6, 2, 10, 0, 0),
            "America/Sao_Paulo",
            new List<(int Width, int Height, int SortOrder)> { (1080, 1920, 0) }).Value;

        await postRepository.AddAsync(post, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var brandVoice = BrandVoiceProfile.Create(
            workspaceId,
            "Profissional",
            "Especialista",
            new[] { "https://example.com/about" },
            new[] { "barato" },
            EmojiPolicy.Sparingly,
            10,
            40,
            20,
            25,
            15).Value;

        await brandVoiceRepository.AddAsync(brandVoice, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var loadedConnection = await connectionRepository.GetByIdAsync(connection.Id, CancellationToken.None);
        loadedConnection.Should().NotBeNull();
        loadedConnection!.EncryptedAccessToken.Should().Be("cipher-access");

        var posts = await postRepository.ListByWorkspaceAsync(workspaceId, CancellationToken.None);
        posts.Should().ContainSingle();
        posts[0].Media.Should().ContainSingle();
        posts[0].Media[0].Width.Should().Be(1080);

        var profiles = await brandVoiceRepository.ListByWorkspaceAsync(workspaceId, CancellationToken.None);
        profiles.Should().ContainSingle();
        profiles[0].MandatoryLinks.Should().Contain("https://example.com/about");
        profiles[0].PillarWeights.Authority.Should().Be(40);
    }

    /// <summary>
    /// Valida cancelamento antecipado nos métodos assíncronos dos repositórios.
    /// </summary>
    [Fact]
    public async Task RepositoryMethods_Should_HonorCancellationToken()
    {
        var tenantId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var connectionRepository = new OrganicConnectionRepository(accessor);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var actGet = () => connectionRepository.GetByIdAsync(Guid.NewGuid(), cts.Token);
        var actList = () => connectionRepository.ListByWorkspaceAsync(Guid.NewGuid(), cts.Token);
        var actAdd = () => connectionRepository.AddAsync(
            OrganicConnection.Create(Guid.NewGuid(), OrganicPlatform.Instagram, "x", "x", "s", "c").Value,
            cts.Token);
        var actUpdate = () => connectionRepository.UpdateAsync(
            OrganicConnection.Create(Guid.NewGuid(), OrganicPlatform.Instagram, "x", "x", "s", "c").Value,
            cts.Token);

        await actGet.Should().ThrowAsync<OperationCanceledException>();
        await actList.Should().ThrowAsync<OperationCanceledException>();
        await actAdd.Should().ThrowAsync<OperationCanceledException>();
        await actUpdate.Should().ThrowAsync<OperationCanceledException>();

        var postRepository = new OrganicPostRepository(accessor);
        var actCountConnections = () => connectionRepository.CountByWorkspaceAsync(Guid.NewGuid(), cts.Token);
        var actCountPosts = () => postRepository.CountByWorkspaceAndStatusAsync(
            Guid.NewGuid(),
            OrganicPostStatus.Scheduled,
            cts.Token);

        await actCountConnections.Should().ThrowAsync<OperationCanceledException>();
        await actCountPosts.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>
    /// Valida métodos de contagem por workspace e status agendado.
    /// </summary>
    [Fact]
    public async Task CountMethods_Should_ReturnCorrectTotals()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var connectionRepository = new OrganicConnectionRepository(accessor);
        var postRepository = new OrganicPostRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var connection = OrganicConnection.Create(
            workspaceId,
            OrganicPlatform.Instagram,
            "ig-1",
            "Conta",
            "scope",
            "cipher").Value;
        await connectionRepository.AddAsync(connection, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var draftPost = OrganicPost.Create(
            workspaceId,
            connection.Id,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Draft post",
            new DateTime(2026, 6, 2, 10, 0, 0),
            "America/Sao_Paulo",
            new List<(int Width, int Height, int SortOrder)> { (1080, 1350, 0) }).Value;

        var scheduledPost = OrganicPost.Create(
            workspaceId,
            connection.Id,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Sale,
            "Scheduled post",
            new DateTime(2026, 6, 3, 10, 0, 0),
            "America/Sao_Paulo",
            new List<(int Width, int Height, int SortOrder)> { (1080, 1350, 0) }).Value;
        scheduledPost.SubmitForApproval().IsSuccess.Should().BeTrue();
        scheduledPost.Approve().IsSuccess.Should().BeTrue();
        scheduledPost.Schedule().IsSuccess.Should().BeTrue();

        await postRepository.AddAsync(draftPost, CancellationToken.None);
        await postRepository.AddAsync(scheduledPost, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        (await connectionRepository.CountByWorkspaceAsync(workspaceId, CancellationToken.None)).Should().Be(1);
        (await postRepository.CountByWorkspaceAndStatusAsync(workspaceId, OrganicPostStatus.Scheduled, CancellationToken.None))
            .Should().Be(1);
        (await postRepository.CountByWorkspaceAndStatusAsync(workspaceId, OrganicPostStatus.Draft, CancellationToken.None))
            .Should().Be(1);
    }

    /// <summary>
    /// Valida round-trip de mídia standalone com object key e ausência de coluna binária.
    /// </summary>
    [Fact]
    public async Task OrganicMediaAssetRepository_Should_PersistMetadataWithoutBinary()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var mediaRepository = new OrganicMediaAssetRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        const string objectKey = "organic-media/durable/test/key";
        var asset = OrganicMediaAsset.Register(
            workspaceId,
            OrganicPostFormat.FeedImage,
            OrganicMediaMimeTypes.Jpeg,
            null,
            1080,
            1080,
            objectKey).Value;

        await mediaRepository.AddAsync(asset, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var reloaded = await mediaRepository.GetByIdAsync(asset.Id, CancellationToken.None);
        reloaded.Should().NotBeNull();
        reloaded!.ObjectKey.Should().Be(objectKey);
        reloaded.AspectLabel.Should().Be(AspectRatioRules.Label11);

        await using var context = new SocialPublishingDbContext(SocialPublishingDbContext.CreateOptions(connectionString));
        var columns = context.Model.FindEntityType(typeof(OrganicMediaAsset))!.GetProperties().Select(p => p.Name).ToList();
        columns.Should().NotContain(name => name.Contains("Binary", StringComparison.OrdinalIgnoreCase));
        columns.Should().NotContain(name => name.Contains("Content", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Valida round-trip de Revise no brand voice com o mesmo identificador.
    /// </summary>
    [Fact]
    public async Task BrandVoiceRepository_Revise_Should_PersistUpdatedFieldsWithSameId()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var brandVoiceRepository = new BrandVoiceRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var profile = BrandVoiceProfile.Create(
            workspaceId,
            "Tom inicial",
            "Persona inicial",
            ["https://example.com/start"],
            ["inicial"],
            EmojiPolicy.Allowed,
            10,
            40,
            20,
            25,
            15).Value;

        await brandVoiceRepository.AddAsync(profile, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var loaded = await brandVoiceRepository.GetByWorkspaceAsync(workspaceId, CancellationToken.None);
        loaded.Should().NotBeNull();
        var id = loaded!.Id;

        loaded.Revise(
            "Tom atualizado",
            "Persona atualizada",
            ["https://example.com/updated"],
            ["atualizado"],
            EmojiPolicy.Forbidden,
            20,
            50,
            10,
            20,
            20,
            "en-US").IsSuccess.Should().BeTrue();

        await brandVoiceRepository.UpdateAsync(loaded, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var reloaded = await brandVoiceRepository.GetByWorkspaceAsync(workspaceId, CancellationToken.None);
        reloaded.Should().NotBeNull();
        reloaded!.Id.Should().Be(id);
        reloaded.Tone.Should().Be("Tom atualizado");
        reloaded.PillarWeights.Authority.Should().Be(50);
        reloaded.MandatoryLinks.Should().ContainSingle().Which.Should().Be("https://example.com/updated");
        reloaded.ForbiddenTerms.Should().Contain("atualizado");
    }

    /// <summary>
    /// Valida chave única de plano editorial e listagem por intervalo UTC de posts.
    /// </summary>
    [Fact]
    public async Task EditorialPlanGeneration_AndScheduledRange_Should_EnforceUniqueKeyAndFilterPosts()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var planRepository = new EditorialPlanGenerationRepository(accessor);
        var postRepository = new OrganicPostRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var connection = OrganicConnection.Create(
            workspaceId,
            OrganicPlatform.Instagram,
            "ig-plan",
            "Conta",
            "scope",
            "cipher").Value;
        await new OrganicConnectionRepository(accessor).AddAsync(connection, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var inside = OrganicPost.CreateEditorialDraft(
            workspaceId,
            connection.Id,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Dentro",
            new DateTime(2026, 11, 3, 10, 0, 0),
            "America/Sao_Paulo").Value;

        var outside = OrganicPost.CreateEditorialDraft(
            workspaceId,
            connection.Id,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Sale,
            "Fora",
            new DateTime(2026, 12, 1, 10, 0, 0),
            "America/Sao_Paulo").Value;

        await postRepository.AddAsync(inside, CancellationToken.None);
        await postRepository.AddAsync(outside, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var from = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2026, 11, 30, 23, 59, 59, DateTimeKind.Utc);
        var ranged = await postRepository.ListByWorkspaceScheduledRangeAsync(workspaceId, from, to, CancellationToken.None);
        ranged.Should().ContainSingle();
        ranged[0].Id.Should().Be(inside.Id);

        var generation = EditorialPlanGeneration.Start(
            workspaceId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            seed: 0).Value;
        generation.RecordCreatedPost(inside.Id).IsSuccess.Should().BeTrue();
        generation.Complete().IsSuccess.Should().BeTrue();

        await planRepository.AddAsync(generation, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var duplicate = EditorialPlanGeneration.Start(
            workspaceId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            seed: 0).Value;

        var act = async () =>
        {
            await planRepository.AddAsync(duplicate, CancellationToken.None);
            await unitOfWork.CommitAsync(CancellationToken.None);
        };

        await act.Should().ThrowAsync<Exception>();

        var reloaded = await planRepository.GetByKeyAsync(
            workspaceId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            0,
            CancellationToken.None);
        reloaded.Should().NotBeNull();
        reloaded!.Status.Should().Be(EditorialPlanGenerationStatus.Completed);
        reloaded.CreatedPostIds.Should().ContainSingle().Which.Should().Be(inside.Id);
    }

    /// <summary>
    /// Garante que <c>datetime2</c> relido do SQL Server materializa <see cref="DateTimeKind.Utc"/> para regras de domínio.
    /// </summary>
    [Fact]
    public async Task OrganicPost_ReloadedFromSql_Should_HaveUtcKind_ForScheduleAndPublicationJob()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var postRepository = new OrganicPostRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var connection = OrganicConnection.Create(
            workspaceId,
            OrganicPlatform.Instagram,
            "ig-utc",
            "Conta",
            "scope",
            "cipher").Value;
        await new OrganicConnectionRepository(accessor).AddAsync(connection, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var post = OrganicPost.CreateEditorialDraft(
            workspaceId,
            connection.Id,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Post",
            new DateTime(2026, 6, 2, 10, 0, 0),
            "America/Sao_Paulo").Value;

        await postRepository.AddAsync(post, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var reloaded = await postRepository.GetByIdAsync(post.Id, CancellationToken.None);
        reloaded.Should().NotBeNull();
        reloaded!.ScheduledAtUtc.Kind.Should().Be(DateTimeKind.Utc);
        reloaded.CreatedAtUtc.Kind.Should().Be(DateTimeKind.Utc);

        var nowUtc = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        PublicationJob.Open(reloaded.Id, workspaceId, reloaded.ScheduledAtUtc, nowUtc).IsSuccess.Should().BeTrue();

        var newUtc = new DateTime(2026, 7, 1, 14, 0, 0, DateTimeKind.Utc);
        var revisedAt = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        reloaded.Reschedule(newUtc, actorId, revisedAt).IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Valida persistência de revisões de reagendamento no schema social.
    /// </summary>
    [Fact]
    public async Task OrganicPost_Reschedule_Should_PersistScheduleRevisions()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var postRepository = new OrganicPostRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var connection = OrganicConnection.Create(
            workspaceId,
            OrganicPlatform.Instagram,
            "ig-rev",
            "Conta",
            "scope",
            "cipher").Value;
        await new OrganicConnectionRepository(accessor).AddAsync(connection, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var post = OrganicPost.CreateEditorialDraft(
            workspaceId,
            connection.Id,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Post",
            new DateTime(2026, 6, 2, 10, 0, 0),
            "America/Sao_Paulo").Value;

        await postRepository.AddAsync(post, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var previous = post.ScheduledAtUtc;
        var newUtc = new DateTime(2026, 7, 1, 14, 0, 0, DateTimeKind.Utc);
        var revisedAt = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        post.Reschedule(newUtc, actorId, revisedAt).IsSuccess.Should().BeTrue();

        await postRepository.UpdateAsync(post, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var reloaded = await postRepository.GetByIdAsync(post.Id, CancellationToken.None);
        reloaded.Should().NotBeNull();
        reloaded!.ScheduledAtUtc.Should().Be(newUtc);
        reloaded.ScheduleRevisions.Should().ContainSingle();
        reloaded.ScheduleRevisions[0].PreviousScheduledAtUtc.Should().Be(previous);
        reloaded.ScheduleRevisions[0].NewScheduledAtUtc.Should().Be(newUtc);
        reloaded.ScheduleRevisions[0].RevisedByUserId.Should().Be(actorId);
    }

    /// <summary>
    /// Valida publicação de evento de domínio após commit bem-sucedido.
    /// </summary>
    [Fact]
    public async Task CommitAsync_AfterRevoke_Should_PublishDomainEvent()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var connectionRepository = new OrganicConnectionRepository(accessor);
        var publisher = new RecordingPublisher();
        var unitOfWork = new SocialPublishingUnitOfWork(accessor, publisher);

        var connection = OrganicConnection.Create(
            workspaceId,
            OrganicPlatform.FacebookPage,
            "fb-1",
            "Page",
            "pages_manage_posts",
            "cipher").Value;

        await connectionRepository.AddAsync(connection, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        connection.Revoke().IsSuccess.Should().BeTrue();
        await connectionRepository.UpdateAsync(connection, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        publisher.PublishedEvents.Should().ContainSingle(e => e is OrganicConnectionRevoked);
        connection.DomainEvents.Should().BeEmpty();
    }

    /// <summary>
    /// Reagendamento via repositório deve inserir <see cref="ScheduleRevision"/> sem marcar revisão nova como UPDATE.
    /// </summary>
    [Fact]
    public async Task UpdateAsync_AposReschedule_DevePersistirScheduleRevision()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var revisedBy = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var connectionRepository = new OrganicConnectionRepository(accessor);
        var postRepository = new OrganicPostRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var connection = OrganicConnection.Create(
            workspaceId,
            OrganicPlatform.Instagram,
            "ig-reschedule",
            "Conta",
            "scope",
            "cipher").Value;
        await connectionRepository.AddAsync(connection, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var post = OrganicPost.CreateEditorialDraft(
            workspaceId,
            connection.Id,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Legenda",
            new DateTime(2026, 7, 1, 14, 0, 0),
            "America/Sao_Paulo").Value;

        await postRepository.AddAsync(post, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var originalScheduledUtc = (await postRepository.GetByIdAsync(post.Id, CancellationToken.None))!.ScheduledAtUtc;
        var firstRescheduleUtc = originalScheduledUtc.AddDays(2);
        var revisedAtUtc = new DateTime(2026, 6, 20, 12, 0, 0, DateTimeKind.Utc);

        var detached = await postRepository.GetByIdAsync(post.Id, CancellationToken.None);
        detached.Should().NotBeNull();
        detached!.Reschedule(firstRescheduleUtc, revisedBy, revisedAtUtc).IsSuccess.Should().BeTrue();
        await postRepository.UpdateAsync(detached, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var afterFirst = await postRepository.GetByIdAsync(post.Id, CancellationToken.None);
        afterFirst.Should().NotBeNull();
        afterFirst!.ScheduledAtUtc.Should().Be(firstRescheduleUtc);
        afterFirst.ScheduleRevisions.Should().ContainSingle();
        afterFirst.ScheduleRevisions[0].PreviousScheduledAtUtc.Should().Be(originalScheduledUtc);
        afterFirst.ScheduleRevisions[0].NewScheduledAtUtc.Should().Be(firstRescheduleUtc);

        var secondRescheduleUtc = firstRescheduleUtc.AddDays(3);
        var secondRevisedAt = revisedAtUtc.AddHours(1);
        detached = await postRepository.GetByIdAsync(post.Id, CancellationToken.None);
        detached!.Reschedule(secondRescheduleUtc, revisedBy, secondRevisedAt).IsSuccess.Should().BeTrue();
        await postRepository.UpdateAsync(detached, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var afterSecond = await postRepository.GetByIdAsync(post.Id, CancellationToken.None);
        afterSecond!.ScheduledAtUtc.Should().Be(secondRescheduleUtc);
        afterSecond.ScheduleRevisions.Should().HaveCount(2);
        afterSecond.ScheduleRevisions.Select(r => r.Id).Should().OnlyHaveUniqueItems();
    }

    /// <summary>
    /// Mídia substituída via <see cref="OrganicPost.ReplaceGeneratedImage"/> deve recarregar ligada ao post.
    /// </summary>
    [Fact]
    public async Task ReplaceGeneratedMedia_OnUpdate_ShouldReloadWithSameObjectKey()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var connectionRepository = new OrganicConnectionRepository(accessor);
        var postRepository = new OrganicPostRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var connection = OrganicConnection.Create(
            workspaceId,
            OrganicPlatform.Instagram,
            "ig-gen-img",
            "Instagram",
            "scope",
            "cipher").Value;
        await connectionRepository.AddAsync(connection, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var post = OrganicPost.Create(
            workspaceId,
            connection.Id,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Post aprovado",
            new DateTime(2026, 7, 1, 14, 0, 0, DateTimeKind.Utc),
            "America/Sao_Paulo",
            new List<(int Width, int Height, int SortOrder)> { (1080, 1350, 0) }).Value;

        post.SubmitForApproval().IsSuccess.Should().BeTrue();
        post.Approve().IsSuccess.Should().BeTrue();

        await postRepository.AddAsync(post, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var loaded = await postRepository.GetByIdAsync(post.Id, CancellationToken.None);
        loaded.Should().NotBeNull();

        const string generatedKey = "organic-media/durable/test/workspace/generated.png";
        var assetId = Guid.NewGuid();
        loaded!.ReplaceGeneratedImage(
            generatedKey,
            OrganicMediaMimeTypes.Png,
            1080,
            1350,
            assetId).IsSuccess.Should().BeTrue();

        await postRepository.UpdateAsync(loaded, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var reloaded = await postRepository.GetByIdAsync(post.Id, CancellationToken.None);
        reloaded.Should().NotBeNull();
        reloaded!.Media.Should().ContainSingle();
        reloaded.Media[0].ObjectKey.Should().Be(generatedKey);
        reloaded.Media[0].Id.Should().Be(assetId);
        reloaded.Media[0].Width.Should().Be(1080);
        reloaded.Media[0].Height.Should().Be(1350);
    }

    /// <summary>
    /// Checkpoint de slide e replace de carrossel recarregam no schema social.
    /// </summary>
    [Fact]
    public async Task CarouselCheckpointAndReplace_ShouldRoundTrip()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();
        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var postRepository = new OrganicPostRepository(accessor);
        var checkpoints = new GeneratedCarouselSlideCheckpointRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var post = OrganicPost.CreateEditorialDraft(
            workspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedCarousel,
            ContentPillar.Authority,
            "Carrossel",
            new DateTime(2026, 11, 2, 10, 0, 0),
            "America/Sao_Paulo",
            Guid.NewGuid()).Value;
        post.AcceptMaterializedIdea().IsSuccess.Should().BeTrue();
        await postRepository.AddAsync(post, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var firstAsset = Guid.NewGuid();
        var secondAsset = Guid.NewGuid();
        var first = GeneratedCarouselSlideCheckpoint.Create(
            post.Id, 0, firstAsset, "organic-media/durable/a", OrganicMediaMimeTypes.Png, 1080, 1350);
        await checkpoints.UpsertAsync(first, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var listed = await checkpoints.ListByPostIdAsync(post.Id, CancellationToken.None);
        listed.Should().ContainSingle(item => item.SlideIndex == 0 && item.AssetId == firstAsset);

        var loaded = await postRepository.GetByIdAsync(post.Id, CancellationToken.None);
        loaded!.ReplaceGeneratedCarousel(
        [
            new GeneratedCarouselSlide("organic-media/durable/a", OrganicMediaMimeTypes.Png, 1080, 1350, firstAsset),
            new GeneratedCarouselSlide("organic-media/durable/b", OrganicMediaMimeTypes.Png, 1080, 1350, secondAsset),
        ]).IsSuccess.Should().BeTrue();
        await postRepository.UpdateAsync(loaded, CancellationToken.None);
        await checkpoints.DeleteByPostIdAsync(post.Id, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var reloaded = await postRepository.GetByIdAsync(post.Id, CancellationToken.None);
        reloaded!.Media.Should().HaveCount(2);
        reloaded.Media[0].SortOrder.Should().Be(0);
        reloaded.Media[1].SortOrder.Should().Be(1);
        (await checkpoints.ListByPostIdAsync(post.Id, CancellationToken.None)).Should().BeEmpty();
    }

    /// <summary>
    /// Formatos Story persistem e recarregam pelo repositório.
    /// </summary>
    [Theory]
    [InlineData(OrganicPostFormat.StoryImage)]
    [InlineData(OrganicPostFormat.StoryVideo)]
    public async Task OrganicPostRepository_Should_RoundTripStoryFormats(OrganicPostFormat format)
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();

        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var postRepository = new OrganicPostRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var post = OrganicPost.CreateEditorialDraft(
            workspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            format,
            ContentPillar.Authority,
            "Story persistido",
            new DateTime(2026, 6, 2, 10, 0, 0),
            "America/Sao_Paulo").Value;

        await postRepository.AddAsync(post, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var loaded = await postRepository.GetByIdAsync(post.Id, CancellationToken.None);
        loaded.Should().NotBeNull();
        loaded!.Format.Should().Be(format);
        loaded.Caption.Should().Be("Story persistido");
        loaded.Platform.Should().Be(OrganicPlatform.Instagram);
    }

    /// <summary>
    /// Pacote de ideias e pedido de geração persistem e recarregam no schema social.
    /// </summary>
    [Fact]
    public async Task ContentIdeaPackRepository_Should_RoundTripPackAndGeneration()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var strategyId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();

        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var generations = new ContentIdeaPackGenerationRepository(accessor);
        var packs = new ContentIdeaPackRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var generation = ContentIdeaPackGeneration.Create(
            workspaceId,
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            5,
            strategyId).Value;
        generation.BindRun(runId);
        await generations.AddAsync(generation, CancellationToken.None);

        var idea = ContentIdea.Create(
            new DateOnly(2026, 11, 3),
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Gancho persistido",
            "Ângulo",
            "CTA",
            strategyId,
            "plan.d30.0",
            "Direção visual",
            scenes: null,
            slides: null,
            forbiddenTerms: []).Value;
        var pack = ContentIdeaPack.CreateProposed(
            workspaceId,
            generation.Id,
            runId,
            strategyId,
            generation.RangeStart,
            generation.RangeEnd,
            generation.TimeZoneId,
            generation.PostsPerWeek,
            [idea]).Value;
        generation.BindPack(pack.Id);
        await packs.AddAsync(pack, CancellationToken.None);
        await generations.UpdateAsync(generation, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var loadedPack = await packs.GetByIdAsync(pack.Id, CancellationToken.None);
        loadedPack.Should().NotBeNull();
        loadedPack!.Status.Should().Be(ContentIdeaPackStatus.Proposed);
        loadedPack.Ideas.Should().ContainSingle();
        loadedPack.Ideas[0].Hook.Should().Be("Gancho persistido");
        loadedPack.Ideas[0].Dropped.Should().BeFalse();

        var tracked = await packs.GetByIdForUpdateAsync(pack.Id, CancellationToken.None);
        tracked.Should().NotBeNull();
        tracked!.ReviseIdea(
            tracked.Ideas[0].Id,
            "Gancho revisado",
            "Ângulo",
            "CTA",
            "Direção visual",
            scenes: null,
            slides: null,
            forbiddenTerms: []).IsSuccess.Should().BeTrue();
        tracked.SubmitForApproval().IsSuccess.Should().BeTrue();
        await packs.UpdateAsync(tracked, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var reloaded = await packs.GetByIdAsync(pack.Id, CancellationToken.None);
        reloaded!.Status.Should().Be(ContentIdeaPackStatus.PendingApproval);
        reloaded.Ideas[0].Hook.Should().Be("Gancho revisado");
        reloaded.ClientApprovalComment.Should().BeNull();

        var pending = await packs.ListByWorkspaceAndStatusAsync(
            workspaceId,
            ContentIdeaPackStatus.PendingApproval,
            CancellationToken.None);
        pending.Should().ContainSingle(item => item.Id == pack.Id);

        var loadedGeneration = await generations.GetByRunIdAsync(runId, CancellationToken.None);
        loadedGeneration.Should().NotBeNull();
        loadedGeneration!.PackId.Should().Be(pack.Id);
    }

    /// <summary>
    /// IdeaId persiste no rascunho e o índice único filtrado recusa duplicata.
    /// </summary>
    [Fact]
    public async Task OrganicPostRepository_Should_EnforceUniqueIdeaId()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var ideaId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();

        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var postRepository = new OrganicPostRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var first = OrganicPost.CreateEditorialDraft(
            workspaceId,
            Guid.Empty,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Primeiro rascunho da ideia",
            new DateTime(2026, 11, 3, 10, 0, 0),
            "America/Sao_Paulo",
            ideaId).Value;
        await postRepository.AddAsync(first, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var loaded = await postRepository.GetByIdeaIdAsync(ideaId, CancellationToken.None);
        loaded.Should().NotBeNull();
        loaded!.Id.Should().Be(first.Id);
        loaded.IdeaId.Should().Be(ideaId);
        loaded.Media.Should().BeEmpty();

        var duplicate = OrganicPost.CreateEditorialDraft(
            workspaceId,
            Guid.Empty,
            OrganicPlatform.Instagram,
            OrganicPostFormat.FeedImage,
            ContentPillar.Authority,
            "Segundo rascunho da mesma ideia",
            new DateTime(2026, 11, 3, 10, 0, 0),
            "America/Sao_Paulo",
            ideaId).Value;
        await postRepository.AddAsync(duplicate, CancellationToken.None);
        var duplicateCommit = async () => await unitOfWork.CommitAsync(CancellationToken.None);
        await duplicateCommit.Should().ThrowAsync<DbUpdateException>();
    }

    /// <summary>
    /// Token de aprovação persiste só como hash SHA-256 e o link ativo é recuperável pelo workspace.
    /// </summary>
    [Fact]
    public async Task ApprovalLinkRepository_Should_PersistOnlyTokenHash()
    {
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var connectionString = await PrepareMigratedDatabaseAsync();

        var resolver = new FakeTenantConnectionResolver(new Dictionary<Guid, string> { [tenantId] = connectionString });
        resolver.SetCurrentTenant(tenantId);

        var accessor = new SocialPublishingDbContextAccessor(new SocialPublishingDbContextFactory(resolver));
        var links = new ApprovalLinkRepository(accessor);
        var unitOfWork = new SocialPublishingUnitOfWork(accessor);

        var plainToken = ApprovalTokenHasher.GeneratePlainToken(out var tokenBytes);
        var tokenHash = ApprovalTokenHasher.HashBytes(tokenBytes);
        var createdAt = DateTime.UtcNow;
        var link = ApprovalLink.Create(workspaceId, tokenHash, createdAt.AddDays(14), createdAt).Value;

        await links.AddAsync(link, CancellationToken.None);
        await unitOfWork.CommitAsync(CancellationToken.None);

        var loaded = await links.GetByTokenHashAsync(tokenHash, CancellationToken.None);
        loaded.Should().NotBeNull();
        loaded!.TokenHash.Should().Be(tokenHash);
        loaded.TokenHash.Should().HaveLength(64);
        loaded.TokenHash.Should().NotBe(plainToken);
        loaded.WorkspaceId.Should().Be(workspaceId);

        var active = await links.GetActiveByWorkspaceAsync(workspaceId, createdAt.AddMinutes(1), CancellationToken.None);
        active.Should().NotBeNull();
        active!.Id.Should().Be(link.Id);
    }

    private async Task<string> PrepareMigratedDatabaseAsync()
    {
        var databaseName = $"Tenant_SocialRepo_{Guid.NewGuid():N}";
        var connectionString = SocialPublishingTestDatabase.WithDatabase(fixture.ConnectionString, databaseName);
        await SocialPublishingTestDatabase.EnsureDatabaseCreatedAsync(connectionString);

        var migrator = new SocialPublishingSchemaMigrator(new FakeTenantConnectionResolver(new Dictionary<Guid, string>()));
        (await migrator.ApplyAsync(connectionString, CancellationToken.None)).IsSuccess.Should().BeTrue();
        return connectionString;
    }

    private sealed class RecordingPublisher : IEventPublisher
    {
        /// <summary>
        /// Eventos publicados durante o teste.
        /// </summary>
        public List<IDomainEvent> PublishedEvents { get; } = new();

        /// <inheritdoc />
        public Task PublishAsync(object notification, CancellationToken cancellationToken = default)
        {
            if (notification is DomainEventNotification<OrganicConnectionRevoked> wrapped)
            {
                PublishedEvents.Add(wrapped.DomainEvent);
            }

            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task PublishAsync<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : class => PublishAsync((object)notification!, cancellationToken);
    }
}
