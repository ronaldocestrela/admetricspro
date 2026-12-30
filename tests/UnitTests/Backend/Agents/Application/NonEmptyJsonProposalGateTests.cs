using Agents.Application.Proposals;
using Agents.Domain;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do gate genérico que recusa payload vazio ou JSON que não é objeto (Subfase 4.1).
/// </summary>
public sealed class NonEmptyJsonProposalGateTests
{
    private readonly NonEmptyJsonProposalGate _gate = new();

    /// <summary>
    /// Payload nulo, vazio ou só com espaços devolve Agents.ProposalInvalid.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EvaluateAsync_QuandoPayloadVazio_DeveRetornarProposalInvalid(string? payloadJson)
    {
        var result = await _gate.EvaluateAsync(payloadJson!, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// JSON inválido ou que não é objeto devolve Agents.ProposalInvalid.
    /// </summary>
    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("\"texto\"")]
    [InlineData("1")]
    [InlineData("true")]
    [InlineData("null")]
    public async Task EvaluateAsync_QuandoJsonNaoEObjeto_DeveRetornarProposalInvalid(string payloadJson)
    {
        var result = await _gate.EvaluateAsync(payloadJson, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
    }

    /// <summary>
    /// Objeto JSON mínimo é aceito e o documento guarda o JSON aparado.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoObjetoMinimo_DeveAceitarDocumento()
    {
        const string payload = "  {\"schema\":\"agents.fake.v1\"}  ";

        var result = await _gate.EvaluateAsync(payload, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PayloadJson.Should().Be("{\"schema\":\"agents.fake.v1\"}");
    }
}
