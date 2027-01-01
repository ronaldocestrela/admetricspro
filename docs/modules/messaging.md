# Mensageria durável (eventos de integração)

> **Fases 0–10:** outbox, dispatcher, inbox, transporte MassTransit, fatias verticais 4–9 e **operação multi-instância** (Fase 10) quando `Messaging__Enabled=true`. Admin: dead-letters em `GET /api/v1/admin/messaging/dead-letters` e Backoffice. Decisão: [ADR 0052](../adr/0052-rabbitmq-integration-events-and-transactional-outbox.md); ordem: [roadmap](../roadmaps/rabbitmq-messaging-roadmap.md).

## 1. Fase 1 — broker no ambiente (entregue)

| Item | Comportamento |
| :--- | :--- |
| Compose (dev) | Serviço `rabbitmq:4-management`; portas `5672` e `15672` apenas em `127.0.0.1`. |
| Compose (prod) | `rabbitmq:4` sem management; **nenhuma** porta AMQP publicada no host. |
| `Messaging__Enabled=false` (padrão) | Health check `rabbitmq` **não** registrado; `GET /health` segue 200; nenhum handler publica mensagem. |
| `Messaging__Enabled=true` | Health check nomeado `rabbitmq` no `GET /health`; broker inacessível → agregado Unhealthy (503); registra `AddAdMetricsMessaging` e opcionalmente `OutboxDispatchWorker`. |
| `Messaging__Dispatch__Enabled=false` (padrão implícito) | Com `Messaging__Enabled=true`, o worker existe mas não publica sem dispatch ligado (`Messaging.Disabled` no ciclo). |
| `Messaging__Dispatch__IntervalSeconds` | Intervalo do `BackgroundService` (mínimo **5**). |
| `GET /api/v1/health` | Inalterado (contrato de negócio sempre `Healthy`). |
| Variáveis | `RabbitMQ__*`, `Messaging__HostRole` (`All`, `Api`, `Scheduler`, `Consumer`), `Messaging__Dispatch__*`, ver [.env.example](../../.env.example). |

## 2. Diagnóstico do estado atual

A comunicação entre módulos na mesma requisição é **in-process** via Wolverine, atrás de `ICommandBus` e `IEventPublisher` ([ADR 0056](../adr/0056-wolverine-in-process-mediator.md), que substitui o [ADR 0009](../adr/0009-in-memory-messaging-and-validation-pipeline.md)): `ICommand` / `IQuery`, `ValidationBehavior` e `DomainEventNotification<T>` para handlers com `Handle`. O pipeline devolve `Result<T>` no adaptador; o middleware nativo do Wolverine não substitui esse contrato.

Três lacunas motivam o canal durável:

| Lacuna | Sintoma | ADR / artefato relacionado |
| :--- | :--- | :--- |
| Publish pós-commit | Crash ou falha do handler após `CommitAsync` perde o evento (ex.: `CampaignMetricsSyncedEvent`, eventos do `SocialPublishingUnitOfWork`) | ADR 0009 (limite in-process) |
| Trabalho longo na API | `MetaSynchronizationWorker`, dunning, trial e dispatch orgânico rodam no mesmo processo da Web API; réplicas duplicam laços | — |
| Outbox local sem transporte | `PublicationJob` tem outbox SQL com claim e retry, mas não atravessa processo | [ADR 0046](../adr/0046-organic-publication-outbox-and-dispatch-worker.md) |

O frontend (`WebApp`, `BackofficeApp`) continua **somente** via Web API ([ADR 0020](../adr/0020-zero-direct-db-access-frontend-api-client.md)); nenhum cliente AMQP na UI.

## 3. Fronteira: mediador in-process vs fila

