namespace SocialPublishing.Domain.Ideation;

/// <summary>
/// Slide proposto de uma ideia de carrossel.
/// </summary>
/// <param name="Title">Título curto do slide.</param>
/// <param name="VisualDirection">Direção visual do slide.</param>
public sealed record ContentIdeaSlide(string Title, string VisualDirection);
