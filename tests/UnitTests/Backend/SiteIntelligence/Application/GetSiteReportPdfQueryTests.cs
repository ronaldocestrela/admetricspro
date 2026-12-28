using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using NSubstitute;
using SiteIntelligence.Application.Reports.Commands.GenerateSiteReportPdf;
using SiteIntelligence.Application.Reports.Queries.GetSiteReportPdf;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using Xunit;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Testes da consulta de PDF do relatório de site (Subfase 3.3).
/// </summary>
public sealed class GetSiteReportPdfQueryTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    /// <summary>
    /// A consulta exige agents.read no workspace informado.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoAgentsRead()
    {
        var attribute = typeof(GetSiteReportPdfQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(GetSiteReportPdfQuery.WorkspaceId));
    }

    /// <summary>
    /// Com chave gravada, lê o objeto e devolve os bytes.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoChaveExiste_DeveLerDoStore()
    {
        var report = Seed();
        report.AssignPdfObjectKey("tenant/workspace/report.pdf").IsSuccess.Should().BeTrue();
        var reports = new InMemorySiteReportRepository();
        reports.Items.Add(report);
        var pdfStore = Substitute.For<IReportPdfStore>();
        pdfStore.OpenReadAsync("tenant/workspace/report.pdf", Arg.Any<CancellationToken>())
            .Returns(Result<Stream>.Success(new MemoryStream([0x25, 0x50, 0x44, 0x46])));
        var bus = Substitute.For<ICommandBus>();
        var handler = new GetSiteReportPdfQueryHandler(reports, pdfStore, bus);

        var result = await handler.Handle(new GetSiteReportPdfQuery(report.Id, WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Equal(0x25, 0x50, 0x44, 0x46);
        await bus.DidNotReceive().SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Sem chave, tenta gerar uma vez e então lê o objeto.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSemChave_DeveGerarELer()
    {
        var report = Seed();
        var reports = new InMemorySiteReportRepository();
        reports.Items.Add(report);
        var pdfStore = Substitute.For<IReportPdfStore>();
        pdfStore.OpenReadAsync("tenant/workspace/report.pdf", Arg.Any<CancellationToken>())
            .Returns(Result<Stream>.Success(new MemoryStream([0x25, 0x50, 0x44, 0x46])));
        var bus = Substitute.For<ICommandBus>();
        bus.SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                report.AssignPdfObjectKey("tenant/workspace/report.pdf");
                return Result.Success();
            });
        var handler = new GetSiteReportPdfQueryHandler(reports, pdfStore, bus);

        var result = await handler.Handle(new GetSiteReportPdfQuery(report.Id, WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value[0].Should().Be(0x25);
        await bus.Received(1).SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha de geração devolve o erro de storage e não lê o bucket.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoGeracaoFalha_DevePropagarWriteFailed()
    {
        var report = Seed();
        var reports = new InMemorySiteReportRepository();
        reports.Items.Add(report);
        var pdfStore = Substitute.For<IReportPdfStore>();
        var bus = Substitute.For<ICommandBus>();
        bus.SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(StorageErrors.WriteFailed));
        var handler = new GetSiteReportPdfQueryHandler(reports, pdfStore, bus);

        var result = await handler.Handle(new GetSiteReportPdfQuery(report.Id, WorkspaceId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(StorageErrors.WriteFailed.Code);
        await pdfStore.DidNotReceive().OpenReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Relatório descartado devolve Site.ReportNotFound.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoDescartado_DeveRetornarReportNotFound()
    {
        var report = Seed();
        report.MarkDiscarded().IsSuccess.Should().BeTrue();
        var reports = new InMemorySiteReportRepository();
        reports.Items.Add(report);
        var handler = new GetSiteReportPdfQueryHandler(
            reports,
            Substitute.For<IReportPdfStore>(),
            Substitute.For<ICommandBus>());

        var result = await handler.Handle(new GetSiteReportPdfQuery(report.Id, WorkspaceId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportNotFound.Code);
    }

    private static SiteReport Seed()
    {
        var finding = SiteFinding.Create(
            SeoFindingCodes.TitleMissing,
            SiteFindingSeverity.High,
            "https://cliente.example/",
            "A home não declara a tag title.",
            "Incluir um title único com até 60 caracteres.").Value;
        return SiteReport.Create(WorkspaceId, SiteReportKind.Seo, Guid.NewGuid(), 1, true, [finding]).Value;
    }
}