| Situação | Canal | Motivo |
| :--- | :--- | :--- |
| CRUD, login, RBAC, consulta de dashboard, validação de formulário | `ICommandBus` (Wolverine in-process), resposta HTTP | O caller precisa do `Result<T>` na hora. |
| Evento de domínio cujo handler só altera estado já aberto na mesma transação | `IEventPublisher`, antes ou durante o `CommitAsync` | Consistência local. Não atravessa processo. |
| E-mail transacional (boas-vindas, confirmação, trial, dunning, convite) | Outbox do `MasterDb` → RabbitMQ | SMTP lento e falível; idempotência via `TenantNotificationLog`. |
| Sync de hierarquia e métricas por conta | Scheduler enfileira uma mensagem por conta | Comandos `SyncCampaignHierarchy` / `SyncCampaignMetrics` permanecem. |
| `CampaignMetricsSynced` / `CampaignHierarchySynced` | Outbox do tenant, mesmo commit da ingestão | Pacing, travas e regras precisam de garantia pós-commit. |
| Publicação orgânica no horário | `PublicationJob` é a agenda; fila só executa job devido | ADR 0046; a fila não vira agendador. |
| Geração de cópia/imagem, PDF, relatório | HTTP grava job + outbox e retorna id | Evita segurar request Blazor em APIs externas. |
| Operação em massa com chamada de rede | Uma mensagem por item, com inbox | Falha parcial tolerada (bulk cross-platform). |
| Migração de schema no startup | Hosted service atual | Não é mensagem de negócio. |

## 4. Fase 2 — Contratos (entregue, sem broker)

Tipos em código (sem pacote MassTransit / `RabbitMQ.Client`):

| Tipo | Projeto | Papel |
| :--- | :--- | :--- |
| `IIntegrationEvent` | `BuildingBlocks.Application` | Marcador do fato já commitado (distinto de `IDomainEvent`). |
| `IntegrationEventEnvelope` | `BuildingBlocks.Application` | Envelope validado via `Result<IntegrationEventEnvelope>`; falhas usam `Messaging.PayloadInvalid` / `Messaging.TenantRequired`. |
| `IntegrationEventScope` | `BuildingBlocks.Application` | `Catalog` (Master; `tenantId` opcional) ou `Operational` (`tenantId` obrigatório na validação). |
| `IntegrationEventEnvelopeSerializer` | `BuildingBlocks.Application` | JSON com nomes fixos em camelCase (`eventId`, `messageType`, …); `payload` é objeto JSON, não string escapada. |
| `IntegrationOutboxMessage` | `BuildingBlocks.Domain` | Entidade outbox (`Pending`, `InProgress`, `Published`, `DeadLetter`); transições `MarkInProgress`, `MarkPublished`, `Requeue`, `MarkDeadLetter`, `Reclaim`. |
| `IntegrationInboxMessage` | `BuildingBlocks.Domain` | Idempotência de transporte (`EventId` + `ConsumerName`). |
| `MessagingSchedulerLease` | `BuildingBlocks.Domain` | Lease única `outbox-dispatch` no `MasterDb`. |
| `BuildingBlocks.Messaging` | Transporte | MassTransit + `IIntegrationEventPublisher`; filtro de payload/tenant; **não** referenciado por Domain/Application/UI. |
| `ITransientIntegrationFailure` | `BuildingBlocks.Domain` | Marca falha transitória (429, SMTP temporário) para reagendamento via outbox. |
| `IntegrationResultDisposition` | `BuildingBlocks.Application` | Política pura de ack a partir de `Result` (ver seção 6). |

Representação do payload publicado no exchange `admetricspro.integration` (Fase 3+). Cabeçalhos AMQP espelham os mesmos campos (`message-id` = `eventId`, `correlation-id`, `message-type`, `occurred-on-utc`, `tenant-id` quando aplicável).

**Regras de validação (`IntegrationEventEnvelope.Create`):**

- `eventId` e `correlationId` (GUID) obrigatórios e não vazios.
- `messageType` não vazio, versionado (ex.: `integrations.campaign-metrics-synced.v1`).
- `payload` deve ser objeto JSON (`JsonValueKind.Object`).
- Escopo **operacional:** `tenantId` obrigatório → falha `Messaging.TenantRequired` (consumidor envia para dead-letter na Fase 3).
- Escopo **catálogo:** `tenantId` nulo permitido; informar `tenantId` (ex.: e-mail de boas-vindas) também é aceito.
- **Proibido** no JSON: tokens OAuth, connection strings, senhas, corpo HTML de e-mail.

