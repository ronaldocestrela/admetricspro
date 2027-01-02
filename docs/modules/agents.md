# Especificação Funcional & Técnica: Agents (plataforma dos agentes)

## 1. Visão geral

O bounded context **Agents** é a plataforma compartilhada dos agentes de aquisição. Ele guarda dossiê, execução, proposta, aprovação, handoff e cota. Os donos atuais permanecem nos seus módulos: ideias, posts, imagens e vídeos em **SocialPublishing**; campanhas em **Integrations**; métricas em **Analytics**. Estratégia é agregado de Agents porque é o artefato que os outros agentes citam.

O módulo persiste execução, proposta, decisão, dossiê e handoff no schema `agents` do banco do tenant. A subfase 1.4 expõe `GET /api/v1/agents/status`. A subfase 2.2 expõe `PUT` e `GET /api/v1/agents/dossiers/{workspaceId}`: cada gravação abre uma revisão e só a vigente é lida. A subfase 2.3 mostra essa revisão em `/workspaces/{workspaceId}/agents/dossier`. A subfase 3.1 enfileira uma execução e grava a outbox `agents.run.requested.v1` na mesma transação do `AgentsDbContext`. A subfase 3.2 entrega o consumidor `AgentRunRequestedConsumer`, o `POST /api/v1/agents/runs` e o ramo in-process quando `Messaging:Enabled=false`. A subfase 3.3 expõe `GET /api/v1/agents/runs/{runId}` com status, tentativa, falha estável e referências de entrada e saída, sem prompt e sem JSON da proposta. A subfase 4.1 faz a corrida bem-sucedida materializar uma proposta `PendingApproval` depois do gate. No host completo, `Seo` deixa o payload fake: o executor lê o dossiê vigente, envia `BuildSeoReportCommand` (crawl, achados e síntese opcional) e devolve `{"schema":"siteintel.report.v1","reportId":"...","kind":"Seo"}`. Falha da síntese não falha a corrida. `Geo` deixa o stub na subfase 4.2 do roadmap 01: o executor lê o dossiê vigente, envia `BuildGeoReportCommand` (reuso de snapshot ou crawl, achados GEO e síntese opcional) e devolve `{"schema":"siteintel.report.v1","reportId":"...","kind":"Geo"}`. Reuso de snapshot com menos de 24 horas liquida `SiteCrawls: 0`. No host completo, `Strategist` deixa o payload fake na fase 5 do roadmap 01: o executor monta o pacote de entrada, chama `IDigitalStrategistAgent` e devolve o JSON `agents.strategy.v1`. No host completo, `SocialIdeation` deixa o payload fake na fase 2 do roadmap 02: o executor relê o pedido em `social`, monta o dossiê, chama `ExecuteSocialIdeationCommand` e devolve `{"schema":"social.idea-pack.v1","packId":"..."}`. No host completo, `ImageGeneration` deixa o payload fake na fase 4 do roadmap 02: o executor lê o `postId` da chave, envia `ExecutePostImageGenerationCommand` e devolve `{"schema":"social.post-image.v1","postId":"..."}`. No host completo, `VideoGeneration` deixa o payload fake na fase 5 do roadmap 02: o executor lê o `postId` da chave, envia `ExecutePostVideoGenerationCommand` e devolve `{"schema":"social.post-video.v1","postId":"..."}`. Kinds pagos continuam no agente falso até o roadmap 03. Circuitos que só sobem Agents seguem com `FakeAgentRunExecutor`. A subfase 4.2 expõe `POST /api/v1/agents/proposals/{id}:approve` e `:reject`. Aprovar ou recusar uma proposta aqui não publica, não gera mídia e não cria campanha. A subfase 4.3 garante no máximo uma proposta `Approved` vigente por workspace e `AgentKind`: aprovar uma nova aposenta a anterior, e `GET /api/v1/agents/proposals/current` lê a vigente. A subfase 5.1 grava o handoff da estratégia aprovada e recusa `POST /api/v1/agents/runs` de `SocialIdeation` e dos kinds pagos sem handoff vigente. A fase 6 do roadmap 01 restringe o kind pago ao canal Ads do dossiê com papel `Paid` ou `Both` no mix aprovado e expõe `GET /api/v1/agents/strategy/current`. A subfase 5.2 expõe `GET /api/v1/agents/handoffs` com destinos elegíveis, bloqueados e stale. A consulta não enfileira corrida, não publica, não gera mídia e não cria campanha. A subfase 6.1 reserva a cota mensal do plano no enqueue, liquida ou libera no execute e recusa estouro com `Agents.QuotaExceeded` antes da outbox. A subfase 6.2 avalia `agents.studio` e a flag do kind no enqueue e no execute; kill switch `killswitch.agents.dispatch` impede publicar `agents.run.requested.v1` e falha a corrida com `Agents.DispatchKilled`; `killswitch.agents.paid-mutations` recusa escrita em Integrations e não impede a proposta. A subfase 7.1 expõe `GET /api/v1/agents/runs` e `GET /api/v1/agents/proposals` e mostra dossiê, corridas, pendentes e handoffs em `/workspaces/{workspaceId}/agents`. Aprovar ou recusar na tela chama os `POST` da 4.2 e não publica, não gera mídia e não cria campanha. A subfase 7.2 acompanha cada corrida `Queued` ou `Running` com `GET /api/v1/agents/runs/{runId}` a cada 2 segundos e para em `Succeeded` ou `Failed`. A tela `/site-reports/seo` (roadmap 01, subfase 3.4) reusa esse acompanhamento para a corrida `Seo`; a aprovação da proposta continua no estúdio.

Stack e limites (detalhados no ADR 0055):

- `Agents.Domain` referencia somente `BuildingBlocks.Domain`.
- `Agents.Contracts` referencia somente `BuildingBlocks.Domain` e `BuildingBlocks.Application`.
- `Agents.Application` referencia `Agents.Domain`, `Agents.Contracts` e `BuildingBlocks.Application`. Não referencia `Tenants.Application`: workspace, Brand Voice e métricas entram depois, por consulta `ICommandBus` disparada na raiz `WebApi`.
- `Agents.Infrastructure` referencia `Agents.Application` e `BuildingBlocks.Infrastructure`.
- `WebApi` referencia Application e Infrastructure e chama `AddAgentsModule` uma vez. `WebApp` referencia `Agents.Application` para o dossiê. `WebApp` e `BackofficeApp` não referenciam `Agents.Infrastructure`.

`AddAgentsModule` registra o pipeline in-process (`AddMessaging`) do assembly `Agents.Application`, o `AgentsDbContext`, os repositórios, o `IAgentUsageLedgerRepository`, o `TimeProvider`, o `IAgentsUnitOfWork`, o `IAgentRunEnqueueCommitter`, o `IAgentRunEnqueueService`, o `IAgentRunExecutor` (`FakeAgentRunExecutor`), o `IProposalGateRegistry` com o gate genérico para os dez kinds, o `IAgentsSchemaMigrator`, o `IAgentsFeaturePolicy` padrão (`DisabledAgentsFeaturePolicy`) e o `IAgentsPaidMutationGuard`. Não registra hosted service. A agenda mensal SEO/GEO vive no host (`SiteAuditScheduleWorker`). O cliente HTTP do estrategista entra em `AddAgentsModule`; a síntese SEO/GEO permanece em SiteIntelligence. `AddAgentsModule` também registra `IDigitalStrategistAgent` (`HttpDigitalStrategistAgent`, seção `SiteAi` com `StrategistModel` e `StrategistMaxTokens`). O host substitui a política por `AgentsFeatureFlagPolicy`, que lê o catálogo Master, substitui o executor por `HostAgentRunExecutor`, registra `StrategyInputAssembler` e `SocialIdeationInputAssembler` e substitui o registro de gates para o kind `Seo` usar `SeoProposalGate`, o kind `Geo` usar `GeoProposalGate`, o kind `Strategist` usar `StrategyProposalGate` e o kind `SocialIdeation` usar `SocialIdeationProposalGate`, o kind `ImageGeneration` usar `ImageGenerationProposalGate` e o kind `VideoGeneration` usar `VideoGenerationProposalGate` depois de `AddSiteIntelligenceModule`. `Agents.Application` não abre `MasterDbContext` e não referencia `SiteIntelligence.*`. O host aplica a migração no provisionamento e no startup, no mesmo laço do Social Publishing. Master não referencia repositório de Agents.

## 2. Catálogo de erros de negócio

Códigos estáveis da plataforma. O agregado e os handlers do dossiê emitem `Agents.WorkspaceRequired`, `Agents.DossierInvalid` e `Agents.DossierNotFound`. O modelo de execução e proposta emite `Agents.ProposalSuperseded` e `Agents.InvalidTransition`. O enfileiramento emite `Agents.RunInProgress`, `Agents.IdempotencyKeyInvalid`, `Agents.QuotaExceeded`, `Agents.AgentDisabled` e, se a releitura do conflito não achar a linha ativa, `Agents.RunEnqueueFailed`. A execução emite `Agents.DispatchKilled` quando o kill switch de dispatch está armado. O guarda de mutação paga emite `Agents.PaidMutationsKilled`. O gate da subfase 4.1 emite `Agents.ProposalInvalid`. O POST genérico de corridas emite `Agents.KindRequiresSocialTrigger` para `ImageGeneration` e `VideoGeneration`. A consulta da subfase 3.3 emite `Agents.RunNotFound`. A decisão da subfase 4.2 emite `Agents.ProposalNotFound`, `Agents.RejectCommentRequired` e `Agents.DecisionCommentInvalid`. A leitura da vigente na subfase 4.3 também emite `Agents.ProposalNotFound` quando não há `Approved` daquele kind. A leitura da estratégia vigente na fase 6 do roadmap 01 emite o mesmo código quando não há `Strategist` aprovada. A subfase 5.1 emite `Agents.ApprovalRequired` ao abrir handoff de origem que não autoriza, e `Agents.HandoffStale` quando `SocialIdeation` ou um kind pago não encontra handoff vigente. Os demais entram nas subfases seguintes.

| Código | Quando |
| :--- | :--- |
| `Agents.WorkspaceRequired` | `WorkspaceId` vazio. |
| `Agents.DossierNotFound` | `SelectCurrent` sem revisão vigente, `GET` do workspace sem linha `Current`, ou aprovar `Strategist` sem dossiê vigente. |
| `Agents.DossierInvalid` | URL, oferta, ICP, orçamento, canal, praça ou restrição fora do contrato. Também ao chamar `Replace` numa revisão que já está `Superseded`. |
| `Agents.IdempotencyKeyInvalid` | Hash de entrada da execução vazio, com `:` ou acima de 128 caracteres. Extensão mínima da subfase 3.1: o catálogo do roadmap não tinha código para a chave. |
| `Agents.KindRequiresSocialTrigger` | `POST /api/v1/agents/runs` recebeu `ImageGeneration` ou `VideoGeneration`. A corrida de imagem nasce só em `POST /api/v1/social/posts/{id}:generate-image`. A corrida de vídeo nasce só em `POST /api/v1/social/posts/{id}:generate-video`. |
| `Agents.RunNotFound` | Execução inexistente neste tenant, `runId` vazio no `GET` (`400`) ou linha de outro workspace (`404`). |
| `Agents.RunInProgress` | Já existe execução `Queued` ou `Running` da mesma chave, inclusive quando duas requisições concorrentes disputam a mesma chave. O erro carrega o `RunId` dessa linha. Conflito. |
| `Agents.RunEnqueueFailed` | O commit da corrida falhou por unicidade e a releitura não encontrou a linha ativa. |
| `Agents.InvalidTransition` | Transição de status da execução não permitida pela máquina de estados. |
| `Agents.ProposalNotFound` | Proposta inexistente neste tenant, `proposalId` vazio, linha de outro workspace, `GET` da vigente sem `Approved` daquele kind, ou `GET` da estratégia vigente sem `Strategist` aprovada. A resposta não revela se a linha existe noutro workspace. |
| `Agents.ProposalInvalid` | O gate recusou o JSON (vazio, inválido ou que não é objeto), o `AgentKind` não tem gate registrado, o `GET` da vigente recebeu `agentKind` desconhecido, ou a aprovação/`GET` da estratégia vigente encontrou payload que não é `agents.strategy.v1`. |
| `Agents.RejectCommentRequired` | Recusa sem comentário útil (`null`, vazio ou só espaços). |
| `Agents.DecisionCommentInvalid` | Comentário da aprovação ou da recusa acima de 2000 caracteres, depois de aparar. |
| `Agents.ApprovalRequired` | Handoff pedido a partir de proposta que não está `Approved`, ou de kind diferente de `Strategist`. Não é emitido por `Approve`, `Reject`, `Supersede` nem `MarkSuperseded`. |
| `Agents.ProposalSuperseded` | Decisão ou substituição em proposta que não está `PendingApproval` (ou, na substituição, que não está `PendingApproval` nem `Approved`). |
| `Agents.HandoffStale` | `SocialIdeation` ou kind pago sem handoff `Current` daquele destino, inclusive quando o handoff existe e está `Stale`. Conflito. |
| `Agents.QuotaExceeded` | Cota mensal do plano estourou (tokens, imagens, vídeos ou crawls). Emitido no enqueue, antes da outbox. Conflito HTTP 409. |
| `Agents.AgentDisabled` | `agents.studio` ou a flag do kind desligada para o tenant. Emitido no enqueue de corrida nova (HTTP 403) e no execute se a flag cair depois da fila. Replay de `Succeeded` e conflito `RunInProgress` não consultam flag. |
| `Agents.DispatchKilled` | Kill switch `killswitch.agents.dispatch` armado. A corrida termina `Failed` sem chamar o executor. Conflito. |
| `Agents.PaidMutationsKilled` | Kill switch `killswitch.agents.paid-mutations` armado. Recusa comando de escrita em Integrations. A corrida de proposta paga continua podendo gerar recomendação. Conflito. |
| `Strategy.BudgetMismatch` | Soma da mídia paga fora do orçamento combinado (100% do dossiê, ou menos com reserva explícita). Nunca acima de 100. |
| `Strategy.ChannelNotInDossier` | Mix ou hipótese cita canal que o dossiê não listou. Na segunda recusa a corrida grava `Agents.ProposalInvalid`. |
| `Strategy.MissingOffer` | Dossiê ou documento sem oferta ou ICP. |
| `Strategy.ForbiddenClaim` | Texto da estratégia contém termo proibido do dossiê ou do Brand Voice. |
| `Strategy.ProviderUnavailable` | Chave `SiteAi` vazia ou resposta inutilizável. Sem chave o adaptador não chama a rede. |
| `Strategy.ProviderTransient` | 429, timeout ou 5xx. Implementa `ITransientIntegrationFailure`; a corrida permanece `Running`. |
| `Paid.PlanInvalid` | JSON fora de `agents.paid-plan.v1`, nome vazio, moeda diferente da injetada, público fora da praça, URL que não é `https` ou host fora do site e da allowlist, criativo inexistente. |
| `Paid.StrategyRequired` | `strategyProposalId` vazio, ou aprovação de kind pago sem estratégia vigente / com id diferente da vigente. |
| `Paid.BudgetAboveCap` | Soma dos `ReadyToLaunch` vezes os dias do mês acima do teto mais restrito (dossiê e, se o host informar, workspace). |
| `Paid.AccountNotConnected` | Item `ReadyToLaunch` com conta da rede desconectada. |
| `Paid.ActionNotAllowed` | Escrita pedida no modo `RecommendOnly`. |
| `Paid.PlanNotApproved` | Escrita na rede pedida sem verba aprovada. Reservado às fases de lançamento. |
| `Paid.MutationUnavailable` | A rede ainda não tem adaptador de escrita. A proposta permanece. Reservado às fases de lançamento. |
| `Paid.PolicyDenied` | Ação fora do subconjunto de `PauseAndBudgetDown` (aumento de verba, lance, público ou campanha nova). |
| `Paid.PolicyInvalid` | Modo ou piso da política fora do contrato. Piso zero ou negativo falha. |

