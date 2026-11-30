using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
namespace SocialPublishing.Application.Planning.Agent;

/// <summary>
/// Monta o dossiê editorial a partir de repositórios do módulo.
/// </summary>
public sealed class EditorialPlanningDossierBuilder
{
    private readonly IOrganicPostRepository _postRepository;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="EditorialPlanningDossierBuilder"/>.
    /// </summary>
    /// <param name="postRepository">Repositório de posts orgânicos.</param>
    public EditorialPlanningDossierBuilder(IOrganicPostRepository postRepository)
    {
        _postRepository = postRepository ?? throw new ArgumentNullException(nameof(postRepository));
    }

    /// <summary>
    /// Constrói o dossiê com posts recentes (janela de 60 dias antes do início do plano).
    /// </summary>
    /// <param name="workspaceId">Workspace alvo.</param>
    /// <param name="brandVoice">Perfil de marca.</param>
    /// <param name="rangeStart">Início do plano.</param>
    /// <param name="rangeEnd">Fim do plano.</param>
    /// <param name="timeZoneId">Fuso IANA.</param>
    /// <param name="postsPerWeek">Posts por semana.</param>
    /// <param name="seed">Semente.</param>
    /// <param name="connections">Conexões ativas do workspace.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Dossiê pronto para o agente.</returns>
    public async Task<EditorialPlanningDossier> BuildAsync(
        Guid workspaceId,
        BrandVoiceProfile brandVoice,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        string timeZoneId,
        int postsPerWeek,
        int seed,
        IReadOnlyList<OrganicConnection> connections,
        CancellationToken cancellationToken = default)
    {
        TimeZoneInfo timeZone;
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
        }
        catch
        {
            timeZone = TimeZoneInfo.Utc;
        }

        var lookbackStartUtc = TimeZoneInfo.ConvertTimeToUtc(
            rangeStart.AddDays(-60).ToDateTime(TimeOnly.MinValue),
            timeZone);
        var rangeEndUtc = TimeZoneInfo.ConvertTimeToUtc(
            rangeEnd.ToDateTime(new TimeOnly(23, 59, 59)),
            timeZone);

        var posts = await _postRepository.ListByWorkspaceScheduledRangeAsync(
            workspaceId,
            lookbackStartUtc,
            rangeEndUtc,
            cancellationToken);

        var recent = posts
            .OrderByDescending(p => p.ScheduledAtUtc)
            .Take(30)
            .Select(p =>
            {
                var local = TimeZoneInfo.ConvertTimeFromUtc(p.ScheduledAtUtc, timeZone);
                return new EditorialPlanningRecentPostDto(
                    DateOnly.FromDateTime(local),
                    p.Pillar,
                    p.Platform,
                    p.Format,
                    p.Status);
            })
            .ToList();

        var platforms = connections
            .Where(c => c.Status == OrganicConnectionStatus.Active)
            .Select(c => c.Platform)
            .Distinct()
            .ToList();

        return new EditorialPlanningDossier(
            workspaceId,
            brandVoice,
            rangeStart,
            rangeEnd,
            timeZoneId,
            postsPerWeek,
            seed,
            platforms,
            recent);
    }
}