**Outbox (entidade):** `IntegrationOutboxMessage.Create` exige `eventId` e `messageType` válidos; status inicial `Pending`, `attemptCount` 0, `nextAttemptAtUtc` nulo. Reagendamento transitório **atualiza a mesma linha** (`Pending` + `NextAttemptAtUtc` + `AttemptCount`); não há segunda linha com o mesmo `EventId`.

**Exemplo de envelope (ilustrativo):**

```json
{
  "eventId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "messageType": "integrations.campaign-metrics-synced.v1",
  "correlationId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "occurredOnUtc": "2026-11-25T18:30:00.000Z",
  "tenantId": "2f8b3c1a-9d4e-4b7c-a1e2-3f4d5e6a7b8c",
  "payload": {
    "connectedAdAccountId": "act_123456789",
    "platform": "Meta",
    "metricsWindowStartUtc": "2026-11-24T00:00:00.000Z",
    "metricsWindowEndUtc": "2026-11-25T00:00:00.000Z"
  }
}
```

## 4.1 Fase 3 — Persistência SQL (entregue)

Schema **`messaging`** no `MasterDb` e no banco operacional do tenant (`TenantDbContext` / `TenantOperationalDbContext`):

| Objeto | Master | Tenant | Observação |
| :--- | :---: | :---: | :--- |
| `messaging.IntegrationOutboxMessages` | ✓ | ✓ | Índice único em `EventId`; índice de despacho `(Status, NextAttemptAtUtc)`; claim com `RowVersion`. |
| `messaging.IntegrationInboxMessages` | ✓ | ✓ | Índice único `(EventId, ConsumerName)`. |
| `messaging.MessagingSchedulerLeases` | ✓ | — | Linha `outbox-dispatch`; lease com expiração e renovação. |

Portas (`BuildingBlocks.Application`): `IIntegrationOutboxStore`, `IIntegrationInboxStore`, `IMessagingSchedulerLeaseStore`, `IIntegrationEventPublisher`. Implementação EF em `BuildingBlocks.Infrastructure`. O dispatcher (`OutboxDispatchWorker`, `WebApi/Background`) só roda com `Messaging:Enabled=true`; cada ciclo respeita `Messaging:Dispatch:Enabled`, kill switch `killswitch.messaging.dispatch`, lease no Master, claim no catálogo e nos tenants `Active`/`Trial`, publicação e só então `MarkPublished`. Com `killswitch.agents.dispatch` armado, linha `agents.run.requested.v1` não vai ao broker: o dispatcher restaura o tenant, envia `ExecuteAgentRunCommand` e a corrida falha com `Agents.DispatchKilled`. Os demais `messageType` seguem publicados. Falha de publicação → `Requeue` na mesma linha. `InProgress` expirado → `Reclaim` → `Pending`.

**Consumidor e inbox:** ack terminal (sucesso ou erro permanente coberto por política) grava inbox na mesma transação do efeito; reentrega com mesmo `EventId` não repete o handler (`IntegrationResultDisposition` + `ExistsAsync`). Reagendar publicação **não** grava inbox.

**Laboratório:** tipo `messaging.ping.v1` e consumidor `PingIntegrationMessageConsumer` existem apenas em `tests/IntegrationTests`.

### 4.2 Fase 4 — E-mail transacional (catálogo)

| Item | Valor |
| :--- | :--- |
| Routing keys | `master.tenant-welcome-email.v1`, `master.subscription-confirmation-email.v1` |
| Fila | `admetricspro.master.catalog-email` |
| Consumidor | `CatalogEmailIntegrationConsumer` (`WebApi/Messaging`) |
| Inbox / outbox | `MasterIntegrationInboxStore` + reagendamento na mesma linha via `ScheduleForConsumerRetry` (de `Published` → `Pending`) |
| Comandos | `SendTenantWelcomeEmailCommand`, `SendSubscriptionConfirmationEmailCommand` |
| Gravação outbox | `ICatalogIntegrationOutboxWriter` (provisionamento e checkout/webhook pagos no mesmo `CommitAsync` do Master) |
| `Messaging__Enabled=false` | Boas-vindas via `TenantProvisionedEvent` + `SendTenantWelcomeEmailCommand` in-process; confirmação de assinatura **não** enfileirada (comportamento legado de checkout) |
| Retry SMTP longo | `Email.TransientSendFailed` (`ITransientIntegrationFailure`); teto `Messaging:Consumers:CatalogEmail:MaxAttempts` (padrão 5) |

