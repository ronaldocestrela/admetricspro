using Agents.Application.Abstractions;
using Agents.Application.Runs.Commands.EnqueueAgentRun;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Runs.Commands.ScheduleMonthlySiteAudits;

/// <summary>
/// Percorre dossiês vigentes e enfileira Seo e Geo com hash mensal. Não crawleia e não enfileira o estrategista.
/// </summary>
public sealed class ScheduleMonthlySiteAuditsCommandHandler
    : ICommandHandler<ScheduleMonthlySiteAuditsCommand, ScheduleMonthlySiteAuditsDto>
{
    private static readonly AgentKind[] ScheduledKinds = [AgentKind.Seo, AgentKind.Geo];

    private readonly IClientDossierRepository _dossiers;
    private readonly IAgentRunEnqueueService _enqueue;
    private readonly TimeProvider _clock;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ScheduleMonthlySiteAuditsCommandHandler"/>.
    /// </summary>
    /// <param name="dossiers">Repositório dos dossiês vigentes do tenant.</param>
    /// <param name="enqueue">Serviço interno de enqueue, sem exigir JWT.</param>
    /// <param name="clock">Relógio UTC do mês civil.</param>
    public ScheduleMonthlySiteAuditsCommandHandler(
        IClientDossierRepository dossiers,
        IAgentRunEnqueueService enqueue,
        TimeProvider clock)
    {
        _dossiers = dossiers ?? throw new ArgumentNullException(nameof(dossiers));
        _enqueue = enqueue ?? throw new ArgumentNullException(nameof(enqueue));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    /// <inheritdoc />
    public async Task<Result<ScheduleMonthlySiteAuditsDto>> Handle(
        ScheduleMonthlySiteAuditsCommand request,
        CancellationToken cancellationToken)
    {
        var month = _clock.GetUtcNow().UtcDateTime.ToString("yyyyMM");
        var dossiers = await _dossiers.ListCurrentAsync(cancellationToken);
        var enqueued = 0;
        var skipped = 0;

        foreach (var dossier in dossiers)
        {
            foreach (var kind in ScheduledKinds)
            {
                var hash = kind == AgentKind.Seo ? $"seo-m{month}" : $"geo-m{month}";
                var result = await _enqueue.EnqueueAsync(
                    new EnqueueAgentRunCommand(
                        dossier.WorkspaceId,
                        kind,
                        hash,
                        Guid.NewGuid(),
                        request.MonthlyLanguageTokens,
                        request.MonthlyImages,
                        request.MonthlyVideoSeconds,
                        request.MonthlySiteCrawls),
                    cancellationToken);

                if (result.IsSuccess && result.Value.Status == AgentRunStatus.Queued)
                {
                    enqueued++;
                    continue;
                }

                skipped++;
            }
        }

        return Result<ScheduleMonthlySiteAuditsDto>.Success(new ScheduleMonthlySiteAuditsDto(enqueued, skipped));
    }
}
