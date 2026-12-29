# 0064 — Agenda mensal de auditoria SEO e GEO

## Status

Aceito em 2026-12-29.

## Contexto

O roadmap 01, fase 7, pede no máximo uma corrida `Seo` e uma `Geo` por workspace e mês civil, depois do diff de achados ([ADR 0057](0057-site-intelligence-seo-and-geo.md)). `POST /api/v1/agents/runs` exige JWT: `TenantAuthorizationBehavior` devolve `Auth.Unauthorized` sem usuário. O worker não pode enviar `EnqueueAgentRunCommand`. `AddAgentsModule` e `AddSiteIntelligenceModule` não registram hosted service. Os laços já existentes (`SocialPublishingDispatchWorker`, Meta, dunning, trial, outbox) vivem em `WebApi.Background` e, com mensageria ligada, competem pelo lease `outbox-dispatch`.

A estratégia aprovada continua sendo decisão humana. Reagendar `Strategist` sozinho mudaria o plano 30/60/90 sem pedido da agência.

## Decisão

1. **Worker no host.** `SiteAuditScheduleWorker` em `WebApi.Background` registra-se só com `MessagingHostRolePolicy.ShouldRegisterSchedulerWorkers`. Papel `Api` não sobe o laço. Com broker ligado, o ciclo chama `IMessagingSchedulerLeader.TryLeadCycleAsync` (lease `outbox-dispatch`). Sem lease, o ciclo é ignorado. Intervalo padrão 15 minutos (`Agents:SiteAuditSchedule:IntervalSeconds`, mínimo 5).

2. **Comando de sistema.** Por tenant `Active` ou `Trial`, o worker restaura `ITenantContextAccessor` e envia `ScheduleMonthlySiteAuditsCommand` **sem** `RequireTenantPermission`. O comando lista dossiês `Current` (`IClientDossierRepository.ListCurrentAsync`) e enfileira `Seo` e `Geo` pelo `IAgentRunEnqueueService`, extraído do handler HTTP. Flags `agents.studio`, `agents.seo` e `agents.geo`, cota e outbox `agents.run.requested.v1` permanecem no enqueue. `Agents.AgentDisabled`, `Agents.QuotaExceeded` e `Agents.RunInProgress` pulam o kind; o ciclo segue. `Strategist` nunca entra.

3. **Idempotência mensal.** Hash `seo-m{yyyyMM}` e `geo-m{yyyyMM}` (UTC, sem `:`). Replay de `Succeeded` da mesma chave impede segunda corrida no mês. `Failed` pode nascer tentativa nova no tick seguinte. Geração manual (`seo-v{versão}` / `geo-v{versão}`) permanece independente.

4. **O tick não crawleia.** O worker só enfileira. O consumidor `AgentRunRequestedConsumer` executa crawl, relatório e proposta. Com `Messaging:Enabled=false`, o enqueue já executa in-process depois do commit; o worker continua só disparando o comando de agenda. Kill switch `killswitch.agents.dispatch` permanece no dispatcher/execute; a agenda pode gravar outbox.

5. **Estratégia explícita.** A tela oferece **Atualizar estratégia**, `POST` com hash novo `strategy-v{versão}-{yyyyMMddHHmmss}`. Sem esse carimbo, o replay de `Succeeded` devolveria a corrida antiga.

## Consequências

### Positivas

- A agência vê o diff do mês sem disparar crawl no scheduler.
- A mesma chave mensal impede corrida duplicada mesmo com vários ticks.
- O estrategista só roda quando a tela pede.

### Negativas / mitigações

- O lease compartilhado serializa a agenda com outbox, Meta, orgânico, dunning e trial. Mitigação: o tick só grava enqueue; o trabalho longo fica no consumidor.
- Sem dossiê vigente o workspace fica de fora até a agência gravar o briefing.
