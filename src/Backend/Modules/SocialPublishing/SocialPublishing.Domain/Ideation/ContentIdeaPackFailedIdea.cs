using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Domain.Ideation;

/// <summary>
/// Ideia cujo rascunho não pôde ser criado durante a materialização do pacote.
/// </summary>
/// <param name="IdeaId">Identificador da ideia.</param>
/// <param name="LocalDate">Data civil da ideia.</param>
/// <param name="Pillar">Pilar editorial.</param>
/// <param name="Platform">Rede de destino.</param>
/// <param name="Format">Formato proposto.</param>
/// <param name="ErrorCode">Código estável do erro.</param>
/// <param name="ErrorDescription">Descrição legível do erro.</param>
public sealed record ContentIdeaPackFailedIdea(
    Guid IdeaId,
    DateOnly LocalDate,
    ContentPillar Pillar,
    OrganicPlatform Platform,
    OrganicPostFormat Format,
    string ErrorCode,
    string ErrorDescription);