## 3. Erros operacionais do migrador

Não fazem parte do catálogo de negócio. O migrador devolve `Result` e não lança exceção de fluxo.

| Código | Quando |
| :--- | :--- |
| `Agents.ConnectionStringRequired` | Connection string do tenant vazia em `ApplyAsync`. |
| `Agents.MigrationFailed` | `MigrateAsync` falhou ou foi cancelado. A falha de execução inclui a mensagem da exceção. |

## 4. Fora de escopo desta subfase

- A tela do dossiê não lista histórico, corridas, aprovações nem handoffs. Handoff de verba paga: roadmap 03. O handoff de pacote de conteúdo para imagem/vídeo está na seção 5.1 e no ADR 0065: grava `ImageGeneration`/`VideoGeneration` e não gera arquivo. `ImageGeneration` entra na tabela de reserva da 6.1 e, no host, usa `ImageGenerationProposalGate`. `VideoGeneration` usa `VideoGenerationProposalGate` (schema `social.post-video.v1`, post com MP4) e liquida `VideoSeconds` pela duração sondada. Auto-apply de mídia paga (`agents.paid.auto-apply`) nasce desligado e só é avaliado no roadmap 03.
- A fase 5 entrega a proposta `Strategist` e a tela `/agents/strategy`. A corrida `Seo` crawleia, grava o relatório e a tela da subfase 3.4 lê esse relatório. A corrida `Geo` crawleia ou reusa o snapshot, grava o relatório e materializa a proposta; a tela da subfase 4.3 lê o relatório GEO. A aprovação das propostas `Seo` e `Geo` continua neste estúdio.
- Ideias de post, imagem além de `FeedImage` e vídeo: roadmap 02.
- Criar, editar ou pausar campanha: roadmap 03.

## 5. Modelo

Implementação em `Agents.Domain`, sem Entity Framework. Fábricas estáticas devolvem `Result` / `Result<T>`. Regras de negócio não lançam exceção. `AgentProposal.Create` continua opaco e aceita string vazia. A recusa de payload vazio é do gate da Application, antes da fábrica.

### Tipos

| Tipo | Responsabilidade |
| :--- | :--- |
| `AgentKind` | `Seo`, `Geo`, `Strategist`, `SocialIdeation`, `ImageGeneration`, `VideoGeneration`, `PaidMeta`, `PaidGoogle`, `PaidTikTok`, `PaidBing`. |
| `AgentRun` | Execução por workspace, kind, chave idempotente e `correlationId`. `Queue` grava a tentativa informada; o padrão é `1`. |
| `AgentProposal` | Proposta versionada. A versão 1 nasce em `PendingApproval`. `Supersede` copia workspace, kind e `runId`. |
| `ApprovalDecision` | Entidade da decisão (usuário, instante UTC, comentário). Não é agregado. A aprovação aceita comentário opcional. A recusa exige comentário não vazio. O texto é aparado e tem teto de 2000 caracteres. |
| `ClientDossier` | Briefing versionado por workspace. Cada revisão é uma instância. `Create` abre a versão 1; `Replace` abre a seguinte. |
| `AcquisitionChannel` | `OrganicInstagram`, `OrganicFacebook`, `OrganicTikTok`, `MetaAds`, `GoogleAds`, `TikTokAds`, `MicrosoftAds`. |
| `DossierStatus` | `Current` ou `Superseded`. |
| `DossierMarket` | País obrigatório e cidade opcional. |
| `DossierRestrictions` | Termos proibidos extras, concorrentes e promessas que não podem ser feitas. |
| `DossierLimits` | Tetos públicos do contrato. |
| `AgentHandoff` | Registro de que uma proposta aprovada autoriza o próximo agente. Não enfileira a corrida destino. |
| `HandoffStatus` | `Current` ou `Stale`. |
| `AgentUsageLedger` | Soma held e consumed do mês civil UTC e aplica o teto do plano. |
| `AgentUsageReservation` | Reserva de uma corrida. Status `Held`, `Settled` ou `Released`. Sem prompt. |
| `StrategyHandoffEligibility` | Destinos da estratégia aprovada a partir do dossiê vigente e do papel `Paid` ou `Both` no mix. |

`Queue` e `Create` de execução ou proposta com `workspaceId` vazio devolvem `Agents.WorkspaceRequired`. `ClientDossier.Create` com `workspaceId` vazio devolve o mesmo código.

### Transições de `AgentRun`

| De | Para | Método |
| :--- | :--- | :--- |
| — | `Queued` | `Queue` |
| `Queued` | `Running` | `MarkRunning` |
| `Running` | `Succeeded` | `Complete` |
| `Running` | `Failed` | `Fail` |
| `Succeeded` | `Succeeded` | `Complete` de novo (idempotente; não grava erro) |
| `Failed` | `Failed` | `Fail` de novo (idempotente; conserva `FailureCode` e `FailureDescription`) |

`MarkRunning` fora de `Queued`, `Complete` e `Fail` fora de `Running`, `Complete` em `Failed` e `Fail` em `Succeeded` devolvem `Agents.InvalidTransition` e não alteram status nem erro já gravado. `Queue` com `attempt` menor que 1 devolve o mesmo código e não cria a execução.

### Enfileirar execução (Subfase 3.1)

`EnqueueAgentRunCommand` recebe `WorkspaceId`, `AgentKind`, `InputHash` e `CorrelationId`. Exige `agents.runs.write` (`TenantPermission.AgentsRunsWrite`), no mesmo desenho de carteira de `agents.dossier.write`. Não chama modelo nem publica no broker antes do commit. Qualquer `AgentKind` já existente usa o mesmo cano. Não há kind de teste novo: o agente falso é `IAgentRunExecutor`, não um valor do enum.

A chave é `{workspaceId:D}:{AgentKind}:{inputHash}`. Exemplo: `7c9e6679-7425-40de-944b-e07fc1f90ae7:Seo:abc123`. O hash é opaco, aparado, sem `:` e com no máximo 128 caracteres, para a chave caber em `nvarchar(256)`. Fora disso, `Agents.IdempotencyKeyInvalid`, sem consultar repositório.

A decisão usa a linha de maior `Attempt` da chave. Empate de tentativa desempata por `QueuedAtUtc` descendente.

| Última linha | Dossiê vigente | Resultado |
| :--- | :--- | :--- |
| `Queued` ou `Running` | não é consultado | `Agents.RunInProgress` com o `RunId` dessa linha. Sem outbox. |
| `Succeeded` | não é consultado | Snapshot (`RunId`, `Status`, `Attempt`) dessa linha. Sem segunda linha e sem outbox. |
| Ausente ou `Failed` | ausente | `Agents.DossierNotFound`. A linha `Failed` permanece. |
| Ausente ou `Failed` | `Current` | Nova linha `Queued` se o kind não exige handoff, ou se o destino tem handoff `Current`. A tentativa é `1`, ou a anterior mais um. A linha `Failed` não muda. Outbox na mesma transação. `SocialIdeation` e kinds pagos sem handoff vigente: `Agents.HandoffStale`, sem outbox. |

O índice único filtrado `IX_AgentRuns_Workspace_Kind_Key_Active` impede duas linhas `Queued` ou `Running` da mesma `(WorkspaceId, Kind, IdempotencyKey)`. Linhas `Failed` e `Succeeded` podem repetir a chave. Se o commit perder a corrida concorrente, o handler relê a linha ativa e devolve `Agents.RunInProgress` com o `RunId` vencedor, sem segunda outbox. Se a releitura não achar linha ativa, devolve `Agents.RunEnqueueFailed`.

Tenant não resolvido nesse caminho de criação devolve `Messaging.TenantRequired` e não commita. Replay de sucesso e conflito de corrida ativa não exigem tenant, dossiê nem handoff. Nova tentativa depois de `Failed` consulta dossiê e, no social e no pago, o handoff vigente.

A outbox só nasce com a linha nova. O envelope é operacional, `messageType` `agents.run.requested.v1`, com `eventId`, `correlationId` da corrida, `occurredOnUtc` e `tenantId`. O payload JSON tem só `tenantId` e `runId`. Não leva hash, dossiê, prompt nem segredo. A routing key é o próprio `messageType` (`agents.run.requested.v1`). A fila é `admetricspro.agents.run-requested`.

Com `Messaging:Enabled=true`, o POST devolve a linha `Queued` e o dispatcher publica depois do commit. Com `Messaging:Enabled=false`, depois de `CommitQueuedAsync` o handler envia `ExecuteAgentRunCommand` no processo. A linha de outbox permanece `Pending`. Replay de `Succeeded` e conflito `Agents.RunInProgress` não disparam essa execução.

`ExecuteAgentRunCommand` devolve `Result`. Corrida inexistente é `Agents.RunNotFound` (ack). `Succeeded` e `Failed` não reabrem a linha e não gravam segunda proposta. `Queued` passa a `Running`. O `IAgentRunExecutor` devolve `AgentRunExecutionOutcome` com o JSON candidato, se o provedor foi chamado e o uso reportado. O `FakeAgentRunExecutor` devolve `{"schema":"agents.fake.v1"}`, marca `ProviderCalled = true` e reporta a tabela pessimista do kind. No host, `HostAgentRunExecutor` despacha `Seo` para `BuildSeoReportCommand` depois de ler o dossiê vigente (`Agents.DossierNotFound` se ausente), o nome do workspace, a oferta e a praça; sucesso ou crawl tentado liquida `SiteCrawls: 1` e os `LanguageTokens` da síntese (0 se o modelo não rodou). Falha da síntese não falha a corrida: o relatório determinístico segue com `Site.SummaryUnavailable`. Depois do relatório gravado, o host tenta `GenerateSiteReportPdfCommand`. Falha do PDF (`Storage.WriteFailed` ou `Site.PdfRenderFailed`) não falha a corrida nem a proposta `PendingApproval`. `Geo` segue o mesmo desenho com `BuildGeoReportCommand`: reuso de snapshot liquida `SiteCrawls: 0`; crawl real liquida `SiteCrawls: 1`. Sem dossiê: `Agents.DossierNotFound`. `SocialIdeation` relê `ContentIdeaPackGeneration` pelo hash `N` da chave idempotente, monta o dossiê no host e envia `ExecuteSocialIdeationCommand`. Sem estratégia vigente: `Social.StrategyRequired`. JSON recusado duas vezes: `Social.IdeaPackInvalid`. Sucesso devolve o JSON fino com `packId` e liquida os `LanguageTokens` reportados. `ImageGeneration` envia `ExecutePostImageGenerationCommand` e devolve `{"schema":"social.post-image.v1","postId":"..."}`. `VideoGeneration` envia `ExecutePostVideoGenerationCommand` e devolve `{"schema":"social.post-video.v1","postId":"..."}`; sucesso liquida `VideoSeconds` pela duração sondada, arredondada para cima. Os kinds pagos seguem no fake. Falha do comando de relatório vira falha do executor com o código `Site.*`. Em qualquer falha posterior ao executor, `ExecuteAgentRun` chama `CompensateAsync`: o host envia `DiscardSiteReportCommand` para `Seo`/`Geo` e `DiscardSocialIdeationPackCommand` para `SocialIdeation`; o fake é no-op. Compensate é melhor esforço e não mascara `Agents.ProposalInvalid`. Falha transitória (`ITransientIntegrationFailure`) deixa a linha em `Running`, sem proposta, e o consumidor chama `ScheduleForConsumerRetry` na mesma outbox, sem inbox. O consumidor não abre persistência de Agents sem `tenantId` no envelope (`Messaging.TenantRequired`) e não ramifica por kind.

