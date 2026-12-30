using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Proposals;
using Agents.Domain;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain.Ideation;
using WebApi.AgentsRuns;

namespace WebApi.AgentsRuns;

/// <summary>
/// Gate da proposta de ideação: o JSON fino precisa citar um pacote Proposed existente.
/// </summary>
public sealed class SocialIdeationProposalGate : IProposalGate
{
    private readonly IContentIdeaPackRepository _packs;

    /// <summary>
    /// Inicializa o gate.
    /// </summary>
    /// <param name="packs">Repositório dos pacotes no schema social.</param>
    public SocialIdeationProposalGate(IContentIdeaPackRepository packs)
    {
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
    }

    /// <inheritdoc />
    public async Task<Result<ProposalDocument>> EvaluateAsync(
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryReadPackId(payloadJson, out var trimmed, out var packId))
        {
            return Result<ProposalDocument>.Failure(AgentsErrors.ProposalInvalid);
        }

        var pack = await _packs.GetByIdAsync(packId, cancellationToken);
        if (pack is null || pack.Status != ContentIdeaPackStatus.Proposed)
        {
            return Result<ProposalDocument>.Failure(AgentsErrors.ProposalInvalid);
        }

        return Result<ProposalDocument>.Success(new ProposalDocument(trimmed));
    }

    private static bool TryReadPackId(string payloadJson, out string trimmed, out Guid packId)
    {
        trimmed = string.Empty;
        packId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return false;
        }

        trimmed = payloadJson.Trim();
        try
        {
            using var document = JsonDocument.Parse(trimmed);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!document.RootElement.TryGetProperty("schema", out var schema)
                || schema.GetString() != HostAgentRunExecutor.IdeaPackSchema)
            {
                return false;
            }

            if (!document.RootElement.TryGetProperty("packId", out var packElement)
                || !Guid.TryParse(packElement.GetString(), out packId)
                || packId == Guid.Empty)
            {
                return false;
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