### 4.2.1 Fase 9 — Régua Master (trial e dunning)

| Item | Valor |
| :--- | :--- |
| Routing keys | `master.trial-notice-email.v1`, `master.dunning-stage-email.v1` |
| Fila | `admetricspro.master.catalog-email` (mesma da Fase 4) |
| Consumidor | `CatalogEmailIntegrationConsumer` — despacha `SendTrialNoticeEmailCommand`, `SendDunningStageEmailCommand` |
| Agendadores | `TrialNoticeBackgroundService`, `DunningBackgroundService` — mantêm `TrialNoticePolicy` / `DunningPolicy`; só gravam outbox quando `Messaging__Enabled=true` |
| Payload trial | `tenantId`, `noticeType` — sem HTML nem credencial SMTP |
| Payload dunning | `tenantId`, `dunningStage`, `paymentDueDateUtc` |
| EventId estável | `CatalogIntegrationStableEventIds` — trial: tenant + tipo; dunning: tenant + estágio + vencimento |
| Idempotência enfileiramento | `Messaging.DuplicateEventId` no ciclo → contado como já enfileirado, sem falha do lote |
| Idempotência envio | `TenantNotificationLog` / `GetSentNoticeTypesForTenantAsync` (trial); `HasSuccessfulNoticeSinceAsync` por episódio de vencimento (dunning) |
| `Messaging__Enabled=false` | Trial: SMTP in-process legado; Dunning: só transição de estágio (sem e-mail) |

### 4.3 Fase 5 — Sincronização de conta de mídia (tenant)

| Item | Valor |
| :--- | :--- |
| Routing key | `integrations.ad-account-sync.v1` |
| Fila | `admetricspro.integrations.media-sync` |
| Consumidor | `MediaSyncIntegrationConsumer` (`WebApi/Messaging`) |
| Agendador | `MetaSynchronizationWorker` grava outbox no `IIntegrationsUnitOfWork.CommitAsync` do tenant |
| Executor | `ConnectedAdAccountMetaSyncExecutor` — hierarquia depois métricas (lookback `Integrations:MetaSynchronization:LookbackDays`) |
| Payload | `workspaceId`, `connectedAdAccountId`, `platform` — sem token OAuth |
| `Messaging__Enabled=false` | Worker chama Meta in-process (comportamento legado) |
| Prefetch | `Messaging:Consumers:MediaSync:Prefetch` (padrão 2, máx. 4) |
| Retry 429 | `MediaSyncTransientFailure` → `ScheduleForConsumerRetry` na outbox do tenant; teto `Messaging:Consumers:MediaSync:MaxAttempts` |
| Métrica | `admetrics.messaging.dispatch` (meter `AdMetricsPro.Messaging`, tag `message-type`) no `OutboxDispatchWorker` |

### 4.4 Fase 6 — Eventos duráveis depois da ingestão (tenant)

| Item | Valor |
| :--- | :--- |
| Routing keys | `integrations.campaign-metrics-synced.v1`, `integrations.campaign-hierarchy-synced.v1` |
| Gravação | `CampaignIngestionOutboxFactory` no mesmo `SaveChanges` da ingestão (métricas: antes de `UpsertMetricsBatchAsync`; hierarquia: antes do `CommitAsync` do handler) |
| Exclusão mútua | `Messaging__Enabled=true` → outbox, **sem** `IEventPublisher.PublishAsync`; `false` → publish in-process (`DomainEventNotification<T>`), **sem** outbox |
| Fila Automations (métricas) | `admetricspro.automations.campaign-metrics-synced` → `ReactToCampaignMetricsSyncedCommand` |
| Fila Automations (hierarquia) | `admetricspro.automations.campaign-hierarchy-synced` → `ReactToCampaignHierarchySyncedCommand` |
| Fila Analytics (métricas) | `admetricspro.analytics.campaign-metrics-synced` → `ProcessCampaignMetricsSyncedCommand` |
| Fila Analytics (hierarquia) | `admetricspro.analytics.campaign-hierarchy-synced` → `ProcessCampaignHierarchySyncedCommand` |
| Payload | `workspaceId`, `connectedAdAccountId`, `platform`, `syncedAtUtc`; métricas incluem `granularity`, `windowStartUtc`, `windowEndUtc` — sem segredos |
| Prefetch / retry | `Messaging:Consumers:IngestionReactions` (`Prefetch` 1–4, `MaxAttempts`, `RetryAfterSeconds`) |
| Inbox | Uma linha por `(EventId, ConsumerName)`; quatro consumidores = quatro filas isoladas |