### Gate e materialização da proposta (Subfase 4.1)

Contrato: entra JSON, sai `Result<ProposalDocument>`. `ProposalDocument` guarda só o JSON aceito, sem prompt e sem resposta crua extra.

`IProposalGate.EvaluateAsync(payloadJson, cancellationToken)` é a porta. `IProposalGateRegistry.Resolve(AgentKind)` devolve o gate do kind. Kind sem gate devolve `Agents.ProposalInvalid`. `AddAgentsModule` registra o `NonEmptyJsonProposalGate` para os dez valores de `AgentKind`. No host completo, o kind `Seo` passa a `SeoProposalGate` (roadmap 01, subfase 3.2): o JSON precisa citar um relatório SEO existente com indexação medida. O kind `Geo` passa a `GeoProposalGate` (roadmap 01, subfase 4.2): o JSON precisa citar um relatório GEO existente com `crawlRan` e `pagesCrawled >= 1`. O kind `SocialIdeation` passa a `SocialIdeationProposalGate` (roadmap 02, fase 2): o JSON fino precisa citar um `ContentIdeaPack` existente em `Proposed`. O kind `ImageGeneration` passa a `ImageGenerationProposalGate` (roadmap 02, fase 4): o JSON fino precisa citar um post existente com mídia gerada. O kind `VideoGeneration` passa a `VideoGenerationProposalGate` (roadmap 02, fase 5): o JSON fino precisa citar um post existente com MP4 gerado. Os demais kinds seguem no gate genérico até o roadmap deles.

O gate genérico recusa `null`, string vazia, só espaços, JSON inválido e JSON que não é objeto (`[]`, `"texto"`, número, booleano, `null` JSON). Aceita objeto JSON mínimo. O documento guarda o JSON aparado.

Depois do executor:

| Resultado | Corrida | Proposta |
| :--- | :--- | :--- |
| Gate aceita o JSON | `Succeeded` | Uma linha `PendingApproval` versão 1 ligada ao `runId`, no mesmo `CommitAsync` do `Complete`. |
| Payload recusado ou kind sem gate | `Failed` com `Agents.ProposalInvalid` | Nenhuma linha. |
| Falha de negócio do executor | `Failed` com o código do executor | Nenhuma linha. |
| Falha transitória | permanece `Running` | Nenhuma linha. |
| Retry de `Running` que já tem proposta daquele `runId` | `Succeeded` | Não insere outra. `GetByRunIdAsync` devolve a de maior versão. |

Não há índice único em `RunId`: `Supersede` copia o mesmo `runId` para a versão seguinte. Aprovar e recusar entram na subfase 4.2. Ler a vigente entra na subfase 4.3. Materializar a proposta não publica, não gera mídia e não cria campanha.

### Decisão humana (Subfase 4.2)

`DecideAgentProposalCommand` recebe `ProposalId`, `WorkspaceId`, `Decision` (`Approve` ou `Reject`) e `Comment`. Exige `agents.proposal.decide` (`TenantPermission.AgentsProposalDecide`), com carteira quando o papel exige. Owner, Admin, SquadLeader e MediaManager decidem. Analyst e Guest não têm a permissão. O `decidedByUserId` sai de `ICurrentUserContext`; o corpo HTTP não envia o usuário.

O handler carrega a proposta por `GetByIdAsync`. Ausente ou de outro workspace: `Agents.ProposalNotFound`. `Approve` e `Reject` no agregado gravam `ApprovalDecision` e o novo status no mesmo `CommitAsync` do `AgentsUnitOfWork`. Recusa sem comentário: `Agents.RejectCommentRequired`. Comentário acima de 2000 caracteres: `Agents.DecisionCommentInvalid`. Proposta `Approved`, `Rejected` ou `Superseded`: `Agents.ProposalSuperseded`.

O DTO de retorno traz `proposalId`, `workspaceId`, `agentKind`, `runId`, `version`, `status`, `decidedByUserId`, `decidedAtUtc` e `comment`. Não inclui `payloadJson`, prompt nem resposta crua do modelo.

Depois do commit de Agents, o host grava `TenantAuditLog` com ação `Agents.ProposalApproved` ou `Agents.ProposalRejected`, recurso `AgentProposal` e `resourceId` da proposta. Os detalhes levam workspace, kind, versão e comentário. Agents não referencia o repositório de auditoria de Tenants. Falha dessa gravação não desfaz a decisão já persistida.

Aprovar ou recusar aqui não publica, não gera mídia e não cria campanha. Aprovar uma pendente aposenta a `Approved` anterior do mesmo workspace e kind, no mesmo commit, conforme a subfase 4.3. Recusar não altera a vigente. Aprovar `Strategist` também grava os handoffs da subfase 5.1 no mesmo commit. Sem dossiê vigente nessa aprovação: `Agents.DossierNotFound`, sem mutar a proposta.

### Vigência da proposta aprovada (Subfase 4.3)

Para o mesmo `WorkspaceId` e `AgentKind` existe no máximo uma proposta `Approved`. Essa linha é a vigente. Versão continua por linhagem da corrida: `Create` nasce na versão 1, e duas corridas distintas podem ter versão 1. A unicidade da vigente é por status, não por número de versão.

`MarkSuperseded` aposenta uma `Approved` sem criar sucessora e conserva a `ApprovalDecision`. `Supersede` continua sendo a substituição de linhagem: marca a atual e abre a versão seguinte em `PendingApproval`. Aprovar uma pendente lista as outras `Approved` do par workspace+kind, chama `MarkSuperseded` em cada uma e commita junto com a nova decisão. Recusar não mexe na vigente. Aprovar Seo não aposenta Geo, nem a vigente de outro workspace.

`SelectCurrentApproved` devolve a `Approved` de maior `Version`. Empate desempata pelo `Id` descendente. Sem aprovada, `Agents.ProposalNotFound`. `GetCurrentApprovedProposalQuery` exige `agents.read`. O DTO inclui `payloadJson` do documento aceito pelo gate e omite prompt e resposta crua do modelo.

O índice único filtrado `IX_AgentProposals_Workspace_Kind_Approved` impede duas `Approved` do mesmo `(WorkspaceId, Kind)`. A migração `AddCurrentApprovedProposalUniqueIndex` primeiro marca como `Superseded` as `Approved` duplicadas legado da 4.2, conservando a de maior versão (empate: maior `Id`), e só então cria o índice.

Aprovar continua sem publicar, sem gerar mídia e sem criar campanha. A 4.3 não grava handoff; a 5.1 grava o da estratégia no mesmo commit da aprovação.

### Transições de `AgentProposal`

| De | Para | Método |
| :--- | :--- | :--- |
| — | `PendingApproval` versão 1 | `Create` |
| `PendingApproval` | `Approved` | `Approve` |
| `PendingApproval` | `Rejected` | `Reject` |
| `PendingApproval` | `Superseded`, e nasce versão + 1 em `PendingApproval` | `Supersede` |
| `Approved` | `Superseded`, e nasce versão + 1 em `PendingApproval` | `Supersede` |
| `Approved` | `Superseded`, sem sucessora | `MarkSuperseded` |

`Supersede` a partir de `Rejected` ou `Superseded` devolve `Agents.ProposalSuperseded` e não cria sucessora. `MarkSuperseded` fora de `Approved` devolve o mesmo código e não troca o status nem a decisão. `Approve` e `Reject` em `Approved`, `Rejected` ou `Superseded` devolvem o mesmo código e não trocam status nem a decisão já gravada. `Agents.ApprovalRequired` não sai destes métodos.

### Dossiê do cliente

`ClientDossier.Create` nasce na versão 1 com status `Current`. `Replace` valida o payload novo antes de alterar a revisão atual: se o payload falha, a revisão permanece `Current` com o conteúdo anterior. Se o payload passa, a revisão atual fica `Superseded` (os campos antigos continuam nela) e a sucessora nasce com outro `Id`, o mesmo `WorkspaceId`, versão incrementada e status `Current`. `Replace` numa revisão já `Superseded` devolve `Agents.DossierInvalid` e não cria sucessora.

`SelectCurrent` percorre a sequência e devolve a de maior `Version` cujo status não é `Superseded`. Sequência vazia, nula ou só com revisões substituídas devolve `Agents.DossierNotFound`.

| De | Para | Método |
| :--- | :--- | :--- |
| — | `Current` versão 1 | `Create` |
| `Current` | `Superseded`, e nasce versão + 1 em `Current` | `Replace` com payload válido |
| `Superseded` | `Superseded` | `Replace` de novo (`Agents.DossierInvalid`, sem sucessora) |

Contrato. Texto é aparado. `null` nas três listas de restrição vira lista vazia. Lista de canais vazia é válida; `null` não é.

| Campo | Regra |
| :--- | :--- |
| `siteUrl` | Absoluta, esquema `https` sem diferenciar maiúsculas, host não vazio, no máximo 2048 caracteres. Grava a string aparada, sem reescrever o caminho. `http`, relativa, vazia ou sem host falham. |
| `offer` | Obrigatória, no máximo 1000 caracteres. |
| `icp` | Obrigatório, no máximo 1000 caracteres. |
| `monthlyMediaBudget` | `decimal` `>= 0`. Zero passa. Sem moeda e sem teto superior. |
| `channels` | Só os valores de `AcquisitionChannel`, sem duplicata. Valor fora do enum falha. |
| `market.country` | Obrigatório, 1 a 80 caracteres. Texto livre, sem código ISO. |
| `market.city` | Opcional, até 80 caracteres. `null` ou só espaços viram ausência. Cidade com país vazio falha. |
| `restrictions.*` | Até 20 itens por lista. Cada item, após aparar, tem de 1 a 120 caracteres. Item vazio ou duplicata na mesma lista (sem diferenciar maiúsculas) falha. |

Os tetos estão em `DossierLimits`.

### Handoff da estratégia (Subfase 5.1)

`AgentHandoff` registra que uma proposta aprovada autoriza o próximo agente. O handoff não enfileira a corrida destino, não publica, não gera mídia e não cria campanha. `Open` com `workspaceId` vazio devolve `Agents.WorkspaceRequired`. `OpenFromApprovedStrategy` exige proposta `Approved` de `Strategist`, dossiê `Current` do mesmo workspace e JSON `agents.strategy.v1`. Origem `PendingApproval`, `Rejected` ou de outro kind: `Agents.ApprovalRequired`. Dossiê de outro workspace ou já `Superseded`: `Agents.DossierNotFound`. JSON que não parseia: `Agents.ProposalInvalid` (ou `Strategy.MissingOffer` se a oferta ou o ICP estiverem vazios). A aprovação valida o documento antes de gravar a decisão, então a proposta permanece `PendingApproval`.

`MarkStale` em `Current` passa a `Stale`. A segunda chamada é idempotente e conserva `Stale`.

Aprovar `Strategist` abre `SocialIdeation` sempre, mesmo com lista de canais vazia. Kind pago só nasce quando o canal Ads correspondente está no dossiê vigente no instante da aprovação **e** o mix da proposta marca esse canal com papel `Paid` ou `Both`. Papel `Organic`, canal Ads ausente no mix ou canal fora do dossiê não geram kind pago. Canal orgânico não gera kind pago. Trocar o dossiê depois da aprovação não reescreve handoffs. Handoffs já `Current` de estratégias aprovadas antes da fase 6 permanecem até a próxima aprovação. A próxima aprovação usa o dossiê vigente daquele momento e o mix da nova proposta. Aprovar libera o planejamento dos roadmaps 02 e 03. Não gera post nem campanha.

| Origem | Destinos |
| :--- | :--- |
| `Strategist` `Approved` | `SocialIdeation` sempre. `PaidMeta` se `MetaAds` no dossiê e papel `Paid` ou `Both`. `PaidGoogle` se `GoogleAds` e o mesmo papel. `PaidTikTok` se `TikTokAds` e o mesmo papel. `PaidBing` se `MicrosoftAds` e o mesmo papel. |
| Pacote de ideias `Approved` (roadmap 02, fase 3) | `ImageGeneration` se houver ideia de imagem, carrossel ou Story estático não dropada. `VideoGeneration` se houver Reel, TikTok ou Story em vídeo não dropada. |

