using System.Text;
using SocialPublishing.Domain.Brand;

namespace SocialPublishing.Application.Planning.Agent;

/// <summary>
/// Monta o prompt de usuário para o agente de planejamento editorial.
/// </summary>
public static class EditorialPlanningDossierPrompt
{
    /// <summary>
    /// Converte o dossiê em texto para o modelo.
    /// </summary>
    /// <param name="dossier">Contexto editorial.</param>
    /// <returns>Prompt de usuário.</returns>
    public static string ToPromptText(EditorialPlanningDossier dossier)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Monte um cronograma de posts orgânicos para o intervalo abaixo.");
        sb.AppendLine($"Intervalo: {dossier.RangeStart:yyyy-MM-dd} a {dossier.RangeEnd:yyyy-MM-dd}");
        sb.AppendLine($"Fuso: {dossier.TimeZoneId}");
        sb.AppendLine($"Posts por semana (máximo): {dossier.PostsPerWeek}");
        sb.AppendLine($"Semente: {dossier.Seed}");
        sb.AppendLine($"Tom: {dossier.BrandVoice.Tone}");
        sb.AppendLine($"Persona: {dossier.BrandVoice.Persona}");
        sb.AppendLine(
            $"Pesos dos pilares (soma 100): Authority={dossier.BrandVoice.PillarWeights.Authority}, " +
            $"Sale={dossier.BrandVoice.PillarWeights.Sale}, Connection={dossier.BrandVoice.PillarWeights.Connection}, " +
            $"SocialProof={dossier.BrandVoice.PillarWeights.SocialProof}");
        sb.AppendLine($"Redes conectadas: {string.Join(", ", dossier.ConnectedPlatforms)}");

        if (dossier.RecentPosts.Count > 0)
        {
            sb.AppendLine("Posts recentes:");
            foreach (var post in dossier.RecentPosts)
            {
                sb.AppendLine(
                    $"- {post.LocalDate:yyyy-MM-dd} | {post.Pillar} | {post.Platform} | {post.Format} | {post.Status}");
            }
        }
        else
        {
            sb.AppendLine("Posts recentes: nenhum no lookback.");
        }

        sb.AppendLine(
            "Respeite: contagem de pilares por quotas dos pesos, no máximo posts por semana, " +
            "sem dois Sale em dias civis consecutivos, apenas redes conectadas, horário implícito 10:00 local.");
        return sb.ToString();
    }
}