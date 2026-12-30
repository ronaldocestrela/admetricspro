using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Domain.Ideation;

/// <summary>
/// Ideia proposta pelo agente, antes da conversão para <see cref="ContentIdea"/>.
/// </summary>
/// <param name="LocalDate">Data civil no fuso do workspace.</param>
/// <param name="Platform">Rede de destino.</param>
/// <param name="Format">Formato proposto.</param>
/// <param name="Pillar">Pilar editorial.</param>
/// <param name="Hook">Gancho.</param>
/// <param name="Angle">Ângulo.</param>
/// <param name="Cta">Chamada para ação.</param>
/// <param name="StrategyProposalId">Identificador da estratégia vigente citada.</param>
/// <param name="StrategyCitation">Chave do item de plano ou da mensagem de funil.</param>
/// <param name="VisualDirection">Direção visual de feed ou Story estático.</param>
/// <param name="Scenes">Cenas do roteiro de vídeo.</param>
/// <param name="Slides">Slides do carrossel.</param>
public sealed record ContentIdeaProposal(
    DateOnly LocalDate,
    OrganicPlatform Platform,
    OrganicPostFormat Format,
    ContentPillar Pillar,
    string Hook,
    string Angle,
    string Cta,
    Guid StrategyProposalId,
    string StrategyCitation,
    string? VisualDirection,
    IReadOnlyList<ContentIdeaScene>? Scenes,
    IReadOnlyList<ContentIdeaSlide>? Slides);

/// <summary>
/// Pacote proposto pelo agente de ideação, antes do gate de domínio.
/// </summary>
/// <param name="Ideas">Ideias propostas.</param>
public sealed record ContentIdeaPackProposal(IReadOnlyList<ContentIdeaProposal> Ideas);