O handoff do pacote usa origem `SocialIdeation` e `sourceProposalId` da proposta da corrida. Não enfileira `AgentRun`, não gera arquivo e não marca `Stale` os handoffs da estratégia. `POST /api/v1/agents/runs` continua recusando `ImageGeneration` e `VideoGeneration`. A corrida de imagem nasce só no POST de geração de imagem do post. A corrida de vídeo nasce só no POST de geração de vídeo do post. A linha de verba paga entra no roadmap 03 e reutiliza este agregado.

No mesmo `CommitAsync` da decisão: aposenta a `Approved` anterior de `Strategist`, marca `Stale` os handoffs `Current` do workspace e insere os novos `Current`. Recusar `Strategist` e aprovar `Seo` ou `Geo` não gravam handoff.

`POST /api/v1/agents/runs` não recebe `handoffId`. Para `SocialIdeation` e kinds pagos, o handler busca o handoff vigente daquele destino no workspace. Ausente ou `Stale` devolve `Agents.HandoffStale`. `Seo`, `Geo` e `Strategist` continuam exigindo só dossiê vigente. `ImageGeneration` e `VideoGeneration` não entram neste gate.

| De | Para | Método |
| :--- | :--- | :--- |
| — | `Current` | `Open` / `OpenFromApprovedStrategy` |
| `Current` | `Stale` | `MarkStale` |
| `Stale` | `Stale` | `MarkStale` de novo (idempotente) |

### Consulta de handoffs para a UI (Subfase 5.2)

`GET /api/v1/agents/handoffs?workspaceId=` lê os handoffs do workspace e classifica os cinco destinos da 5.1: `SocialIdeation`, `PaidMeta`, `PaidGoogle`, `PaidTikTok` e `PaidBing`. `Seo`, `Geo`, `Strategist`, `ImageGeneration` e `VideoGeneration` ficam de fora. O domínio continua com `HandoffStatus.Current` e `Stale`. Os rótulos `Eligible`, `Blocked` e `Stale` existem só no DTO da Application.

Um destino entra em no máximo uma lista:

| Lista | Quando |
| :--- | :--- |
| `eligible` | Existe handoff `Current` daquele destino. `POST /runs` desse kind passa no gate da 5.1. |
| `stale` | Não há `Current`, e existe ao menos um `Stale`. Usa a linha `Stale` de maior `CreatedAtUtc`; empate pelo maior `Id`. |
| `blocked` | Não há linha `Current` nem `Stale`. Inclui estratégia ainda não aprovada e kind pago cujo canal não gerou handoff. |

Trocar o dossiê depois da aprovação não reescreve handoff: um `PaidMeta` `Current` permanece elegível mesmo se `MetaAds` sair do dossiê. Um `PaidGoogle` sem linha permanece bloqueado mesmo se `GoogleAds` entrar depois. Sem dossiê e sem handoff, o `GET` devolve `200` com os cinco destinos em `blocked`. A consulta não devolve `Agents.DossierNotFound` e não altera `agents.AgentHandoffs`.

Dentro de cada lista a ordem é `SocialIdeation`, `PaidMeta`, `PaidGoogle`, `PaidTikTok`, `PaidBing`. O JSON não inclui prompt, `payloadJson` nem resposta crua do modelo.

Exemplo do corpo do dossiê vigente. O `PUT` envia este objeto sem `id`, `version` e `status`. O envelope `Result` está na seção HTTP.

```json
{
  "id": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
  "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "version": 1,
  "status": "Current",
  "siteUrl": "https://cliente.example/oferta",
  "offer": "Consultoria de tráfego pago",
  "icp": "Agências de médio porte no Brasil",
  "monthlyMediaBudget": 5000.00,
  "channels": ["OrganicInstagram", "MetaAds"],
  "market": {
    "country": "Brasil",
    "city": "São Paulo"
  },
  "restrictions": {
    "forbiddenTerms": ["garantido"],
    "competitors": ["Concorrente A"],
    "disallowedClaims": ["resultado em 7 dias"]
  },
  "destinationHostAllowlist": []
}
```

## 6. Persistência

Banco do tenant, schema `agents`, histórico exclusivo `agents.__EFMigrationsHistory`. As migrações são `Initial_AgentsSchema`, `AddClientDossiers`, `MapSharedIntegrationOutbox`, `AddActiveAgentRunUniqueIndex`, `AddCurrentApprovedProposalUniqueIndex`, `AddAgentHandoffs`, `AddAgentUsageLedger` e `AddPaidPlanDossierAllowlistAndAutonomyPolicy`. `MapSharedIntegrationOutbox` só atualiza o modelo: o `Up` não cria tabela. `AddActiveAgentRunUniqueIndex` cria o índice único filtrado da corrida ativa. `AddCurrentApprovedProposalUniqueIndex` repara `Approved` duplicadas e cria o índice único filtrado da proposta vigente. `AddAgentHandoffs` cria `agents.AgentHandoffs` e o índice único filtrado do handoff vigente. `AddAgentUsageLedger` cria `agents.AgentUsageMonths` e `agents.AgentUsageReservations`. O contexto mapeia `messaging.IntegrationOutboxMessages` com `ExcludeFromMigrations` e grava essa linha no mesmo `SaveChanges` da corrida. A tabela nasce na migração operacional do tenant, não no histórico `agents`. O contexto não mapeia `Workspace`, o cofre OAuth nem o branding, e não abre `TenantOperationalDbContext`. Nenhuma coluna guarda token, segredo, senha, chave de API, connection string, prompt ou credencial. `PayloadJson` da proposta é JSON opaco. O `PayloadJson` da outbox é o envelope, sem segredo. As listas do dossiê ficam em JSON de texto, não em `varbinary`.

O host chama `IAgentsSchemaMigrator` depois das migrações operacional, social e analytics: no provisionamento de um tenant novo e, no startup, para tenants `Active` e `Trial` quando `DatabaseMigrations:ApplyMasterMigrationsOnStartup` está ligado e o papel do processo é `Api` ou `All`. Fora do ambiente `Testing`.

### `agents.AgentRuns`

| Coluna | Tipo | Notas |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | Chave primária, gerada pelo agregado. |
| `WorkspaceId` | `uniqueidentifier` | Obrigatório. |
| `Kind` | `nvarchar(32)` | Nome do enum `AgentKind`. |
| `IdempotencyKey` | `nvarchar(256)` | `{workspaceId:D}:{AgentKind}:{inputHash}`. Pode repetir: outra linha nasce quando a de maior tentativa está `Failed`. |
| `CorrelationId` | `uniqueidentifier` | Obrigatório. |
| `Status` | `nvarchar(32)` | Nome do enum `AgentRunStatus`. |
| `Attempt` | `int` | A primeira fila grava 1. A tentativa seguinte à última `Failed` grava o número anterior mais um, numa linha nova. |
| `FailureCode` | `nvarchar(128)` | Nulo até a falha. |
| `FailureDescription` | `nvarchar(1024)` | Nulo até a falha. |
| `QueuedAtUtc` | `datetime2` | Relido com `DateTimeKind.Utc`. |

Índice não único em `(WorkspaceId, Kind, IdempotencyKey)` para leitura da maior tentativa. Índice único filtrado `IX_AgentRuns_Workspace_Kind_Key_Active` nas mesmas colunas, só para `Status IN ('Queued', 'Running')`.

### `agents.AgentProposals`

| Coluna | Tipo | Notas |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | Chave primária. |
| `WorkspaceId` | `uniqueidentifier` | Obrigatório. |
| `Kind` | `nvarchar(32)` | Nome do enum `AgentKind`. |
| `RunId` | `uniqueidentifier` | Execução de origem. |
| `PayloadJson` | `nvarchar(max)` | JSON opaco. String vazia é aceita. |
| `Version` | `int` | A primeira é 1. |
| `Status` | `nvarchar(32)` | Nome do enum `ProposalStatus`. |

O índice único filtrado `IX_AgentProposals_Workspace_Kind_Approved` em `(WorkspaceId, Kind)` vale só para `Status = Approved`. Duas corridas do mesmo kind podem coexistir em `PendingApproval`. Só uma pode estar `Approved`.

### `agents.ApprovalDecisions`

| Coluna | Tipo | Notas |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | Chave primária. |
| `ProposalId` | `uniqueidentifier` | Único. Chave estrangeira para `AgentProposals`, com cascade. |
| `DecidedByUserId` | `uniqueidentifier` | Obrigatório. |
| `DecidedAtUtc` | `datetime2` | Relido com `DateTimeKind.Utc`. |
| `Comment` | `nvarchar(2000)` | Opcional na aprovação. Obrigatório na recusa. Texto aparado. |

A leitura da proposta inclui a decisão quando a linha existe. Ausência de agregado é `null` no repositório; a regra de negócio continua no agregado.

### `agents.ClientDossiers`

Uma linha por revisão. A vigente é a de `Status = Current`. O índice único filtrado `IX_ClientDossiers_Workspace_Current` impede duas vigentes no mesmo workspace. O índice único `(WorkspaceId, Version)` impede repetir o número da versão. A gravação da sucessora atualiza a anterior para `Superseded` antes de inserir a nova, na mesma transação.

| Coluna | Tipo | Notas |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | Chave primária, gerada pelo agregado. |
| `WorkspaceId` | `uniqueidentifier` | Obrigatório. |
| `SiteUrl` | `nvarchar(2048)` | URL aparada. |
| `Offer` | `nvarchar(1000)` | Obrigatória. |
| `Icp` | `nvarchar(1000)` | Obrigatório. |
| `MonthlyMediaBudget` | `decimal(18,2)` | Zero é válido. |
| `Country` | `nvarchar(80)` | Praça. Obrigatório. |
| `City` | `nvarchar(80)` | Nulo quando o briefing não informa cidade. |
| `ChannelsJson` | `nvarchar(max)` | Nomes de `AcquisitionChannel`, na ordem informada. |
| `ForbiddenTermsJson` | `nvarchar(max)` | Lista JSON. Vazia é `[]`. |
| `CompetitorsJson` | `nvarchar(max)` | Lista JSON. Vazia é `[]`. |
| `DisallowedClaimsJson` | `nvarchar(max)` | Lista JSON. Vazia é `[]`. |
| `DestinationHostAllowlistJson` | `nvarchar(max)` | Hosts extras da URL de destino do plano pago. Ausência no PUT vira `[]`. Teto de 5 hosts. |
| `Version` | `int` | A primeira é 1. |
| `Status` | `nvarchar(32)` | Nome do enum `DossierStatus`: `Current` ou `Superseded`. |

### `agents.PaidAutonomyPolicies`

Uma linha por workspace. Sem linha, a leitura devolve `RecommendOnly` e piso 50. Índice único `IX_PaidAutonomyPolicies_Workspace`.

| Coluna | Tipo | Notas |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | Chave primária. |
| `WorkspaceId` | `uniqueidentifier` | Único. |
| `Mode` | `nvarchar(32)` | `RecommendOnly` ou `PauseAndBudgetDown`. |
| `BudgetFloorPercent` | `decimal(5,2)` | Maior que zero e até 100. Padrão 50. |

### `agents.AgentHandoffs`

Uma linha por autorização. A vigente de um destino é a de `Status = Current`. O índice único filtrado `IX_AgentHandoffs_Workspace_Destination_Current` impede dois `Current` do mesmo `(WorkspaceId, DestinationKind)`. Kinds e status ficam em `nvarchar`. Nenhuma coluna guarda segredo, prompt ou payload de modelo.

| Coluna | Tipo | Notas |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | Chave primária, gerada pelo agregado. |
| `WorkspaceId` | `uniqueidentifier` | Obrigatório. |
| `SourceProposalId` | `uniqueidentifier` | Proposta aprovada que originou o handoff. |
| `SourceKind` | `nvarchar(32)` | Nome do enum `AgentKind`. Nesta fase, `Strategist`. |
| `DestinationKind` | `nvarchar(32)` | Kind autorizado a enfileirar. |
| `Status` | `nvarchar(32)` | Nome do enum `HandoffStatus`: `Current` ou `Stale`. |
| `CreatedAtUtc` | `datetime2` | Relido com `DateTimeKind.Utc`. |

### Ledger mensal (Subfase 6.1)

O ledger é do tenant, no mês civil UTC, não do workspace. Soma `ReservedUnits + ConsumedUnits` por classe. Não guarda prompt, payload de modelo nem segredo.

| Classe | O que conta |
| :--- | :--- |
| `LanguageTokens` | Tokens de linguagem. |
| `Image` | Imagens geradas. |
| `VideoSeconds` | Segundos de vídeo gerados. |
| `SiteCrawl` | Crawls de site. |

Reserva pessimista por `AgentKind` na entrada:

| Kind | Reserva |
| :--- | :--- |
| `Seo`, `Geo` | 1 `SiteCrawl` + 8_000 `LanguageTokens` |
| `Strategist`, `SocialIdeation`, `PaidMeta`, `PaidGoogle`, `PaidTikTok`, `PaidBing` | 8_000 `LanguageTokens` |
| `ImageGeneration` | 1 `Image` por padrão; carrossel reserva uma unidade por slide |
| `VideoGeneration` | 15 `VideoSeconds` |

