# 0055 — Bounded context Agents e banco dedicado por tenant

## Status

Aceito em 2026-12-14.

## Contexto

A plataforma AdMetricsPro passa a hospedar agentes de aquisição (SEO, GEO, estratégia, conteúdo e mídia paga). Dossiê, execução, proposta, aprovação, handoff e cota precisam de um dono próprio. Ideias, posts, imagens e vídeos continuam em SocialPublishing. Campanhas e métricas continuam em Integrations e Analytics.

O monólito modular já adota database-per-tenant (ADR 0002), mediador in-process Wolverine (ADR 0056, que substitui o ADR 0009), outbox transacional (ADR 0052), frontend estritamente via API (ADR 0020) e o bounded context SocialPublishing com histórico de migração separado (ADR 0043). O agente editorial existente (ADR 0054) permanece no SocialPublishing como fallback; ele não é este módulo.

## Decisão

1. **Novo bounded context `Agents`** com quatro assemblies: `Domain`, `Contracts`, `Application` e `Infrastructure`, registrados na solution sob a pasta `Modules/Agents` e compostos pela `WebApi` (Application + Infrastructure apenas). `WebApp` e `BackofficeApp` **não** referenciam `Agents.Infrastructure`.

2. **Limites de referência:**
   - `Domain`: somente `BuildingBlocks.Domain`; sem EF Core, ASP.NET Core, MassTransit, `RabbitMQ.Client`, AWSSDK ou `*.Infrastructure`.
   - `Contracts`: somente `BuildingBlocks.Domain` e `BuildingBlocks.Application`.
   - `Application`: `Domain`, `Contracts` e `BuildingBlocks.Application`; sem `Agents.Infrastructure`, `WebApi`, `Integrations.*`, `Analytics.*`, `SocialPublishing.Infrastructure`, `Tenants.Infrastructure` ou qualquer `*.Infrastructure`. Não referencia `Tenants.Application`: workspace, Brand Voice e métricas entram por consulta `ICommandBus` disparada na raiz `WebApi`, e o handler recebe um dossiê já montado.
   - `Infrastructure`: `Application` e `BuildingBlocks.Infrastructure`.

3. **Composição:** `AddAgentsModule(IServiceCollection, IConfiguration)` registra `AddMessaging` no assembly `Agents.Application`. Uma única chamada em `Program.cs`. O handler HTTP não publica no broker antes de `CommitAsync`.

4. **Persistência (subfase 1.3, decidida aqui):** dados do módulo no SQL Server do tenant, com histórico exclusivo `agents.__EFMigrationsHistory` e schema `agents`. Proibido ler `SocialPublishingDbContext`, `TenantOperationalDbContext` ou o cofre OAuth por LINQ. O host aplica a migração; Master não referencia repositório de Agents.

5. **Efeito externo:** a porta devolve uma proposta. Um gate de domínio aceita ou recusa. Publicar, criar campanha ou alterar orçamento só corre no comando `ICommandBus` já existente, depois da aprovação humana e do commit. Payload de outbox não carrega token, connection string, chave de modelo nem corpo de e-mail.

## Consequências

### Positivas