### 4.5 Fase 7 — Publicação orgânica por job (tenant)

| Item | Valor |
| :--- | :--- |
| Routing key | `social.publish-organic-slot.v1` |
| Fila | `admetricspro.social.publish-organic-slot` |
| Consumidor | `PublishOrganicSlotIntegrationConsumer` (`WebApi/Messaging`) |
| Agendador | `SocialPublishingDispatchWorker` encaminha jobs devidos (claim + outbox no mesmo `SaveChanges` do `SocialPublishingDbContext`) |
| Comando | `DispatchDuePublicationsCommand(PublicationJobId, ClaimTokenUtc)` — um job por mensagem |
| Payload | `tenantId`, `publicationJobId`, `idempotencyKey`, `claimedAtUtc` — sem token OAuth, legenda ou URL de mídia |
| Agenda / idempotência | Continua em `social.PublicationJobs` (ADR 0046); a fila **não** substitui o agendador |
| `Messaging__Enabled=false` | Worker chama `DispatchDuePublicationsCommand` in-process (comportamento legado); reclaim de `InProgress` roda nos dois modos |
| Prefetch | `Messaging:Consumers:OrganicPublish:Prefetch` (padrão 1, máx. 4) |
| Retry rate limit / 429 | `PublicationJob.RetryScheduled` + `OrganicPublishRateLimitPolicy` no SQL; **sem** `ScheduleForConsumerRetry` na outbox de integração |
| Kill switch | `killswitch.social-publishing.dispatch` avaliado no **consumidor** antes da rede; libera claim via `ReleasePublicationClaimCommand` e ack + inbox |
| Reclaim | `SocialPublishing:Dispatch:InProgressTimeoutSeconds` (mín. 60, padrão 600): `InProgress` com `ClaimedAtUtc` expirado volta a `RetryScheduled` sem incrementar tentativas |

### 4.6 Fase 8 — Trabalho iniciado pelo usuário (tenant)

HTTP **200** com `Result<UserInitiatedJobDto>` e `Status = Accepted` nos POSTs assíncronos. Consulta: `GET /api/v1/workspaces/{workspaceId}/jobs/{jobId}`. Tabela `messaging.UserInitiatedJobs` (status `Accepted`, `Running`, `Succeeded`, `Failed`). `Messaging:Enabled=false` mantém handlers síncronos legados.

| Tipo | Routing key | Fila | Consumidor |
| :--- | :--- | :--- | :--- |
| Plano editorial | `social.editorial-plan-generate.v1` | `admetricspro.social.generate-plan` | `SocialEditorialPlanJobConsumer` → `GenerateEditorialPlanCommand` |
| Imagem Nano Banana (`FeedImage` legado) | `social.post-image-generate.v1` | `admetricspro.social.generate-image` | `SocialPostImageJobConsumer` → `GeneratePostImageCommand` |
| Relatório sob demanda | `analytics.report-generate.v1` | `admetricspro.analytics.report-job` | `AnalyticsReportJobConsumer` → `GenerateReportCommand` |
| Disparo de agendamento | `analytics.report-dispatch.v1` | `admetricspro.analytics.report-job` | `AnalyticsReportJobConsumer` → `DispatchReportScheduleCommand` |
| Lote (>5 itens) | `integrations.bulk-campaign-mutation.v1` | `admetricspro.integrations.bulk-campaign-mutation` | `BulkCampaignJobConsumer` → `BulkCampaignOperationCommand` |

Payload da mensagem: apenas `tenantId` e `jobId`. Parâmetros mínimos ficam em `ParametersJson` no SQL. Inbox por `EventId` impede reexecução do provedor em reentrega.