Ciclo: `Held` no enqueue; `Settled` com o uso reportado quando o provedor foi chamado; `Released` se a falha ocorre antes do provedor. Falha transitória conserva `Held`. Os tetos vêm do plano Master (`PlanAgentUsageLimits`). Fallback por tier quando o catálogo ainda não tem o plano: Trial 50_000 / 10 / 60 / 5; Starter 200_000 / 50 / 300 / 20; Pro 1_000_000 / 200 / 1_800 / 100; Enterprise `int.MaxValue`.

### Flags e kill switches (Subfase 6.2)

O catálogo Master semeia as chaves abaixo. Flags de negócio nascem `IsEnabled=false`, rollout 0. Kill switches nascem desarmados (`IsEnabled=false`, `IsKillSwitch=true`). O host resolve por tenant com `IFeatureFlagService`, no mesmo desenho de `social.planning.agent`. Todas precisam estar ligadas no Backoffice para o tenant usar o agente.

| Chave | Tipo | Efeito |
| :--- | :--- | :--- |
| `agents.studio` | flag | Mestra. Desligada, qualquer corrida nova devolve `Agents.AgentDisabled`. |
| `agents.seo` | flag | Kind `Seo`. |
| `agents.geo` | flag | Kind `Geo`. |
| `agents.strategist` | flag | Kind `Strategist`. |
| `agents.social.ideation` | flag | Kind `SocialIdeation`. |
| `agents.social.image` | flag | Kind `ImageGeneration`. |
| `agents.social.video` | flag | Kind `VideoGeneration`. |
| `agents.paid.meta` | flag | Kind `PaidMeta`. |
| `agents.paid.google` | flag | Kind `PaidGoogle`. |
| `agents.paid.tiktok` | flag | Kind `PaidTikTok`. |
| `agents.paid.bing` | flag | Kind `PaidBing`. |
| `agents.paid.auto-apply` | flag | Não bloqueia `POST /runs`. Avaliação no roadmap 03. |
| `killswitch.agents.dispatch` | kill | Dispatcher não publica `agents.run.requested.v1`; `ExecuteAgentRun` falha com `Agents.DispatchKilled` e libera a reserva. |
| `killswitch.agents.paid-mutations` | kill | `IAgentsPaidMutationGuard` recusa escrita em Integrations com `Agents.PaidMutationsKilled`. |

Ordem no enqueue de corrida nova: replay idempotente, tenant, flags, dossiê, handoff, cota, outbox.

### `agents.AgentUsageMonths`

Uma linha por `(PeriodYear, PeriodMonth, Class)`. `RowVersion` disputa concorrência.

| Coluna | Tipo | Notas |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | Chave primária. |
| `PeriodYear` | `int` | Ano civil UTC. |
| `PeriodMonth` | `int` | Mês civil UTC. |
| `Class` | `nvarchar(32)` | Nome de `AgentUsageClass`. |
| `ReservedUnits` | `int` | Unidades ainda held. |
| `ConsumedUnits` | `int` | Unidades já liquidadas. |
| `RowVersion` | `rowversion` | Concorrência otimista. |

### `agents.AgentUsageReservations`

Uma linha por `(RunId, Class)`.

| Coluna | Tipo | Notas |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | Chave primária. |
| `RunId` | `uniqueidentifier` | Corrida dona da reserva. |
| `Class` | `nvarchar(32)` | Nome de `AgentUsageClass`. |
| `ReservedUnits` | `int` | Unidades pessimistas da entrada. |
| `SettledUnits` | `int` | Uso efetivo após liquidação. |
| `Status` | `nvarchar(32)` | `Held`, `Settled` ou `Released`. |
| `PeriodYear` | `int` | Ano civil UTC da reserva. |
| `PeriodMonth` | `int` | Mês civil UTC da reserva. |

## 7. HTTP — resumo do módulo (Subfase 1.4)

### `GET /api/v1/agents/status`

- **Autenticação:** esquema `Tenant` (JWT). Tenant ausente cai na autorização já padronizada (`Auth.Unauthorized`).
- **Autorização:** `TenantPermission.AgentsRead` (`agents.read`), com validação de carteira quando o papel exige. A consulta declara a permissão com o atributo de `BuildingBlocks.Application`. Agents não grava a tabela de permissões e não referencia `Tenants.Application`.
- **Query:** `workspaceId` (GUID obrigatório).

O controller só traduz `Result` em status HTTP. Não consulta o workspace em Tenants: identificador vazio falha no handler com `Agents.WorkspaceRequired`; identificador preenchido devolve as contagens do schema `agents`, mesmo quando ainda não há linhas.

`runs` é a quantidade de linhas em `agents.AgentRuns` daquele workspace. `pendingApprovals` é a quantidade de propostas em `PendingApproval`. Proposta aprovada, recusada ou substituída não entra nessa contagem.

#### Exemplo de resposta (`200 OK`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "runs": 0,
    "pendingApprovals": 0
  }
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | Usuário sem `AgentsRead` ou fora da carteira |
| `Agents.WorkspaceRequired` | 400 | `workspaceId` vazio |

## 8. HTTP — dossiê do cliente (Subfase 2.2)

### `PUT /api/v1/agents/dossiers/{workspaceId}`

- **Autenticação:** esquema `Tenant` (JWT).
- **Autorização:** `TenantPermission.AgentsDossierWrite` (`agents.dossier.write`), com carteira quando o papel exige. Owner e Admin gravam em qualquer workspace. SquadLeader e MediaManager gravam na carteira. Analyst e Guest não têm a permissão. O comando declara o atributo de `BuildingBlocks.Application`. Agents não grava a tabela de permissões e não referencia `Tenants.Application`.
- **Rota:** `workspaceId` (GUID). Vazio devolve `Agents.WorkspaceRequired` antes do `ICommandBus`.
- **Corpo:** o briefing, sem `id`, `version` ou `status`. Canais são os nomes do enum. Nome desconhecido devolve `Agents.DossierInvalid` sem exceção de binding.

Cada `PUT` bem-sucedido grava uma revisão nova. A anterior fica `Superseded` e não é apagada. Payload inválido não commita e não troca a vigente. O controller não consulta Tenants: um workspace ainda não cadastrado no catálogo de clientes também cria a versão 1.

#### Exemplo de pedido

```json
{
  "siteUrl": "https://cliente.example/oferta",
  "offer": "Consultoria de tráfego pago",
  "icp": "Agências de médio porte no Brasil",
  "monthlyMediaBudget": 5000.00,
  "channels": ["OrganicInstagram", "MetaAds"],
  "market": {
    "country": "Brasil",
    "city": "São Paulo"
  },
  "restrictions": {
    "forbiddenTerms": ["garantido"],
    "competitors": ["Concorrente A"],
    "disallowedClaims": ["resultado em 7 dias"]
  },
  "destinationHostAllowlist": ["lp.cliente.example"]
}
```

#### Exemplo de resposta (`200 OK`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "id": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "version": 1,
    "status": "Current",
    "siteUrl": "https://cliente.example/oferta",
    "offer": "Consultoria de tráfego pago",
    "icp": "Agências de médio porte no Brasil",
    "monthlyMediaBudget": 5000.00,
    "channels": ["OrganicInstagram", "MetaAds"],
    "market": {
      "country": "Brasil",
      "city": "São Paulo"
    },
    "restrictions": {
      "forbiddenTerms": ["garantido"],
      "competitors": ["Concorrente A"],
      "disallowedClaims": ["resultado em 7 dias"]
    },
    "destinationHostAllowlist": ["lp.cliente.example"]
  }
}
```

### `GET /api/v1/agents/dossiers/{workspaceId}`

- **Autorização:** `TenantPermission.AgentsRead` (`agents.read`).
- Devolve só a revisão vigente. Não lista o histórico. Sem linha, `Agents.DossierNotFound`.

O corpo de sucesso é o mesmo `Result<ClientDossierDto>` do `PUT`.

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | `PUT` sem `AgentsDossierWrite`, `GET` sem `AgentsRead`, ou fora da carteira |
| `Agents.WorkspaceRequired` | 400 | `workspaceId` vazio |
| `Agents.DossierInvalid` | 400 | URL, oferta, ICP, orçamento, canal, praça, restrição ou allowlist de hosts fora do contrato |
| `Agents.DossierNotFound` | 404 | `GET` sem revisão vigente |

## 9. UI — dossiê do cliente (Subfase 2.3)

A agência edita o briefing vigente no Blazor. O componente `ClientDossierForm` fala só com `IAgentsClient` (`WebApp.Services.Agents`), que chama a Web API. Não há `DbContext`, `ICommandBus` de persistência, SDK de modelo nem storage no frontend.

| Rota | Quando |
| :--- | :--- |
| `/workspaces/{workspaceId}/agents/dossier` | Abre o dossiê daquele workspace e torna o workspace ativo na sessão. |
| `/agents/dossier` | Atalho da barra lateral («Dossiê do cliente», depois de «Estúdio de agentes»). Usa o workspace já selecionado. |

Sem workspace selecionado, a página pede a seleção na barra lateral e não monta o formulário.

### Campos

URL do site, oferta, ICP, orçamento mensal de mídia, os sete canais (nenhum marcado é válido), país, cidade e três listas: termos proibidos, concorrentes e promessas que não podem ser feitas. Cada lista é uma linha por item, no teto de `DossierLimits` (20 itens, 120 caracteres). Versão e situação são só leitura. O `PUT` não envia `id`, `version` nem `status`.

### Estados

| Estado | O que a tela faz |
| :--- | :--- |
| Carga com `Agents.DossierNotFound` | Formulário vazio, sem alerta. A primeira gravação abre a versão 1. |
| Carga ou gravação com outro código | Alerta com o código estável e a descrição do envelope. `Agents.DossierInvalid` não aponta o campo. O texto digitado permanece. |
| Gravação com sucesso | Mostra «Dossiê salvo» e a versão devolvida, que passa a ser a vigente. |
| `Auth.Forbidden` | O mesmo alerta dos demais erros. A tela não duplica a matriz de papéis. Ler exige `agents.read`; gravar exige `agents.dossier.write`. |

### Erros de borda do cliente HTTP

Não entram no catálogo de domínio. O cliente devolve `Result` e não lança essas falhas.

| Código | Quando |
| :--- | :--- |
| `Agents.InvalidResponse` | O corpo não é um envelope `Result`. |
| `Agents.NetworkError` | A chamada HTTP falha antes de um envelope. A descrição inclui a mensagem da exceção de transporte. |
| `Agents.WorkspaceRequired` | O cliente recusa `workspaceId` vazio e não abre a rede. |

## 10. HTTP — enfileirar execução (Subfase 3.2)

### `POST /api/v1/agents/runs`

- **Autenticação:** esquema `Tenant` (JWT).
- **Autorização:** `TenantPermission.AgentsRunsWrite` (`agents.runs.write`), com carteira quando o papel exige. Owner, Admin, SquadLeader e MediaManager enfileiram. Analyst e Guest não têm a permissão. Agents não grava a tabela de permissões.
- **Corpo:** `workspaceId`, `agentKind` (nome do enum, sem ignorar maiúsculas), `inputHash` e `correlationId` opcional. `correlationId` vazio gera um identificador novo. `workspaceId` vazio devolve `Agents.WorkspaceRequired` antes do `ICommandBus`. Kind desconhecido devolve `Agents.IdempotencyKeyInvalid`. `ImageGeneration` e `VideoGeneration` devolvem `Agents.KindRequiresSocialTrigger`.

Com o broker ligado, o sucesso é `200` e `status` `Queued`. Com o broker desligado, o execute conclui na mesma requisição e o mesmo DTO pode voltar `Succeeded`: `Seo`/`Geo`/`Strategist`/`SocialIdeation` pelo executor do host, os demais kinds pelo agente falso. O acompanhamento posterior usa o `GET` da subfase 3.3. A corrida bem-sucedida desta fase já deixa a proposta pendente descrita na seção do gate. O corpo não inclui `handoffId`. `SocialIdeation` e kinds pagos exigem handoff `Current` daquele destino; ausente ou `Stale` devolve `Agents.HandoffStale`. `Seo`, `Geo` e `Strategist` exigem só dossiê vigente. Replay de `Succeeded` devolve o snapshot mesmo se o handoff já estiver `Stale`, se o teto do mês já estiver estourado ou se as flags tiverem sido desligadas depois. O host lê os tetos com `GetTenantAgentUsageCeilingsQuery` e injeta no comando; o corpo HTTP não muda. Estouro devolve `Agents.QuotaExceeded` (409) sem gravar outbox. Flag do estúdio ou do kind desligada devolve `Agents.AgentDisabled` (403) sem gravar outbox.

#### Exemplo de pedido

```json
{
  "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "agentKind": "Seo",
  "inputHash": "abc123",
  "correlationId": "9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d"
}
```

#### Exemplo de resposta (`200 OK`, broker ligado)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "runId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
    "status": "Queued",
    "attempt": 1
  }
}
```

