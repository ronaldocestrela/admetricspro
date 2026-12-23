using BuildingBlocks.Application.Tenants.Queries.GetTenantAgentUsageCeilings;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Master.Application.Repositories;
using Master.Application.Tenants.Queries.GetTenantAgentUsageCeilings;
using Master.Domain.Plans;
using Master.Domain.Tenants;
using NSubstitute;
using Xunit;

namespace UnitTests.Backend.Tenants;

/// <summary>
/// Testes da consulta de tetos mensais de agentes do plano do inquilino (Subfase 6.1).
/// </summary>
public sealed class GetTenantAgentUsageCeilingsQueryHandlerTests
{
    private readonly ITenantRepository _tenantRepository = Substitute.For<ITenantRepository>();
    private readonly IPlanRepository _planRepository = Substitute.For<IPlanRepository>();
    private readonly GetTenantAgentUsageCeilingsQueryHandler _handler;

    /// <summary>
    /// Inicializa o handler com repositórios substitutos.
    /// </summary>
    public GetTenantAgentUsageCeilingsQueryHandlerTests()
    {
        _handler = new GetTenantAgentUsageCeilingsQueryHandler(_tenantRepository, _planRepository);
    }

    /// <summary>
    /// Tenant inexistente devolve Tenant.NotFound.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoTenantNaoExiste_DeveRetornarNotFound()
    {
        var tenantId = Guid.NewGuid();
        _tenantRepository.GetByIdAsync(Arg.Any<TenantId>(), Arg.Any<CancellationToken>())
            .Returns((Tenant?)null);

        var result = await _handler.Handle(new GetTenantAgentUsageCeilingsQuery(tenantId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Tenant.NotFound");
    }

    /// <summary>
    /// Plano no catálogo devolve os quatro tetos persistidos.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoTenantPossuiPlanoNoCatalogo_DeveRetornarTetosDoPlano()
    {
        var tenant = Tenant.Create("Agência Alfa", "12345678000195", "agencia-alfa", SubscriptionTier.Pro).Value;
        _tenantRepository.GetByIdAsync(Arg.Is<TenantId>(id => id.Value == tenant.Id.Value), Arg.Any<CancellationToken>())
            .Returns(tenant);

        var plan = SubscriptionPlan.Create(
            "Plano Pro",
            "Descrição Pro",
            SubscriptionTier.Pro,
            597m,
            20,
            PlanLimits.Create(10, 15, 200_000m).Value,
            PlanFeatures.Default(),
            PlanAgentUsageLimits.Create(123, 4, 5, 6).Value).Value;

        _planRepository.GetByTierAsync(SubscriptionTier.Pro, Arg.Any<CancellationToken>())
            .Returns(plan);

        var result = await _handler.Handle(new GetTenantAgentUsageCeilingsQuery(tenant.Id.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Tier.Should().Be("Pro");
        result.Value.MonthlyLanguageTokens.Should().Be(123);
        result.Value.MonthlyImages.Should().Be(4);
        result.Value.MonthlyVideoSeconds.Should().Be(5);
        result.Value.MonthlySiteCrawls.Should().Be(6);
    }

    /// <summary>
    /// Sem plano no catálogo usa o fallback do tier.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoNaoExistePlanoNoCatalogo_DeveRetornarFallbackPadraoDoTier()
    {
        var tenant = Tenant.Create("Agência Starter", "12345678000195", "agencia-starter", SubscriptionTier.Starter).Value;
        _tenantRepository.GetByIdAsync(Arg.Is<TenantId>(id => id.Value == tenant.Id.Value), Arg.Any<CancellationToken>())
            .Returns(tenant);
        _planRepository.GetByTierAsync(SubscriptionTier.Starter, Arg.Any<CancellationToken>())
            .Returns((SubscriptionPlan?)null);

        var result = await _handler.Handle(new GetTenantAgentUsageCeilingsQuery(tenant.Id.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Tier.Should().Be("Starter");
        result.Value.MonthlyLanguageTokens.Should().Be(200_000);
        result.Value.MonthlyImages.Should().Be(50);
        result.Value.MonthlyVideoSeconds.Should().Be(300);
        result.Value.MonthlySiteCrawls.Should().Be(20);
    }

    /// <summary>
    /// Tenant vazio devolve Tenant.InvalidId.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoTenantIdVazio_DeveRetornarInvalidId()
    {
        var result = await _handler.Handle(new GetTenantAgentUsageCeilingsQuery(Guid.Empty), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Tenant.InvalidId");
        result.Error.Type.Should().Be(ErrorType.Validation);
    }
}