### 4.7 Corrida de agentes (tenant)

O status vive em `agents.AgentRuns`, não em `messaging.UserInitiatedJobs`. O publicador usa o `messageType` como routing key.

| Item | Valor |
| :--- | :--- |
| Tipo / routing key | `agents.run.requested.v1` |
| Fila | `admetricspro.agents.run-requested` |
| Consumidor | `AgentRunRequestedConsumer` (`WebApi/Messaging`) → `ExecuteAgentRunCommand`. O despacho por `AgentKind` é interno ao execute (executor do host); o consumidor não ramifica. `ImageGeneration` de carrossel e Story usa esta corrida; o job legado de feed permanece em `social.post-image-generate.v1` |
| Payload | `tenantId` e `runId`. Sem token, senha, connection string, prompt ou hash. Inalterado na subfase 1.3 de SiteIntelligence |
| Prefetch | `Messaging:Consumers:AgentRun:Prefetch` (padrão 1, máx. 4) |
| Sem `tenantId` | `Messaging.TenantRequired`; dead-letter; não abre `AgentsDbContext` |
| Ack | `IntegrationResultDisposition`. `Agents.RunNotFound` é acknowledge com inbox |
| Transitório | `ITransientIntegrationFailure` chama `ScheduleForConsumerRetry` na mesma linha (`Pending` + `NextAttemptAtUtc`), sem inbox |
| `Messaging__Enabled=false` | Depois do commit da linha nova, `EnqueueAgentRunCommand` envia `ExecuteAgentRunCommand` no processo. A outbox permanece `Pending`. Replay de sucesso e conflito ativo não executam de novo |
| Kill dispatch | `killswitch.agents.dispatch` no dispatcher, antes de publicar. Ligado, a corrida falha com `Agents.DispatchKilled` e o executor não é chamado |
| Kill mutação paga | `killswitch.agents.paid-mutations` no guarda, antes de comando de escrita em Integrations. A proposta paga ainda pode ser gerada |
| Agenda mensal SEO/GEO | `SiteAuditScheduleWorker` no mesmo lease `outbox-dispatch`. O tick envia `ScheduleMonthlySiteAuditsCommand` e grava outbox; não crawleia. Hash `seo-m{yyyyMM}` / `geo-m{yyyyMM}`. `Strategist` não entra. Papel `Api` não registra o worker |

## 5. Fluxo alvo (referência)

```mermaid
sequenceDiagram
    participant HTTP as Controller_or_Scheduler
    participant MED as ICommandBus
    participant UoW as UnitOfWork
    participant SQL as SQL_Server
    participant DSP as OutboxDispatcher
    participant MQ as RabbitMQ
    participant CON as Consumer

    HTTP->>MED: Comando síncrono
    MED->>UoW: Negócio + linha outbox
    UoW->>SQL: CommitAsync
    UoW-->>HTTP: Result sucesso
    DSP->>SQL: Claim RowVersion
    DSP->>MQ: Publish envelope
    DSP->>SQL: Marca Published
    MQ->>CON: Entrega
    CON->>CON: Restaura TenantContext
    CON->>MED: Comando existente + inbox
```

## 6. Política de ack a partir de `Result`

Implementação: `IntegrationResultDisposition.ForResult` / `ForUnexpectedFailure` (`BuildingBlocks.Application.Messaging`). Ordem de avaliação:

1. `EventId` já na inbox → **Acknowledge** (idempotência de reentrega).
2. `Result` sucesso → **Acknowledge**.
3. `ErrorType` `Validation`, `NotFound`, `Conflict`, `Unauthorized` ou `Forbidden` → **Acknowledge** (sem retry de transporte).
4. `Error` que implementa `ITransientIntegrationFailure` → **Reschedule** com `NextAttemptAtUtc` (mesma linha de outbox, backoff).
5. `ErrorType.Failure` sem marcador transitório → **Acknowledge** (falha de negócio explícita, ex. regra violada).
6. Exceção inesperada no consumidor → **RetryTransport** (retry curto MassTransit na Fase 3; depois dead-letter).