#### Exemplo de conflito (`409 Conflict`)

O erro é `Agents.RunInProgress` e o JSON inclui `runId` da linha ativa.

```json
{
  "isSuccess": false,
  "isFailure": true,
  "error": {
    "code": "Agents.RunInProgress",
    "description": "Já existe execução ativa para esta chave.",
    "type": 3,
    "runId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910"
  },
  "value": null
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | Sem `AgentsRunsWrite` ou fora da carteira |
| `Agents.WorkspaceRequired` | 400 | `workspaceId` vazio |
| `Agents.IdempotencyKeyInvalid` | 400 | Hash inválido ou `agentKind` desconhecido |
| `Agents.DossierNotFound` | 404 | Sem dossiê vigente na criação |
| `Agents.RunInProgress` | 409 | Já existe execução `Queued` ou `Running` da mesma chave, inclusive após disputa concorrente |
| `Agents.HandoffStale` | 409 | `SocialIdeation` ou kind pago sem handoff `Current` daquele destino |
| `Agents.QuotaExceeded` | 409 | Held + consumed + reserva pessimista ultrapassa o teto mensal da classe |
| `Agents.AgentDisabled` | 403 | `agents.studio` ou a flag do kind desligada para o tenant |
| `Agents.RunEnqueueFailed` | 400 | Unicidade no commit sem linha ativa relida |

#### Exemplo de cota estourada (`409 Conflict`)

```json
{
  "isSuccess": false,
  "isFailure": true,
  "error": {
    "code": "Agents.QuotaExceeded",
    "description": "A cota do plano para agentes foi excedida neste mês.",
    "type": 3
  },
  "value": null
}
```

## 11. HTTP — consultar execução (Subfase 3.3)

### `GET /api/v1/agents/runs/{runId}`

- **Autenticação:** esquema `Tenant` (JWT).
- **Autorização:** `TenantPermission.AgentsRead` (`agents.read`), com carteira quando o papel exige. A consulta declara a permissão com o atributo de `BuildingBlocks.Application`. Agents não grava a tabela de permissões.
- **Rota:** `runId` (GUID). Vazio devolve `400` com `Agents.RunNotFound` antes do `ICommandBus`.
- **Query:** `workspaceId` (GUID obrigatório). Vazio devolve `Agents.WorkspaceRequired`. O identificador entra na consulta para a validação de carteira, no mesmo desenho de `GET /api/v1/agents/status`.

O controller só traduz `Result`. A corrida precisa existir no banco do tenant e pertencer ao `workspaceId` informado. Caso contrário, `Agents.RunNotFound`, sem revelar se a linha existe noutro workspace.

O corpo de sucesso é `Result<AgentRunDto>`. `agentKind` e `status` saem pelo nome do enum. `inputHash` é o terceiro segmento da chave `{workspaceId:D}:{AgentKind}:{inputHash}`. `proposalId` é a proposta de maior versão ligada à corrida, ou nulo. O JSON não inclui prompt, `payloadJson` nem resposta crua do modelo.

#### Exemplo de resposta (`200 OK`, `Queued`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "runId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "agentKind": "Seo",
    "status": "Queued",
    "attempt": 1,
    "failureCode": null,
    "failureDescription": null,
    "inputHash": "abc123",
    "idempotencyKey": "7c9e6679-7425-40de-944b-e07fc1f90ae7:Seo:abc123",
    "correlationId": "9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d",
    "queuedAtUtc": "2026-12-20T20:00:00Z",
    "proposalId": null
  }
}
```

#### Exemplo de resposta (`200 OK`, `Succeeded`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "runId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "agentKind": "Seo",
    "status": "Succeeded",
    "attempt": 1,
    "failureCode": null,
    "failureDescription": null,
    "inputHash": "abc123",
    "idempotencyKey": "7c9e6679-7425-40de-944b-e07fc1f90ae7:Seo:abc123",
    "correlationId": "9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d",
    "queuedAtUtc": "2026-12-20T20:00:00Z",
    "proposalId": "a1b2c3d4-e5f6-4789-abcd-ef0123456789"
  }
}
```

#### Exemplo de resposta (`200 OK`, `Failed`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "runId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "agentKind": "Seo",
    "status": "Failed",
    "attempt": 1,
    "failureCode": "Agents.ProposalInvalid",
    "failureDescription": "O payload da proposta está fora do contrato.",
    "inputHash": "abc123",
    "idempotencyKey": "7c9e6679-7425-40de-944b-e07fc1f90ae7:Seo:abc123",
    "correlationId": "9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d",
    "queuedAtUtc": "2026-12-20T20:00:00Z",
    "proposalId": null
  }
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | Sem `AgentsRead` ou fora da carteira |
| `Agents.WorkspaceRequired` | 400 | `workspaceId` vazio |
| `Agents.RunNotFound` | 400 | `runId` vazio |
| `Agents.RunNotFound` | 404 | Execução inexistente neste tenant ou de outro workspace |

## 12. HTTP — decisão humana (Subfase 4.2)

### `POST /api/v1/agents/proposals/{id}:approve`

- **Autenticação:** esquema `Tenant` (JWT).
- **Autorização:** `TenantPermission.AgentsProposalDecide` (`agents.proposal.decide`), com carteira quando o papel exige. Owner, Admin, SquadLeader e MediaManager decidem. Analyst e Guest não têm a permissão. O comando declara o atributo de `BuildingBlocks.Application`. Agents não grava a tabela de permissões.
- **Rota:** `id` (GUID da proposta).
- **Query:** `workspaceId` (GUID obrigatório). Vazio devolve `Agents.WorkspaceRequired` antes do `ICommandBus`.
- **Corpo:** `{ "comment": "..." }` opcional. Comentário só com espaços vira ausência.

Aprovar grava `Approved` e a `ApprovalDecision`. Não publica, não gera mídia e não cria campanha. Aprovar `Strategist` grava os handoffs vigentes no mesmo commit: `SocialIdeation` sempre e kind pago só com canal Ads no dossiê e papel `Paid` ou `Both` no mix. Sem dossiê vigente nessa aprovação, `Agents.DossierNotFound`. JSON fora de `agents.strategy.v1`: `Agents.ProposalInvalid`, sem gravar a decisão.

#### Exemplo de pedido

```json
{
  "comment": "pode seguir"
}
```

#### Exemplo de resposta (`200 OK`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "proposalId": "a1b2c3d4-e5f6-4789-abcd-ef0123456789",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "agentKind": "Seo",
    "runId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
    "version": 1,
    "status": "Approved",
    "decidedByUserId": "11111111-2222-3333-4444-555555555555",
    "decidedAtUtc": "2026-12-20T21:00:00Z",
    "comment": "pode seguir"
  }
}
```

### `POST /api/v1/agents/proposals/{id}:reject`

- **Autorização:** a mesma `agents.proposal.decide`.
- **Query:** `workspaceId` obrigatório, no mesmo desenho do approve.
- **Corpo:** `{ "comment": "..." }` obrigatório. Vazio, nulo ou só espaços devolve `Agents.RejectCommentRequired`.

#### Exemplo de pedido

```json
{
  "comment": "fora do briefing"
}
```

#### Exemplo de resposta (`200 OK`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "proposalId": "a1b2c3d4-e5f6-4789-abcd-ef0123456789",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "agentKind": "Seo",
    "runId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
    "version": 1,
    "status": "Rejected",
    "decidedByUserId": "11111111-2222-3333-4444-555555555555",
    "decidedAtUtc": "2026-12-20T21:05:00Z",
    "comment": "fora do briefing"
  }
}
```

#### Exemplo de conflito (`409 Conflict`)

```json
{
  "isSuccess": false,
  "isFailure": true,
  "error": {
    "code": "Agents.ProposalSuperseded",
    "description": "A proposta já foi decidida ou substituída por uma versão mais nova.",
    "type": 3
  },
  "value": null
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | Sem `AgentsProposalDecide` ou fora da carteira |
| `Agents.WorkspaceRequired` | 400 | `workspaceId` vazio |
| `Agents.RejectCommentRequired` | 400 | Recusa sem comentário útil |
| `Agents.DecisionCommentInvalid` | 400 | Comentário acima de 2000 caracteres |
| `Agents.ProposalNotFound` | 404 | Proposta inexistente neste tenant ou de outro workspace |
| `Agents.DossierNotFound` | 404 | Aprovar `Strategist` sem dossiê vigente |
| `Agents.ProposalInvalid` | 400 | Aprovar `Strategist` com JSON fora de `agents.strategy.v1` |
| `Agents.ProposalSuperseded` | 409 | Proposta já aprovada, recusada ou substituída |

## 13. HTTP — proposta aprovada vigente (Subfase 4.3)

### `GET /api/v1/agents/proposals/current`

- **Autenticação:** esquema `Tenant` (JWT).
- **Autorização:** `TenantPermission.AgentsRead` (`agents.read`), com carteira quando o papel exige. A consulta declara a permissão com o atributo de `BuildingBlocks.Application`.
- **Query:** `workspaceId` (GUID obrigatório) e `agentKind` (nome do enum, sem ignorar maiúsculas). `workspaceId` vazio devolve `Agents.WorkspaceRequired`. Kind desconhecido devolve `Agents.ProposalInvalid`.

A vigente é a única `Approved` daquele workspace e kind. Sem linha, `Agents.ProposalNotFound`. O corpo de sucesso é `Result<CurrentApprovedProposalDto>` e inclui `payloadJson` do documento aceito pelo gate. Não inclui prompt nem resposta crua do modelo. Ler a vigente não publica, não gera mídia, não cria campanha e não cria handoff.

#### Exemplo de resposta (`200 OK`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "proposalId": "a1b2c3d4-e5f6-4789-abcd-ef0123456789",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "agentKind": "Seo",
    "runId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
    "version": 1,
    "status": "Approved",
    "payloadJson": "{\"schema\":\"agents.fake.v1\"}",
    "decidedByUserId": "11111111-2222-3333-4444-555555555555",
    "decidedAtUtc": "2026-12-20T21:00:00Z",
    "comment": "pode seguir"
  }
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | Sem `AgentsRead` ou fora da carteira |
| `Agents.WorkspaceRequired` | 400 | `workspaceId` vazio |
| `Agents.ProposalInvalid` | 400 | `agentKind` ausente ou desconhecido |
| `Agents.ProposalNotFound` | 404 | Não há proposta `Approved` vigente daquele kind neste workspace |

## 13.1 HTTP — estratégia vigente (roadmap 01, fase 6)

### `GET /api/v1/agents/strategy/current`

- **Autenticação:** esquema `Tenant` (JWT).
- **Autorização:** `TenantPermission.AgentsRead` (`agents.read`), com carteira quando o papel exige. A consulta declara a permissão com o atributo de `BuildingBlocks.Application`.
- **Query:** `workspaceId` (GUID obrigatório). Vazio devolve `Agents.WorkspaceRequired`.

A vigente é a única `Strategist` `Approved` do workspace. Sem linha: `Agents.ProposalNotFound`. Payload que não parseia: `Agents.ProposalInvalid`. O corpo de sucesso é `Result<CurrentStrategyDto>` em `Agents.Contracts`. O DTO traz `strategyProposalId`, funil, mix, mensagens, KPIs, plano 30/60/90, hipóteses, lacunas e `input`. Não inclui prompt, `payloadJson` nem `forbiddenTermsSnapshot`. `GET /api/v1/agents/proposals/current?agentKind=Strategist` permanece para a tela `/agents/strategy`. Ler a vigente não publica, não gera mídia, não cria campanha e não cria handoff. Os roadmaps 02 e 03 recebem este DTO pelo host, via `ICommandBus`, sem referenciar `Agents.Infrastructure`.

#### Exemplo de resposta (`200 OK`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "strategyProposalId": "a1b2c3d4-e5f6-4789-abcd-ef0123456789",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "version": 1,
    "decidedAtUtc": "2026-12-29T18:00:00Z",
    "schema": "agents.strategy.v1",
    "positioning": "Consultoria próxima para agências que precisam de previsibilidade.",
    "offer": "Consultoria de tráfego pago",
    "icp": "Agências de médio porte no Brasil",
    "market": { "country": "Brasil", "city": "São Paulo" },
    "funnel": {
      "attract": { "action": "Publicar prova orgânica semanal" },
      "capture": { "action": "Oferecer diagnóstico na página" },
      "convert": { "action": "Agendar conversa comercial" }
    },
    "channelMix": [
      { "channel": "OrganicInstagram", "role": "Organic", "connected": true, "active": true, "paidSharePercent": null },
      { "channel": "MetaAds", "role": "Paid", "connected": true, "active": true, "paidSharePercent": 100 }
    ],
    "paidReserve": null,
    "messages": {
      "attract": "Mostre o método com prova e recorte de praça.",
      "capture": "Convide para o diagnóstico.",
      "convert": "Feche a conversa com o próximo passo."
    },
    "kpis": [
      { "name": "Leads", "baseline": null, "target": 40 },
      { "name": "CPA", "baseline": null, "target": 80 }
    ],
    "plan": {
      "d30": [ { "action": "Alinhar oferta e página", "owner": "Agency" } ],
      "d60": [ { "action": "Ligar a conta Meta", "owner": "Client" } ],
      "d90": [ { "action": "Revisar mix e hipóteses", "owner": "Agency" } ]
    },
    "hypotheses": [
      { "statement": "Criativo de prova reduz CPA", "channel": "MetaAds", "stopCriterion": "CPA acima de 120 por 7 dias" }
    ],
    "gaps": [ "brandVoice" ],
    "input": {
      "dossierId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
      "dossierVersion": 1,
      "monthlyMediaBudget": 5000,
      "channels": [ "OrganicInstagram", "MetaAds" ],
      "offer": "Consultoria de tráfego pago",
      "icp": "Agências de médio porte no Brasil",
      "market": { "country": "Brasil", "city": "São Paulo" },
      "seoReportId": null,
      "geoReportId": null,
      "paidMetricsPresent": false,
      "socialMetricsPresent": false,
      "connectedChannels": [ "OrganicInstagram" ]
    }
  }
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | Sem `AgentsRead` ou fora da carteira |
| `Agents.WorkspaceRequired` | 400 | `workspaceId` vazio |
| `Agents.ProposalInvalid` | 400 | Payload da vigente fora de `agents.strategy.v1` |
| `Agents.ProposalNotFound` | 404 | Não há `Strategist` `Approved` vigente neste workspace |

