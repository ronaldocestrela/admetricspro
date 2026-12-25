using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Domain;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Proposals;

/// <summary>
/// Gate genérico da plataforma: recusa payload vazio, JSON inválido e JSON que não é objeto.
/// </summary>
public sealed class NonEmptyJsonProposalGate : IProposalGate
{
    /// <inheritdoc />
    public Result<ProposalDocument> Evaluate(string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return Result<ProposalDocument>.Failure(AgentsErrors.ProposalInvalid);
        }

        var trimmed = payloadJson.Trim();
        try
        {
            using var document = JsonDocument.Parse(trimmed);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Result<ProposalDocument>.Failure(AgentsErrors.ProposalInvalid);
            }
        }
        catch (JsonException)
        {
            return Result<ProposalDocument>.Failure(AgentsErrors.ProposalInvalid);
        }

        return Result<ProposalDocument>.Success(new ProposalDocument(trimmed));
    }
}
