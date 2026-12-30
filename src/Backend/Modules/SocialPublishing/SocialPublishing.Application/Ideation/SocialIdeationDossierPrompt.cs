using System.Text;

namespace SocialPublishing.Application.Ideation;

/// <summary>
/// Serializa o dossiê de ideação em texto de prompt, sem segredo e sem HTML.
/// </summary>
public static class SocialIdeationDossierPrompt
{
    /// <summary>
    /// Monta o texto enviado ao modelo.
    /// </summary>
    /// <param name="dossier">Entrada montada pelo host.</param>
    /// <returns>Texto do prompt.</returns>
    public static string ToPromptText(SocialIdeationDossier dossier)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Intervalo: {dossier.RangeStart:yyyy-MM-dd} a {dossier.RangeEnd:yyyy-MM-dd}");
        builder.AppendLine($"Fuso: {dossier.TimeZoneId}");
        builder.AppendLine($"Posts por semana: {dossier.PostsPerWeek}");
        builder.AppendLine($"StrategyProposalId: {dossier.StrategyProposalId:D}");
        builder.AppendLine($"Oferta: {dossier.Offer}");
        builder.AppendLine($"ICP: {dossier.Icp}");
        builder.AppendLine($"Posicionamento: {dossier.Positioning}");
        builder.AppendLine($"Tom: {dossier.BrandVoice.Tone}");
        builder.AppendLine($"Persona: {dossier.BrandVoice.Persona}");
        builder.AppendLine($"Pilares: Authority {dossier.BrandVoice.PillarWeights.Authority}, Sale {dossier.BrandVoice.PillarWeights.Sale}, Connection {dossier.BrandVoice.PillarWeights.Connection}, SocialProof {dossier.BrandVoice.PillarWeights.SocialProof}");
        builder.AppendLine($"Redes conectadas: {string.Join(", ", dossier.ConnectedPlatforms)}");
        builder.AppendLine($"Citações permitidas: {string.Join(", ", dossier.AllowedCitations)}");
        AppendPlan(builder, "plan.d30", dossier.PlanD30);
        AppendPlan(builder, "plan.d60", dossier.PlanD60);
        AppendPlan(builder, "plan.d90", dossier.PlanD90);
        builder.AppendLine($"message.attract: {dossier.MessageAttract}");
        builder.AppendLine($"message.capture: {dossier.MessageCapture}");
        builder.AppendLine($"message.convert: {dossier.MessageConvert}");
        builder.AppendLine($"Termos proibidos: {string.Join(", ", dossier.BrandVoice.ForbiddenTerms.Concat(dossier.DossierForbiddenTerms))}");
        if (dossier.ApprovedHooks.Count > 0)
        {
            builder.AppendLine($"Ganchos já aprovados: {string.Join(" | ", dossier.ApprovedHooks)}");
        }

        return builder.ToString();
    }

    private static void AppendPlan(StringBuilder builder, string prefix, IReadOnlyList<string> items)
    {
        for (var i = 0; i < items.Count; i++)
        {
            builder.AppendLine($"{prefix}.{i}: {items[i]}");
        }
    }
}