## 14. HTTP — handoffs do workspace (Subfase 5.2)

### `GET /api/v1/agents/handoffs`

- **Autenticação:** esquema `Tenant` (JWT).
- **Autorização:** `TenantPermission.AgentsRead` (`agents.read`), com carteira quando o papel exige. A consulta declara a permissão com o atributo de `BuildingBlocks.Application`.
- **Query:** `workspaceId` (GUID obrigatório). Vazio devolve `Agents.WorkspaceRequired` no controller e no handler.

Workspace sem linhas é estado válido: `200` com os cinco destinos em `blocked`. A consulta não cria handoff, não enfileira corrida, não publica, não gera mídia e não cria campanha. O corpo de sucesso é `Result<AgentHandoffsDto>`. Destino bloqueado traz `handoffId`, `sourceProposalId`, `sourceKind`, `status` e `createdAtUtc` nulos.

#### Exemplo de resposta (`200 OK`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "eligible": [
      {
        "destinationKind": "SocialIdeation",
        "state": "Eligible",
        "handoffId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
        "sourceProposalId": "a1b2c3d4-e5f6-4789-abcd-ef0123456789",
        "sourceKind": "Strategist",
        "status": "Current",
        "createdAtUtc": "2026-12-21T21:00:00Z"
      }
    ],
    "blocked": [
      {
        "destinationKind": "PaidGoogle",
        "state": "Blocked",
        "handoffId": null,
        "sourceProposalId": null,
        "sourceKind": null,
        "status": null,
        "createdAtUtc": null
      }
    ],
    "stale": [
      {
        "destinationKind": "PaidMeta",
        "state": "Stale",
        "handoffId": "bbbbbbbb-cccc-dddd-eeee-ffffffffffff",
        "sourceProposalId": "99999999-8888-7777-6666-555555555555",
        "sourceKind": "Strategist",
        "status": "Stale",
        "createdAtUtc": "2026-12-20T18:00:00Z"
      }
    ]
  }
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | Sem `AgentsRead` ou fora da carteira |
| `Agents.WorkspaceRequired` | 400 | `workspaceId` vazio |

## 15. HTTP — listar execuções (Subfase 7.1)

### `GET /api/v1/agents/runs`

- **Autenticação:** esquema `Tenant` (JWT).
- **Autorização:** `TenantPermission.AgentsRead` (`agents.read`), com carteira quando o papel exige. A consulta declara a permissão com o atributo de `BuildingBlocks.Application`.
- **Query:** `workspaceId` (GUID obrigatório). Vazio devolve `Agents.WorkspaceRequired` no controller e no handler.

Workspace sem linhas é estado válido: `200` com lista vazia. A ordem é `QueuedAtUtc` descendente e, no empate, `RunId` descendente. O corpo de sucesso é `Result<IReadOnlyList<AgentRunDto>>`. Cada item reusa o snapshot da subfase 3.3: sem prompt, sem `payloadJson` e sem resposta crua do modelo. Sem paginação nesta subfase.

#### Exemplo de resposta (`200 OK`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": [
    {
      "runId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
      "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
      "agentKind": "Seo",
      "status": "Queued",
      "attempt": 1,
      "failureCode": null,
      "failureDescription": null,
      "inputHash": "studio-v1",
      "idempotencyKey": "7c9e6679-7425-40de-944b-e07fc1f90ae7:Seo:studio-v1",
      "correlationId": "9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d",
      "queuedAtUtc": "2026-12-20T20:00:00Z",
      "proposalId": null
    }
  ]
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | Sem `AgentsRead` ou fora da carteira |
| `Agents.WorkspaceRequired` | 400 | `workspaceId` vazio |

## 16. HTTP — listar propostas pendentes (Subfase 7.1)

### `GET /api/v1/agents/proposals`

- **Autenticação:** esquema `Tenant` (JWT).
- **Autorização:** `TenantPermission.AgentsRead` (`agents.read`), com carteira quando o papel exige. A consulta declara a permissão com o atributo de `BuildingBlocks.Application`.
- **Query:** `workspaceId` (GUID obrigatório). Vazio devolve `Agents.WorkspaceRequired`.

Só entram propostas `PendingApproval` daquele workspace. A ordem é `Version` descendente e, no empate, `ProposalId` descendente. Aprovada, recusada ou substituída não entra. O corpo de sucesso é `Result<IReadOnlyList<PendingAgentProposalDto>>` e inclui `payloadJson` do gate, para a pessoa revisar antes de decidir. Não inclui prompt, resposta crua nem decisão. Sem paginação nesta subfase. A rota de coleção não colide com `GET /proposals/current`.

#### Exemplo de resposta (`200 OK`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": [
    {
      "proposalId": "a1b2c3d4-e5f6-4789-abcd-ef0123456789",
      "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
      "agentKind": "Seo",
      "runId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
      "version": 1,
      "status": "PendingApproval",
      "payloadJson": "{\"schema\":\"agents.fake.v1\"}"
    }
  ]
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | Sem `AgentsRead` ou fora da carteira |
| `Agents.WorkspaceRequired` | 400 | `workspaceId` vazio |

## 17. UI — estúdio de agentes (Subfase 7.1)

A agência opera dossiê, corridas, propostas pendentes e handoffs no Blazor. A página `AgentStudioPage` fala só com `IAgentsClient`, que chama a Web API. Não há `DbContext`, `ICommandBus` de persistência, SDK de modelo nem storage no frontend. A edição do briefing continua na tela da subfase 2.3.

| Rota | Quando |
| :--- | :--- |
| `/workspaces/{workspaceId}/agents` | Abre o estúdio daquele workspace e torna o workspace ativo na sessão. |
| `/agents` | Atalho da barra lateral («Estúdio de agentes», antes de «Dossiê do cliente»). Usa o workspace já selecionado. |

Sem workspace selecionado, a página pede a seleção na barra lateral e não consulta a API.

### Fluxo

1. Lê o dossiê vigente, a lista de corridas, as pendentes e os handoffs.
2. Sem dossiê (`Agents.DossierNotFound`), mostra o estado vazio e o atalho para `/workspaces/{workspaceId}/agents/dossier`. O botão enfileirar fica desligado.
3. Com dossiê, o resumo mostra oferta, URL, ICP e versão, com link para editar.
4. Enfileirar envia `POST /api/v1/agents/runs` com o kind escolhido e `inputHash` `studio-v{versão}` (o hífen evita o separador `:` recusado pela chave idempotente). Depois recarrega as listas. O acompanhamento contínuo de cada linha entra na subfase 7.2.
5. Cada pendente mostra o JSON do gate, um campo de comentário e os botões aprovar e recusar. Recusa sem comentário não chama a API. Aprovar e recusar chamam os `POST` da 4.2 e recarregam. Aprovar não publica, não gera mídia e não cria campanha.
6. Handoffs aparecem em elegíveis, bloqueados e stale.

### Estados

| Estado | O que a tela faz |
| :--- | :--- |
| Dossiê ausente | Alerta e link para o formulário. Listas ainda carregam. |
| Sem corridas ou sem pendentes | Texto de lista vazia. |
| Carga, enqueue ou decisão com falha | Alerta com o código estável e a descrição, inclusive `Agents.QuotaExceeded`, `Agents.HandoffStale`, `Agents.AgentDisabled` e `Auth.Forbidden`. |
| Recusa sem comentário | Alerta local. A API não é chamada. |

### Permissões por ação

A tela não replica a matriz de papéis. Os botões ficam visíveis; a API devolve `Auth.Forbidden` quando falta permissão.

| Ação | Permissão |
| :--- | :--- |
| Abrir o estúdio, ler dossiê, corridas, pendentes e handoffs | `agents.read` |
| Enfileirar corrida | `agents.runs.write` |
| Aprovar ou recusar proposta | `agents.proposal.decide` |
| Gravar dossiê | `agents.dossier.write` (somente na rota do formulário) |

### Erros de borda do cliente HTTP

Os mesmos da subfase 2.3: `Agents.InvalidResponse`, `Agents.NetworkError` e `Agents.WorkspaceRequired` quando o workspace é vazio.

## 18. UI — acompanhamento de corrida (Subfase 7.2)

Cada linha da lista de corridas monta `AgentRunStatusPanel`. O painel fala só com `IAgentsClient.GetAgentRunAsync`, que chama `GET /api/v1/agents/runs/{runId}?workspaceId=`. Não há `DbContext`, `ICommandBus` de persistência, SDK de modelo nem storage no frontend. A consulta exige `agents.read`.

O painel consulta na montagem. Enquanto o status for `Queued` ou `Running`, espera 2 segundos no `TimeProvider` do circuito e consulta de novo. `Succeeded` e `Failed` encerram o laço. `Dispose` do painel (saída da página, troca de workspace ou recarga da lista) cancela o token e impede nova consulta.

Quando a corrida sai de `Queued` ou `Running` para um estado terminal, a página recarrega as propostas pendentes e os handoffs. Uma corrida que já chega `Succeeded` ou `Failed` na lista consulta uma vez e não abre o laço. Aprovar continua sem publicar, sem gerar mídia e sem criar campanha.

O JSON acompanhado é o snapshot da 3.3: kind, status, tentativa, falha estável e `proposalId`. Sem prompt, sem `payloadJson` e sem resposta crua do modelo.

### Estados

| Estado | O que a tela faz |
| :--- | :--- |
| Sem corridas | Texto de lista vazia. Nenhum painel e nenhum `GET` por identificador. |
| `Queued` ou `Running` | Mostra kind, status e tentativa. Continua consultando a cada 2 segundos. |
| `Succeeded` | Mostra o status terminal e o `proposalId` quando houver. Para o laço. |
| `Failed` | Mostra `failureCode` e `failureDescription`. Para o laço. |
| `Agents.RunNotFound` | Mostra o código estável e a descrição. Para o laço. |
| `Agents.WorkspaceRequired` | Mostra o código estável. Para o laço. |
| `Auth.Forbidden` | Mostra o código estável. Para o laço. |
| `Agents.NetworkError` ou `Agents.InvalidResponse` | Mostra o código de borda e tenta de novo no próximo intervalo. |

### Permissão

| Ação | Permissão |
| :--- | :--- |
| Acompanhar a corrida | `agents.read` |

## 19. UI — relatórios SEO e GEO (roadmap 01, subfases 3.4 e 4.3)

A tela `/site-reports/seo` gera a corrida `Seo` com `POST /api/v1/agents/runs` (`inputHash` `seo-v{versão}`) e acompanha o `runId` com o mesmo `AgentRunStatusPanel` da subfase 7.2. A tela `/site-reports/geo` gera a corrida `Geo` com `inputHash` `geo-v{versão}` na mesma página `SiteReportPage`. A leitura do relatório, o PDF e o diff de achados ficam em SiteIntelligence (`ISiteReportsClient`). Aprovar ou recusar a proposta `Seo` ou `Geo` permanece neste estúdio: a tela do relatório só aponta para `/agents` quando há pendente. Gerar não altera o site, não publica e não cria campanha.

## 20. Estrategista digital (roadmap 01, fase 5)

A fase 5 entrega a proposta de aquisição de leads (orgânico + pago, 30/60/90). A UI reusa `POST /api/v1/agents/runs`, `GET /api/v1/agents/runs/{runId}`, `GET /api/v1/agents/proposals`, `GET /api/v1/agents/proposals/current?agentKind=Strategist`, `POST /api/v1/agents/proposals/{id}:approve|reject` e `GET /api/v1/agents/dossiers/{workspaceId}`. A fase 6 acrescenta o handoff por papel de canal e `GET /api/v1/agents/strategy/current`. Fora destas fases: calendário de posts, estrutura de campanha e PDF da estratégia.

### Pacote de entrada

