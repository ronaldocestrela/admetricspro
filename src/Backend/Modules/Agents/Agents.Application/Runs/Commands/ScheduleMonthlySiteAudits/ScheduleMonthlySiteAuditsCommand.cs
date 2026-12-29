using BuildingBlocks.Application.Messaging;

namespace Agents.Application.Runs.Commands.ScheduleMonthlySiteAudits;

/// <summary>
/// Trabalho de sistema que enfileira corridas Seo e Geo no máximo uma vez por mês civil UTC.
/// Sem permissão de usuário: o worker restaura o tenant e envia este comando.
/// </summary>
/// <param name="MonthlyLanguageTokens">Teto mensal de tokens injetado pelo host.</param>
/// <param name="MonthlyImages">Teto mensal de imagens injetado pelo host.</param>
/// <param name="MonthlyVideoSeconds">Teto mensal de segundos de vídeo injetado pelo host.</param>
/// <param name="MonthlySiteCrawls">Teto mensal de crawls injetado pelo host.</param>
public sealed record ScheduleMonthlySiteAuditsCommand(
    int MonthlyLanguageTokens,
    int MonthlyImages,
    int MonthlyVideoSeconds,
    int MonthlySiteCrawls) : ICommand<ScheduleMonthlySiteAuditsDto>;