| Resultado | Ação (`IntegrationMessageDispositionAction`) |
| :--- | :--- |
| Sucesso | `Acknowledge`; grava inbox (Fase 3). |
| `Validation`, `NotFound`, `Conflict`, `Unauthorized`, `Forbidden` | `Acknowledge`; log estruturado; sem retry. |
| `ITransientIntegrationFailure` (429, SMTP temporário, etc.) | `Reschedule` com `NextAttemptAtUtc`. |
| `Failure` sem marcador transitório | `Acknowledge`. |
| Exceção inesperada | `RetryTransport`; depois dead-letter. |
| `EventId` já na inbox | `Acknowledge` imediato. |

## 7. Catálogo de erros do módulo

| Código | Quando | Destino / efeito |
| :--- | :--- | :--- |
| `Messaging.Disabled` | `Messaging__Enabled=false` | Dispatcher não publica; linha outbox permanece `Pending`. |
| `Messaging.TenantRequired` | Evento operacional sem `TenantId` no envelope | Dead-letter; consumidor não abre `DbContext` de tenant. |
| `Messaging.PayloadInvalid` | `EventId` ausente, tipo desconhecido ou JSON incompatível com a versão | Dead-letter. |
| `Messaging.LeaseNotAcquired` | Outra instância detém o lease, inclusive em inserção concorrente da mesma chave | Esta instância não varre outbox; sem publicação neste ciclo. |
| `Messaging.PublishFailed` | Broker recusa publicação | Linha volta a `Pending` com backoff. |
| `Messaging.ReprocessPending` | Reprocessamento administrativo duplicado | HTTP 409; já existe fila `Pending`/`InProgress` com o mesmo `correlationId`. |

Consumidor **não** usa exceção para forçar retry em falha de negócio coberta por `Result`.

## 8. Fase 10 — operação multi-instância (entregue)

| Papel (`Messaging__HostRole`) | MassTransit | Laços + dispatcher | Health `rabbitmq` | Migração Master no startup |
| :--- | :--- | :--- | :--- | :--- |
| `All` (padrão) | Publicação + consumidores | Sim | Sim | Sim |
| `Api` | Não (`NoOp` publicador) | Não | Não | Sim |
| `Scheduler` | Publicação apenas | Sim (lease `outbox-dispatch` compartilhado) | Sim | Não |
| `Consumer` | Consumidores | Não | Sim | Não |

Lease único `MessagingSchedulerLeases.outbox-dispatch` via `IMessagingSchedulerLeader` — Meta, orgânico, agenda SEO/GEO, dunning, trial e `OutboxDispatchWorker` competem pelo mesmo líder.

**Dead-letter (Backoffice):** `GET /api/v1/admin/messaging/dead-letters`, `POST /api/v1/admin/messaging/dead-letters/{eventId}/reprocess` com corpo opcional `{ "tenantId": "..." }`. Detalhes em [backoffice-messaging-dead-letters.md](backoffice-messaging-dead-letters.md).

**Métricas:** `admetrics.messaging.dispatch`, `admetrics.messaging.acknowledged`, `admetrics.messaging.rescheduled`, `admetrics.messaging.dead_letter` no meter `AdMetricsPro.Messaging`.

## 9. Fora de escopo (fronteira protegida)

- Substituir `ICommandBus` por fila em comando ou consulta síncrona.
- Colocar segredos ou credenciais no corpo da mensagem.
- Revogar `PublicationJob` como agenda ou reescrever `TenantNotificationLog` / chave de `CampaignMetric`.
- Cliente RabbitMQ no Blazor, Backoffice ou browser.
- UI do RabbitMQ Management exposta na internet.

## 10. Referências

- [ADR 0052 — RabbitMQ e outbox transacional](../adr/0052-rabbitmq-integration-events-and-transactional-outbox.md)
- [Roadmap de implementação](../roadmaps/rabbitmq-messaging-roadmap.md)
- [ADR 0056 — Wolverine in-process](../adr/0056-wolverine-in-process-mediator.md)
- [ADR 0009 — mediador in-memory, substituído](../adr/0009-in-memory-messaging-and-validation-pipeline.md)
- [ADR 0046 — PublicationJob](../adr/0046-organic-publication-outbox-and-dispatch-worker.md)