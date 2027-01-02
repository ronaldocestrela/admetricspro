using Agents.Application.Dossiers.DTOs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using UnitTests.Frontend.Common;
using WebApp.Components.Agents;
using WebApp.Services.Agents;

namespace UnitTests.Frontend.Agents;

/// <summary>
/// Testes bUnit do formulário <see cref="ClientDossierForm"/>.
/// O cliente HTTP é um substituto. Nenhum teste instancia <c>DbContext</c>.
/// </summary>
public sealed class ClientDossierFormTests : BunitTestBase
{
    private readonly IAgentsClient _agentsClient = Substitute.For<IAgentsClient>();

    /// <summary>
    /// Registra o substituto do cliente de agentes.
    /// </summary>
    public ClientDossierFormTests()
    {
        Services.AddSingleton(_agentsClient);
    }

    /// <summary>
    /// Dossiê ausente deixa o formulário vazio e não mostra alerta.
    /// </summary>
    [Fact]
    public void Form_WhenDossierNotFound_ShouldShowEmptyFormWithoutError()
    {
        var workspaceId = Guid.NewGuid();
        _agentsClient.GetClientDossierAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ClientDossierDto>.Failure(AgentsErrors.DossierNotFound)));

        var cut = Render<ClientDossierForm>(p => p.Add(x => x.WorkspaceId, workspaceId));

        cut.WaitForAssertion(() => cut.Find("[data-testid='dossier-site-url']").Should().NotBeNull());

        cut.FindAll("[data-testid='dossier-load-error']").Count.Should().Be(0);
        cut.FindAll("[data-testid='dossier-save-error']").Count.Should().Be(0);
        cut.FindAll("[data-testid='dossier-version']").Count.Should().Be(0);
        cut.Find("[data-testid='dossier-site-url']").GetAttribute("value").Should().BeEmpty();
        cut.Find("[data-testid='dossier-offer']").GetAttribute("value").Should().BeEmpty();
        cut.Find("[data-testid='dossier-icp']").GetAttribute("value").Should().BeEmpty();
        cut.Find("[data-testid='dossier-country']").GetAttribute("value").Should().BeEmpty();
    }

    /// <summary>
    /// Gravação bem-sucedida envia o briefing e mostra a versão devolvida.
    /// </summary>
    [Fact]
    public async Task Form_WhenUpsertSucceeds_ShouldSendBriefingAndShowVersion()
    {
        var workspaceId = Guid.NewGuid();
        _agentsClient.GetClientDossierAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ClientDossierDto>.Failure(AgentsErrors.DossierNotFound)));

        var saved = CreateDto(workspaceId) with { Version = 2 };
        _agentsClient.UpsertClientDossierAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<decimal>(),
                Arg.Any<IReadOnlyList<AcquisitionChannel>>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ClientDossierDto>.Success(saved)));

        var cut = Render<ClientDossierForm>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='dossier-site-url']").Should().NotBeNull());

        await cut.Find("[data-testid='dossier-site-url']").ChangeAsync("https://cliente.example/oferta");
        await cut.Find("[data-testid='dossier-offer']").ChangeAsync("Consultoria de tráfego pago");
        await cut.Find("[data-testid='dossier-icp']").ChangeAsync("Agências de médio porte no Brasil");
        await cut.Find("[data-testid='dossier-budget']").ChangeAsync("5000.00");
        await cut.Find("[data-testid='dossier-channel-OrganicInstagram']").ChangeAsync(true);
        await cut.Find("[data-testid='dossier-channel-MetaAds']").ChangeAsync(true);
        await cut.Find("[data-testid='dossier-country']").ChangeAsync("Brasil");
        await cut.Find("[data-testid='dossier-city']").ChangeAsync("São Paulo");
        await cut.Find("[data-testid='dossier-forbidden-terms']").ChangeAsync("garantido");
        await cut.Find("[data-testid='dossier-competitors']").ChangeAsync("Concorrente A");
        await cut.Find("[data-testid='dossier-disallowed-claims']").ChangeAsync("resultado em 7 dias");

        await cut.Find("[data-testid='dossier-save']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.WaitForAssertion(() =>
            cut.Find("[data-testid='dossier-version']").TextContent.Should().Contain("2"));

        await _agentsClient.Received(1).UpsertClientDossierAsync(
            workspaceId,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            Arg.Is<IReadOnlyList<AcquisitionChannel>>(channels =>
                channels.Count == 2
                && channels[0] == AcquisitionChannel.OrganicInstagram
                && channels[1] == AcquisitionChannel.MetaAds),
            "Brasil",
            "São Paulo",
            Arg.Is<IReadOnlyList<string>>(terms => terms.Count == 1 && terms[0] == "garantido"),
            Arg.Is<IReadOnlyList<string>>(competitors => competitors.Count == 1 && competitors[0] == "Concorrente A"),
            Arg.Is<IReadOnlyList<string>>(claims => claims.Count == 1 && claims[0] == "resultado em 7 dias"),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha de contrato exibe o código do envelope e mantém o que foi digitado.
    /// </summary>
    [Fact]
    public async Task Form_WhenUpsertReturnsDossierInvalid_ShouldShowErrorCodeAndKeepInput()
    {
        var workspaceId = Guid.NewGuid();
        _agentsClient.GetClientDossierAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ClientDossierDto>.Failure(AgentsErrors.DossierNotFound)));

        _agentsClient.UpsertClientDossierAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<decimal>(),
                Arg.Any<IReadOnlyList<AcquisitionChannel>>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<ClientDossierDto>.Failure(AgentsErrors.DossierInvalid)));

        var cut = Render<ClientDossierForm>(p => p.Add(x => x.WorkspaceId, workspaceId));
        cut.WaitForAssertion(() => cut.Find("[data-testid='dossier-site-url']").Should().NotBeNull());

        await cut.Find("[data-testid='dossier-site-url']").ChangeAsync("http://cliente.example");
        await cut.Find("[data-testid='dossier-save']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.WaitForAssertion(() =>
        {
            var alert = cut.Find("[data-testid='dossier-save-error']").TextContent;
            alert.Should().Contain(AgentsErrors.DossierInvalid.Code);
            alert.Should().Contain(AgentsErrors.DossierInvalid.Description);
            cut.Find("[data-testid='dossier-site-url']").GetAttribute("value").Should().Be("http://cliente.example");
        });
    }

    private static ClientDossierDto CreateDto(Guid workspaceId) =>
        new(
            Guid.NewGuid(),
            workspaceId,
            1,
            DossierStatus.Current,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            [AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds],
            new DossierMarketDto("Brasil", "São Paulo"),
            new DossierRestrictionsDto(["garantido"], ["Concorrente A"], ["resultado em 7 dias"]),
            []);
}