- Os agentes compartilham dossiê, execução, aprovação e cota sem acoplar o `DbContext` de SocialPublishing, Integrations ou Analytics.
- O histórico `agents.__EFMigrationsHistory` não colide com `social` nem com `dbo`.
- A migração inicial do schema `agents` é aplicada pelo host no provisionamento de um tenant novo e no startup para tenants Active e Trial. Master não referencia o repositório de Agents.
- Testes de conformidade (`AgentsArchitectureComplianceTests`, `XmlDocumentationComplianceTests`) impedem regressão de fronteiras.
- A permissão `agents.read` é declarada na consulta com o atributo de `BuildingBlocks.Application`. `Agents.Application` não referencia `Tenants.Application`. O behavior de autorização lê esse atributo base, e o atributo de Tenants continua como especialização para os call sites já existentes.
- A subfase 2.2 persiste o briefing em `agents.ClientDossiers` (migração `AddClientDossiers`), uma linha por revisão, com no máximo uma vigente por workspace. A gravação exige `agents.dossier.write` (`TenantPermission.AgentsDossierWrite`); a leitura da vigente reutiliza `agents.read`.
- A subfase 3.1 grava a outbox da corrida na tabela compartilhada `messaging.IntegrationOutboxMessages`, pelo `AgentsDbContext`, no mesmo `SaveChanges` de `agents.AgentRuns`. O mapeamento usa `ExcludeFromMigrations` (migração `MapSharedIntegrationOutbox`, sem `CREATE TABLE`). O módulo não abre `TenantOperationalDbContext` e não chama `IIntegrationOutboxWriter`. O envelope `agents.run.requested.v1` leva só `tenantId` e `runId`. A migração `AddActiveAgentRunUniqueIndex` cria `IX_AgentRuns_Workspace_Kind_Key_Active`, único e filtrado para `Queued` e `Running`. Retry após `Failed` continua permitido. Conflito concorrente da mesma chave devolve `Agents.RunInProgress` com o `RunId` da linha ativa.
- A subfase 3.2 consome essa mensagem em `AgentRunRequestedConsumer` (fila `admetricspro.agents.run-requested`, routing key igual ao `messageType`). O consumidor restaura o tenant e traduz para `ExecuteAgentRunCommand`. O executor desta fase (`FakeAgentRunExecutor`) só marca sucesso. Inbox e reagendamento usam as tabelas `messaging` já ligadas ao contexto operacional; Agents não abre esse contexto. `POST /api/v1/agents/runs` exige `agents.runs.write`. Com `Messaging:Enabled=false`, a execução in-process ocorre depois do commit e a outbox permanece `Pending`.
- A subfase 3.3 expõe `GET /api/v1/agents/runs/{runId}?workspaceId=`. A consulta exige `agents.read` e a carteira do workspace. Devolve status, tentativa, código de falha estável e referências de entrada (`inputHash`, chave, correlação) e de saída (`proposalId`). Não devolve prompt, `payloadJson` nem resposta crua do modelo. Corrida inexistente ou de outro workspace é `Agents.RunNotFound`.
- A subfase 4.1 introduz `IProposalGate` e `IProposalGateRegistry`. O executor devolve JSON candidato. O gate genérico recusa payload vazio, JSON inválido e kind sem gate com `Agents.ProposalInvalid`. Documento aceito vira `AgentProposal` `PendingApproval` versão 1 no mesmo commit do `Complete`. Aprovar ainda não publica, não gera mídia e não cria campanha.
- A subfase 4.2 expõe `POST /api/v1/agents/proposals/{id}:approve` e `:reject` com `workspaceId` na query. A decisão exige `agents.proposal.decide` (`TenantPermission.AgentsProposalDecide`). `Reject` exige comentário não vazio. Status da proposta e `ApprovalDecision` commitam juntos no `AgentsUnitOfWork`. Depois desse commit, o host grava `TenantAuditLog` (`Agents.ProposalApproved` / `Agents.ProposalRejected`). `Agents.Application` não referencia o repositório de auditoria de Tenants. Aprovar ou recusar não publica, não gera mídia e não cria campanha.
- A subfase 4.3 garante no máximo uma proposta `Approved` vigente por workspace e `AgentKind`. Aprovar uma pendente chama `MarkSuperseded` nas `Approved` anteriores do mesmo par e commita junto com a nova decisão. Recusar não altera a vigente. `GET /api/v1/agents/proposals/current?workspaceId=&agentKind=` exige `agents.read` e devolve a vigente, inclusive `payloadJson` do gate. Sem vigente: `Agents.ProposalNotFound`. A migração `AddCurrentApprovedProposalUniqueIndex` cria `IX_AgentProposals_Workspace_Kind_Approved`, único e filtrado para `Approved`, depois de aposentar duplicatas legado. A 4.3 não cria handoff.
- A subfase 5.1 persiste `AgentHandoff` em `agents.AgentHandoffs` (migração `AddAgentHandoffs`). Aprovar `Strategist` abre `SocialIdeation` sempre e os kinds pagos no mesmo commit da decisão. A fase 6 do roadmap 01 ([ADR 0063](0063-current-strategy-and-channel-role-handoff.md)) restringe o kind pago ao canal Ads do dossiê vigente com papel `Paid` ou `Both` no mix aprovado. Aprovar outra estratégia marca os handoffs `Current` anteriores como `Stale`. `POST /api/v1/agents/runs` de `SocialIdeation` ou kind pago sem handoff `Current` devolve `Agents.HandoffStale` (409). O corpo do POST não ganha `handoffId`. `Seo`, `Geo` e `Strategist` seguem só com dossiê vigente. O índice `IX_AgentHandoffs_Workspace_Destination_Current` impede dois `Current` do mesmo destino. O handoff não enfileira o próximo agente. `GET /api/v1/agents/strategy/current` devolve o DTO público da vigente.
- A subfase 5.2 expõe `GET /api/v1/agents/handoffs?workspaceId=` com `agents.read`. A consulta classifica `SocialIdeation` e os kinds pagos em `eligible` (`Current`), `stale` (só `Stale`) e `blocked` (sem linha). Sem dossiê e sem handoff devolve `200` com os cinco destinos bloqueados. Não enfileira, não publica, não gera mídia e não cria campanha.
- A subfase 6.1 persiste o ledger mensal em `agents.AgentUsageMonths` e `agents.AgentUsageReservations`. O host lê os tetos do plano Master com `GetTenantAgentUsageCeilingsQuery` e injeta no `EnqueueAgentRunCommand`. `Agents.Application` não abre `MasterDbContext`. A reserva pessimista ocorre antes da outbox; estouro devolve `Agents.QuotaExceeded` e não grava `agents.run.requested.v1`. Replay de `Succeeded` e `RunInProgress` não consomem de novo. O ledger não guarda prompt, payload de modelo nem segredo.
- A subfase 6.2 resolve flags e kill switches no host (`AgentsFeatureFlagPolicy` + `IFeatureFlagService`, ADR 0015). `Agents.Application` depende só de `IAgentsFeaturePolicy`. Corrida nova exige `agents.studio` e a flag do kind, ambas desligadas no seed; falta qualquer uma devolve `Agents.AgentDisabled`. Replay idempotente não consulta flag. `killswitch.agents.dispatch` é avaliado no dispatcher antes de publicar `agents.run.requested.v1` e falha a corrida com `Agents.DispatchKilled`. `killswitch.agents.paid-mutations` é avaliado no guarda antes de escrita em Integrations; a proposta paga ainda pode ser gerada. `agents.paid.auto-apply` nasce desligada e não bloqueia o enqueue.
- A subfase 7.1 expõe `GET /api/v1/agents/runs?workspaceId=` e `GET /api/v1/agents/proposals?workspaceId=` com `agents.read`. A primeira lista os snapshots da 3.3, mais recente primeiro, sem prompt e sem `payloadJson`. A segunda lista só `PendingApproval`, com o JSON do gate e sem decisão. Sem migração: as tabelas já existem. O Blazor abre `/workspaces/{workspaceId}/agents` e fala só com `IAgentsClient` (`HttpClient`). Aprovar e recusar reusam os `POST` da 4.2. Enfileirar reusa o `POST` da 3.2. `WebApp` continua sem `Agents.Infrastructure`. O polling da corrida fica na 7.2.
- A subfase 7.2 acompanha cada corrida no Blazor com `AgentRunStatusPanel`. O painel chama `IAgentsClient.GetAgentRunAsync`, que faz `GET /api/v1/agents/runs/{runId}?workspaceId=` a cada 2 segundos enquanto o status é `Queued` ou `Running`, e para em `Succeeded` ou `Failed`. `Dispose` cancela o laço. Sem rota nova, sem migração e sem SDK de modelo no frontend.

### Negativas / mitigações

- Mais um contexto EF no banco do tenant.
  - *Mitigação:* o host aplica `MigrateAsync` no provisionamento e no hosted service de startup, no mesmo desenho do SocialPublishing, alinhado ao ADR 0008. Master não referencia o repositório.
- Handlers na WebApi precisam montar o dossiê com dados de outros módulos.
  - *Mitigação:* a orquestração fica na raiz de composição; Agents não abre o `DbContext` alheio.