`StrategyInputAssembler` (host) copia DTOs e chama `StrategyDossierBuilder` em `Agents.Application`. O builder não referencia repositório de Analytics, Social ou SiteIntelligence. Sem dossiê o host falha com `Agents.DossierNotFound` antes do builder. Oferta ou ICP vazios: `Strategy.MissingOffer`. Brand Voice ausente vira lacuna `brandVoice` e a corrida segue. SEO/GEO: proposta vigente aprovada → `approved: true`; senão o último relatório não `Discarded` → `approved: false` e lacuna `seoUnapproved`/`geoUnapproved`; nenhum relatório → nulo e lacuna `seoReport`/`geoReport`. Sem conta paga: `paidMetrics` nulo e lacuna `paidMetrics`. Conta com lista vazia: `campaigns: []`. Métrica ausente é lacuna, nunca zero. O modelo não inventa número de métrica.

Lacunas estáveis: `brandVoice`, `seoReport`, `geoReport`, `seoUnapproved`, `geoUnapproved`, `paidMetrics`, `socialMetrics`.

Janela: 28 dias UTC. Achados de site entram sem HTML.

### Documento `agents.strategy.v1`

Seções fixas: `positioning`, `offer`, `icp`, `market`, `funnel` (`attract`/`capture`/`convert`), `channelMix` (um item por canal do dossiê, `role`, `connected`, `paidSharePercent` opcional), `paidReserve` opcional, `messages`, `kpis` (`baseline` nulo sem métrica; CPA `< 0` inválido), `plan.d30`/`d60`/`d90` com `owner` `Agency`|`Client`, `hypotheses` com canal e critério de parada, `gaps` copiadas do pacote, `input` com versões e ids sem prompt, `forbiddenTermsSnapshot`.

`DigitalStrategyDocument.Create` devolve `Result`. O executor carimba `gaps`, `input`, conexões e termos proibidos a partir do pacote antes do gate.

Exemplo de JSON aceito pelo gate:

```json
{
  "schema": "agents.strategy.v1",
  "positioning": "Consultoria próxima para agências que precisam de previsibilidade.",
  "offer": "Consultoria de tráfego pago",
  "icp": "Agências de médio porte no Brasil",
  "market": { "country": "Brasil", "city": "São Paulo" },
  "funnel": {
    "attract": { "action": "Publicar prova orgânica semanal" },
    "capture": { "action": "Oferecer diagnóstico na página" },
    "convert": { "action": "Agendar conversa comercial" }
  },
  "channelMix": [
    { "channel": "OrganicInstagram", "role": "Organic", "connected": true, "active": true },
    { "channel": "MetaAds", "role": "Paid", "connected": true, "active": true, "paidSharePercent": 100 }
  ],
  "paidReserve": null,
  "messages": {
    "attract": "Mostre o método com prova e recorte de praça.",
    "capture": "Convide para o diagnóstico.",
    "convert": "Feche a conversa com o próximo passo."
  },
  "kpis": [
    { "name": "Leads", "baseline": null, "target": 40 },
    { "name": "CPA", "baseline": null, "target": 80 }
  ],
  "plan": {
    "d30": [ { "action": "Alinhar oferta e página", "owner": "Agency" } ],
    "d60": [ { "action": "Ligar a conta Meta", "owner": "Client" } ],
    "d90": [ { "action": "Revisar mix e hipóteses", "owner": "Agency" } ]
  },
  "hypotheses": [
    { "statement": "Criativo de prova reduz CPA", "channel": "MetaAds", "stopCriterion": "CPA acima de 120 por 7 dias" }
  ],
  "gaps": [ "brandVoice" ],
  "input": {
    "dossierId": "3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910",
    "dossierVersion": 1,
    "monthlyMediaBudget": 5000,
    "channels": [ "OrganicInstagram", "MetaAds" ],
    "offer": "Consultoria de tráfego pago",
    "icp": "Agências de médio porte no Brasil",
    "market": { "country": "Brasil", "city": "São Paulo" },
    "seoReportId": null,
    "geoReportId": null,
    "paidMetricsPresent": false,
    "socialMetricsPresent": false,
    "connectedChannels": [ "OrganicInstagram" ]
  },
  "forbiddenTermsSnapshot": [ "garantido", "milagre" ]
}
```

### Gate e corrida

`StrategyProposalGate` recusa soma paga fora do combinado (`Strategy.BudgetMismatch`), canal extra (`Strategy.ChannelNotInDossier`), oferta ausente (`Strategy.MissingOffer`), termo proibido (`Strategy.ForbiddenClaim`), canal `connected: false` prometido como ativo, e baseline preenchido sem métrica no pacote. O host registra esse gate no kind `Strategist` no lugar de `NonEmptyJsonProposalGate`.

A correção acontece dentro do executor do host, porque `ExecuteAgentRunCommandHandler` aplica o gate uma vez. Uma correção após a primeira recusa. Segunda falha: `Agents.ProposalInvalid`, sem proposta vigente. Flag `agents.strategist`. Chave vazia: `Strategy.ProviderUnavailable` sem HTTP. 429/5xx/timeout: `Strategy.ProviderTransient`.

Opções: reusa `SiteAi` (`BaseUrl`, `ApiKey`) com `StrategistModel` e `StrategistMaxTokens` (mínimo 4000). A chave fica só no `.env`.

### UI

`DigitalStrategyPage` nas rotas `/agents/strategy` e `/workspaces/{workspaceId}/agents/strategy`. Atalho «Estratégia digital» na barra lateral. Gera com `inputHash` `strategy-v{versão}`. **Atualizar estratégia** dispara `POST` explícito com hash novo `strategy-v{versão}-{yyyyMMddHHmmss}`; sem o carimbo o replay de `Succeeded` devolveria a corrida antiga. A página não agenda o estrategista sozinha. Mostra dossiê, mix, lacunas e plano 30/60/90. Aprovar ou recusar chama os `POST` da 4.2. `IAgentsClient.GetCurrentApprovedProposalAsync` lê a vigente. A tela não chama SDK de modelo e não abre banco.

Flags para experimentar: `agents.studio` e `agents.strategist`.

## 21. Estratégia vigente e handoff (roadmap 01, fase 6)

Aprovar `Strategist` grava a vigência, aposenta a estratégia anterior e abre os handoffs da plataforma no mesmo `CommitAsync` de `DecideAgentProposalCommand`. Recusar não cria handoff. Substituir a vigente marca a proposta anterior como `Superseded` e os handoffs `Current` como `Stale`. Kind pago só entra com canal Ads no dossiê e papel `Paid` ou `Both` no mix. A decisão é síncrona: o caller precisa do `Result` na hora. Sem outbox e sem RabbitMQ neste comando.

`GetCurrentStrategyQuery` lê a vigente e devolve `CurrentStrategyDto`. Sem vigente: `Agents.ProposalNotFound`. Detalhe HTTP na seção 13.1. Aprovar libera o planejamento dos roadmaps 02 e 03. Não gera post nem campanha.

## 22. Agenda mensal SEO e GEO (roadmap 01, subfase 7.2)

Frequência: mês civil UTC. No máximo uma corrida `Succeeded` de `Seo` e uma de `Geo` por workspace nesse mês. Hash `seo-m{yyyyMM}` e `geo-m{yyyyMM}`, sem `:`. Replay de `Succeeded` da mesma chave impede segunda corrida. `Failed` pode nascer tentativa nova no tick seguinte. Geração manual (`seo-v{versão}` / `geo-v{versão}`) permanece independente.

O worker `SiteAuditScheduleWorker` (host) percorre tenants `Active` e `Trial`, restaura o tenant e envia `ScheduleMonthlySiteAuditsCommand` sem permissão de usuário. O comando lista dossiês `Current` e reusa `IAgentRunEnqueueService` (flags, cota e outbox `agents.run.requested.v1`). Sem dossiê, flag desligada ou cota estourada: pula o kind e o ciclo segue. O tick não crawleia e não chama `BuildSeoReportCommand` nem `BuildGeoReportCommand`.

O que **não** é automático: estrategista, publicação, campanha e escrita no site. A tela **Atualizar estratégia** exige `POST` explícito. Kill switch `killswitch.agents.dispatch` continua no dispatcher/execute; a agenda pode gravar outbox. `AddAgentsModule` continua sem hosted service. Decisão: [ADR 0064](../adr/0064-monthly-site-audit-schedule.md).

## 23. Plano pago, verba e política (roadmap 03, fase 1)

Tudo nesta fase é domínio e API. Nenhuma chamada à Meta, ao Google, ao TikTok ou à Microsoft. O plano vive no `PayloadJson` da `AgentProposal`, schema `agents.paid-plan.v1`. Não há tabela de plano. A verba aprovada é a proposta paga `Approved`. `GetCurrentApprovedProposalQuery` com o kind pago continua sendo a leitura. Decisão: [ADR 0067](../adr/0067-paid-media-agent-autonomy.md).

### O plano não está no ar

Aprovar o plano **não** cria campanha, **não** chama a rede e **não** marca item `Live`. Os estados desta fase são `Draft`, `ReadyToLaunch` e `RecommendationOnly`. `Submitted`, `Live` e `Failed` entram na fase 2. Item `RecommendationOnly` permanece no JSON e não entra na verba.

### Aprovar estratégia e aprovar verba

Aprovar `Strategist` valida `agents.strategy.v1`, aposenta a estratégia anterior e abre handoffs. Aprovar `PaidMeta`, `PaidGoogle`, `PaidTikTok` ou `PaidBing` valida `PaidMediaPlan` contra o dossiê vigente, a estratégia vigente (`strategyProposalId` igual ao id da vigente), a moeda injetada (conta conectada; fallback `BRL`), o teto e os criativos. Falha não commita. JSON `agents.fake.v1` não vira verba. No sucesso o handler carimba `approvedBudget` (`amount`, `currency`, `days`, `readyItemIds`) e aposenta a proposta paga anterior do mesmo kind, o que cancela a verba anterior. Recusar não grava verba. Sem estratégia vigente: `Paid.StrategyRequired`.

As rotas continuam `POST /api/v1/agents/proposals/{id}:approve|reject` e `GET /api/v1/agents/proposals/current?agentKind=PaidMeta`. Não há rota nova de verba.

### JSON do plano

```json
{
  "schema": "agents.paid-plan.v1",
  "strategyProposalId": "bbbbbbbb-cccc-dddd-eeee-ffffffffffff",
  "network": "MetaAds",
  "objective": "Leads",
  "currency": "BRL",
  "connected": true,
  "campaigns": [
    {
      "id": "11111111-aaaa-bbbb-cccc-ddddeeee0001",
      "name": "Leads São Paulo",
      "status": "ReadyToLaunch",
      "dailyBudget": 50,
      "adSets": [
        {
          "id": "22222222-aaaa-bbbb-cccc-ddddeeee0001",
          "name": "Conjunto leads",
          "ageMin": 25,
          "ageMax": 54,
          "country": "Brasil",
          "city": "São Paulo",
          "radiusKm": null,
          "interests": ["marketing digital"],
          "ads": [
            {
              "id": "33333333-aaaa-bbbb-cccc-ddddeeee0001",
              "name": "Anúncio leads",
              "destinationUrl": "https://cliente.example/oferta",
              "creative": { "kind": "OrganicPost", "id": "44444444-aaaa-bbbb-cccc-ddddeeee0001" }
            }
          ]
        }
      ]
    }
  ],
  "approvedBudget": {
    "amount": 1550,
    "currency": "BRL",
    "days": 31,
    "readyItemIds": ["11111111-aaaa-bbbb-cccc-ddddeeee0001"]
  }
}
```

`approvedBudget` só existe depois da aprovação. O bloco é carimbado pelo servidor.

### Política de autonomia

`PaidAutonomyPolicy` é por workspace. Sem linha, o padrão é `RecommendOnly` e piso 50% do orçamento diário aprovado. O piso é configurável, nunca zero.

| Ação | `RecommendOnly` | `PauseAndBudgetDown` |
| :--- | :--- | :--- |
| Qualquer escrita | `Paid.ActionNotAllowed` | — |
| Pausar | recusa | passa |
| Reduzir orçamento até o piso | recusa | passa |
| Reduzir abaixo do piso | recusa | `Paid.PolicyDenied` |
| Aumentar orçamento | recusa | `Paid.PolicyDenied` |
| Aumentar lance | recusa | `Paid.PolicyDenied` |
| Ampliar idade, praça ou interesse | recusa | `Paid.PolicyDenied` |
| Criar campanha | recusa | `Paid.PolicyDenied` |

### `PUT /api/v1/agents/paid-policy/{workspaceId}`

- **Autorização:** `TenantPermission.AgentsPaidPolicyWrite` (`agents.paid.policy.write`). Owner, Admin e SquadLeader escrevem. MediaManager, que tem `agents.proposal.decide`, **não** altera a política.
- **Corpo:** `{ "mode": "PauseAndBudgetDown", "budgetFloorPercent": 40 }`. `budgetFloorPercent` nulo usa 50.

### `GET /api/v1/agents/paid-policy/{workspaceId}`

- **Autorização:** `agents.read`. Sem linha, devolve o padrão.

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | PUT sem `AgentsPaidPolicyWrite`, GET sem `AgentsRead`, ou fora da carteira |
| `Agents.WorkspaceRequired` | 400 | `workspaceId` vazio |
| `Paid.PolicyInvalid` | 400 | modo ou piso fora do contrato |
