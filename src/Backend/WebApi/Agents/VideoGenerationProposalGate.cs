using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Proposals;
using Agents.Domain;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain.Posts;
using WebApi.AgentsRuns;

namespace WebApi.AgentsRuns;

/// <summary>
/// Gate da proposta de vídeo: o JSON fino precisa citar um post existente com MP4 gerado.
/// </summary>
public sealed class VideoGenerationProposalGate : IProposalGate
{
    private readonly IOrganicPostRepository _posts;

    /// <summary>
    /// Inicializa o gate.
    /// </summary>
    /// <param name="posts">Repositório dos posts no schema social.</param>
    public VideoGenerationProposalGate(IOrganicPostRepository posts)
    {
        _posts = posts ?? throw new ArgumentNullException(nameof(posts));
    }

    /// <inheritdoc />
    public async Task<Result<ProposalDocument>> EvaluateAsync(
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryReadPostId(payloadJson, out var trimmed, out var postId))
        {
            return Result<ProposalDocument>.Failure(AgentsErrors.ProposalInvalid);
        }

        var post = await _posts.GetByIdAsync(postId, cancellationToken);
        if (post is null
            || post.Media.Count == 0
            || post.Media.Any(item => item.MimeType != OrganicMediaMimeTypes.Mp4))
        {
            return Result<ProposalDocument>.Failure(AgentsErrors.ProposalInvalid);
        }

        return Result<ProposalDocument>.Success(new ProposalDocument(trimmed));
    }

    private static bool TryReadPostId(string payloadJson, out string trimmed, out Guid postId)
    {
        trimmed = string.Empty;
        postId = Guid.Empty;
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
                || schema.GetString() != HostAgentRunExecutor.PostVideoSchema)
            {
                return false;
            }

            if (!document.RootElement.TryGetProperty("postId", out var postElement)
                || !Guid.TryParse(postElement.GetString(), out postId)
                || postId == Guid.Empty)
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
