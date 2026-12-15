# Roadmap 00 — Plataforma dos agentes

Ordem de construção dos sete agentes de aquisição. Este arquivo é o pré-requisito. Os outros três só começam quando a fase indicada em cada um estiver verde.

| Documento | Agentes | Começa depois de |
| :--- | :--- | :--- |
| [00 — Plataforma](agentes-00-plataforma-roadmap.md) | Dossiê, execução, aprovação, handoff, cota | — |
| [01 — Estratégia, SEO e GEO](agentes-01-estrategia-seo-geo-roadmap.md) | Analista de SEO, analista de GEO, estrategista digital | Fases 1 a 4 desta plataforma |
| [02 — Conteúdo](agentes-02-conteudo-social-roadmap.md) | Social media, gerador de imagens, gerador de vídeos | Fase 5 desta plataforma e estratégia aprovada (ou dossiê manual, ver 02) |
| [03 — Tráfego pago](agentes-03-trafego-pago-roadmap.md) | Especialista Meta, Google, TikTok e Microsoft Advertising | Fases 4 e 5 desta plataforma. A escrita na rede espera o adaptador da própria rede |

**GEO**, neste conjunto, é Generative Engine Optimization: o que o site precisa para ser citado por respostas de IA. Se a intenção for praça geográfica, a coleta da Fase 4 do roadmap 01 troca de objeto; o contrato de relatório e de aprovação permanece.

Nenhuma linha de produção de uma subfase começa antes do teste vermelho. Ciclo do `AGENTS.md`: teste que falha, implementação mínima, refatoração, XML docs e atualização de `/docs`.

## O que já existe e não será refeito

| Peça | Onde | Uso pelos agentes |
| :--- | :--- | :--- |
| Brand Voice, planner determinístico, cópia por slot, calendário, portal de aprovação, publicação com outbox | `SocialPublishing`, ADR 0043–0047 | O social media materializa posts neste fluxo. A publicação não muda de dono. |
| `IEditorialPlanningAgent` com fallback determinístico | ADR 0054, flag `social.planning.agent` | Continua como fallback quando não há estratégia aprovada ou a flag nova está desligada. |
| Imagem de feed após aprovação (`FeedImage`, Gemini Nano Banana) | ADR 0051 | O gerador de imagens estende formato. Não troca o provedor nesta plataforma. |
| Mídia em `IObjectStore`, chave validada por `ObjectKey` | ADR 0053 | Imagem, vídeo e PDF de relatório. Sem `varbinary` novo. |
| Copiloto de anomalias, pacing, regras, fadiga de criativo, operações em lote | Analytics, Automations, Integrations | O monitoramento de mídia paga reusa esses comandos. O modelo de linguagem não chama a API da rede. |
| `UserInitiatedJob` + outbox RabbitMQ | ADR 0052 | Crawl, LLM, imagem, vídeo e mutação de campanha. O HTTP devolve `Accepted` e o status sai por `GET`. |
| Feature flags e kill switches | ADR 0015 | Uma flag por agente, desligada por padrão. |

## Premissas

1. **Dois bounded contexts novos, donos do que já existe permanecem.** `Agents` guarda dossiê, execução, proposta, aprovação, handoff e cota. `SiteIntelligence` guarda relatórios de SEO e GEO. Estratégia é agregado de `Agents` porque é o artefato que os outros agentes citam. Ideias, posts, imagens e vídeos continuam em `SocialPublishing`. Campanhas e métricas continuam em `Integrations` e `Analytics`.
2. **Banco do tenant, schema próprio.** `Agents` usa `agents.__EFMigrationsHistory`. `SiteIntelligence` usa `siteintel.__EFMigrationsHistory`. Nenhum dos dois lê `SocialPublishingDbContext`, `TenantOperationalDbContext` nem o cofre OAuth por LINQ. Workspace, Brand Voice e métricas entram por consulta MediatR disparada na raiz `WebApi`, e o handler recebe um dossiê já montado.
3. **O modelo não escreve na rede nem no site.** A porta devolve uma proposta. Um gate de domínio aceita ou recusa. Ação externa (publicar, criar campanha, alterar orçamento) só corre no comando MediatR já existente, depois da aprovação humana e do commit. É proibido chamar o broker, MassTransit ou o provedor de IA antes de `CommitAsync`.
4. **Três portões humanos.** Estratégia aprovada libera social e plano de mídia. Pacote de conteúdo aprovado libera geração de imagem e vídeo. Verba aprovada libera criação ou alteração de campanha. Geração de mídia não publica. Publicação orgânica segue a máquina `Draft → PendingApproval → Approved → Scheduled → Publishing → Published`.
5. **Autonomia de mídia paga nasce desligada.** O padrão é recomendar. Pausar ou reduzir orçamento só entra com política explícita e kill switch próprio. Aumentar orçamento, ampliar público ou criar campanha nunca é automático.
6. **Segredos.** Prompt e payload de outbox não carregam token OAuth, connection string, chave de IA nem corpo de e-mail. O consumidor relê o segredo no cofre ou nas opções do host.
7. **Frontend.** Blazor só fala com `/api/v1/...` via `HttpClient` tipado. Sem `DbContext`, sem MediatR de persistência, sem SDK de IA, sem S3, sem URL pré-assinada de upload.

### Catálogo de erros da plataforma

| Código | Quando |
| :--- | :--- |
| `Agents.WorkspaceRequired` | `WorkspaceId` vazio. |
| `Agents.DossierNotFound` | Workspace sem dossiê persistido. |
| `Agents.DossierInvalid` | URL do site, orçamento ou canal fora do contrato. |
| `Agents.RunNotFound` | Execução inexistente no workspace. |
| `Agents.RunInProgress` | Já existe execução ativa da mesma chave idempotente. |
| `Agents.ProposalNotFound` | Proposta inexistente. |
| `Agents.ProposalInvalid` | O gate de domínio recusou o JSON do modelo. |
| `Agents.ApprovalRequired` | Efeito externo pedido sem proposta aprovada vigente. |
| `Agents.ProposalSuperseded` | Aprovação em versão que já tem sucessora. |
| `Agents.HandoffStale` | A estratégia citada deixou de ser a vigente. |
| `Agents.QuotaExceeded` | Cota do plano estourou (tokens, imagens, vídeos ou crawls). |
| `Agents.AgentDisabled` | Flag do agente desligada para o tenant. |
| `Agents.DispatchKilled` | Kill switch de dispatch ligado. |
| `Agents.PaidMutationsKilled` | Kill switch de escrita em mídia paga ligado. |

---

## 1. Fases

| Fase | Objetivo | Entregável |
| :--- | :--- | :--- |
| **1. Fundação** | Abrir `Agents` sem regra de SEO, conteúdo ou campanha. | Projetos, schema `agents`, ADR do bounded context. |
| **2. Dossiê** | Persistir o briefing do cliente que todos os agentes leem. | `ClientDossier` e `PUT/GET` versionados. |
| **3. Execução durável** | Rodar trabalho longo com status consultável. | `AgentRun`, outbox `agents.run.requested.v1`, `GET` de status. |
| **4. Proposta e aprovação** | Versão, gate e decisão humana. | `AgentProposal`, `ApprovalDecision`, rotas de aprovar e recusar. |
| **5. Handoff** | Ligar uma proposta aprovada ao próximo agente sem disparar efeito externo. | Registro de handoff e regra de vigência. |
| **6. Cota e kill switch** | Limitar custo e permitir desligar tudo. | Ledger de uso, flags, dois kill switches. |
| **7. Estúdio** | Operar dossiê, execuções e aprovações no Blazor. | Página do workspace e testes bUnit. |

---

## 2. Fase 1 — Fundação do bounded context

Objetivo: módulo compilável, testado, incapaz de enxergar o `DbContext` alheio. Nenhuma chamada de modelo nesta fase.

### Subfase 1.1 — Projetos e governança

* **1.1.1 (TDD - Red):** Em `AgentsArchitectureComplianceTests`, casos que falham enquanto os assemblies não existem e, assim que existirem, exigem:
  * `Agents.Domain` sem `EntityFrameworkCore`, `AspNetCore`, `MassTransit`, `RabbitMQ.Client`, `AWSSDK` ou qualquer `*.Infrastructure`.
  * `Agents.Application` sem `Agents.Infrastructure`, `WebApi`, `Integrations.*`, `Analytics.*`, `SocialPublishing.Infrastructure`, `Tenants.Infrastructure`.
  * `WebApp` e `BackofficeApp` sem referência a `Agents.Infrastructure`.
  * Handlers novos dentro de `AllMediatRRequestHandlers_MustReturnResultOrResultOfT`.
  * Repositórios assíncronos com `CancellationToken`.
  * `XmlDocumentationComplianceTests` listando os assemblies novos.
* **1.1.2 (TDD - Green):** Projetos `net10.0` `Agents.Domain`, `Agents.Contracts`, `Agents.Application`, `Agents.Infrastructure`. Domain referencia só `BuildingBlocks.Domain`. Application referencia Domain, Contracts e `BuildingBlocks.Application`. Infrastructure referencia Application e `BuildingBlocks.Infrastructure`. Registrar na solution e nos projetos de teste. `WebApi` referencia Application e Infrastructure.
* **1.1.3 (TDD - Green):** `AddAgentsModule` registra o MediatR do assembly de Application. Chamada única em `Program.cs`.
* **1.1.4 (Docs):** Abrir `docs/modules/agents.md` com visão, catálogo de erros e a seção “fora de escopo desta fase”. ADR `docs/adr/0055-agents-studio-bounded-context.md` (confirmar que 0055 ainda está livre no catálogo no dia da implementação). Linha em `docs/adr/README.md`. XML `<summary>` em todo tipo público.

### Subfase 1.2 — Modelo de execução e proposta, sem efeito externo

* **1.2.1 (TDD - Red):** `AgentRunTests` cobre `AgentRun.Queue`:
  * sucesso com workspace, `AgentKind`, chave idempotente e correlação;
  * `Agents.WorkspaceRequired` com workspace vazio;
  * `MarkRunning` só a partir de `Queued`;
  * `Complete` e `Fail` só a partir de `Running`;
  * segunda conclusão é idempotente e não troca o erro já gravado.
* **1.2.2 (TDD - Red):** `AgentProposalTests` cobre versão 1, `Supersede` incrementa versão e marca a anterior `Superseded`, e `Approve` / `Reject` recusam proposta que não está `PendingApproval` com `Agents.ProposalSuperseded` ou `Agents.ApprovalRequired`.
* **1.2.3 (TDD - Green):** Tipos `AgentKind` (`Seo`, `Geo`, `Strategist`, `SocialIdeation`, `ImageGeneration`, `VideoGeneration`, `PaidMeta`, `PaidGoogle`, `PaidTikTok`, `PaidBing`), `AgentRunStatus`, `ProposalStatus`, `AgentRun`, `AgentProposal`, `ApprovalDecision`. Fábricas retornam `Result<T>`. Payload da proposta é JSON opaco nesta fase; o gate específico de cada agente entra no roadmap dele. Nenhum `throw` de regra de negócio.
* **1.2.4 (Docs):** Seção “Modelo” em `docs/modules/agents.md` com a máquina de estados da execução e da proposta.

### Subfase 1.3 — Persistência

* **1.3.1 (TDD - Red):** `AgentsDbContextTests` em SQL Server efêmero afirma schema `agents`, histórico `agents.__EFMigrationsHistory`, isolamento entre dois tenants e round-trip de `AgentRun` sem colunas de segredo.
* **1.3.2 (TDD - Red):** `IAgentRunRepository` e `IAgentProposalRepository` com `GetByIdAsync`, `AddAsync`, `Update` e `CancellationToken` já cancelado.
* **1.3.3 (TDD - Green):** `AgentsDbContext`, configurações EF, `AgentsUnitOfWork.CommitAsync`. Migração aplicada no provisionamento e no hosted service de tenants já existentes, no mesmo desenho do SocialPublishing: a extensão é chamada pelo host, sem o Master referenciar repositório de Agents.
* **1.3.4 (Docs):** Tabelas `agents.AgentRuns`, `agents.AgentProposals`, `agents.ApprovalDecisions` na spec. ADR 0055 registra a história de migração separada.

### Subfase 1.4 — Status HTTP mínimo

* **1.4.1 (TDD - Red):** Aceitação de `GET /api/v1/agents/status?workspaceId=` com tenant ausente (autorização já padronizada), workspace vazio (`Agents.WorkspaceRequired`) e workspace válido (`runs: 0`, `pendingApprovals: 0`). O teste exige `[EndpointSummary]` e `[ProducesResponseType]` 200 e 400.
* **1.4.2 (TDD - Green):** `GetAgentsModuleStatusQuery`. Controller só traduz `Result`. Permissão nova `agents.read` no catálogo RBAC do módulo Tenants (teste do catálogo primeiro). Agents não grava a tabela de permissões.
* **1.4.3 (Docs):** Rota na spec com JSON de retorno.

---

## 3. Fase 2 — Dossiê do cliente

Objetivo: um briefing versionado por workspace. Os agentes não inventam oferta, praça ou orçamento que não estejam aqui ou no Brand Voice.

### Subfase 2.1 — Agregado

* **2.1.1 (TDD - Red):** `ClientDossierTests` exige URL absoluta `https`, oferta e ICP não vazios, orçamento mensal de mídia `>= 0`, lista de canais só com valores do enum (`OrganicInstagram`, `OrganicFacebook`, `OrganicTikTok`, `MetaAds`, `GoogleAds`, `TikTokAds`, `MicrosoftAds`), praça com país e, se houver cidade, país preenchido. URL `http`, orçamento negativo ou canal desconhecido devolvem `Agents.DossierInvalid`.
* **2.1.2 (TDD - Red):** `Replace` gera nova versão, guarda `Superseded` na anterior e não apaga o histórico. Restrições (termos proibidos extras, concorrentes, promessa que não pode ser feita) são lista limitada, cada item com teto de caracteres.
* **2.1.3 (TDD - Green):** `ClientDossier.Create` / `Replace`. A versão vigente é a de maior número não superseded.
* **2.1.4 (Docs):** JSON de exemplo do dossiê na spec.

### Subfase 2.2 — Comando e leitura

* **2.2.1 (TDD - Red):** `UpsertClientDossierCommandTests` persiste a primeira versão e, na segunda chamada, só a nova fica vigente. `GetClientDossierQueryTests` devolve `Agents.DossierNotFound` sem linha.
* **2.2.2 (TDD - Green):** Handler, repositório `IClientDossierRepository`, `CommitAsync`.
* **2.2.3 (TDD - Red / Green):** `PUT /api/v1/agents/dossiers/{workspaceId}` e `GET` correspondente. Permissão `agents.dossier.write` e `agents.read`. 200, 400, 404 no OpenAPI.
* **2.2.4 (Docs):** Payload, retorno `Result<ClientDossierDto>` e erros na spec.

### Subfase 2.3 — Tela do dossiê

* **2.3.1 (TDD - Red):** bUnit de `ClientDossierForm` cobre carga vazia, gravação com sucesso e exibição do código `Agents.DossierInvalid` vindo do envelope. O teste do cliente HTTP não instancia `DbContext`.
* **2.3.2 (TDD - Green):** `IAgentsClient` e formulário na rota `/workspaces/{workspaceId}/agents/dossier`.
* **2.3.3 (Docs):** Seção de UI em `docs/modules/agents.md`.

---

## 4. Fase 3 — Execução durável

Objetivo: qualquer agente enfileira uma corrida e o cliente acompanha por `GET`. Esta fase usa um agente falso (`AgentKind` de teste) para provar o cano. Nenhum SEO ou LLM real.

### Subfase 3.1 — Ciclo de vida

* **3.1.1 (TDD - Red):** `EnqueueAgentRunCommandTests`:
  * dossiê ausente → `Agents.DossierNotFound` (agentes que não precisam de dossiê entram como exceção explícita no roadmap deles; o padrão exige dossiê);
  * chave idempotente igual a uma corrida `Queued` ou `Running` → `Agents.RunInProgress` com o mesmo `runId`;
  * corrida `Succeeded` com a mesma chave devolve o snapshot, sem segunda linha;
  * corrida `Failed` com a mesma chave abre outra tentativa e incrementa `attempt`.
* **3.1.2 (TDD - Green):** Handler grava `AgentRun` e, na mesma transação, a linha de outbox. Não chama HTTP de modelo.
* **3.1.3 (Docs):** Chave idempotente documentada: `workspaceId + agentKind + inputHash`.

### Subfase 3.2 — Transporte

* **3.2.1 (TDD - Red):** Teste do writer de outbox: envelope `agents.run.requested.v1` com `eventId`, `correlationId`, `occurredOnUtc`, `tenantId`, `runId`. O payload não tem campos de segredo. Sem `tenantId` o teste de consumidor manda para dead-letter e não abre `DbContext`.
* **3.2.2 (TDD - Green):** Consumidor em `WebApi/Messaging` restaura o tenant e traduz para `ExecuteAgentRunCommand`. O comando desta fase só marca sucesso do agente falso. Ack conforme `IntegrationResultDisposition` já existente. `ITransientIntegrationFailure` reagenda a mesma linha.
* **3.2.3 (TDD - Red / Green):** Com `Messaging:Enabled=false`, o handler executa o comando no processo, no mesmo desenho dos jobs que já têm esse ramo. O contrato HTTP não muda: `Result` com `runId` e status `Accepted` quando o trabalho não terminou na requisição.
* **3.2.4 (Docs):** Linha nova em `docs/modules/messaging.md` para `agents.run.requested.v1`. Routing key `agents.run-requested.v1`.

### Subfase 3.3 — Consulta

* **3.3.1 (TDD - Red / Green):** `GET /api/v1/agents/runs/{runId}` devolve status, tentativa, código de erro estável e referências de entrada e saída. Não devolve prompt nem resposta crua do modelo.
* **3.3.2 (Docs):** JSON de `Queued`, `Succeeded` e `Failed` na spec.

---

## 5. Fase 4 — Proposta, gate e aprovação

Objetivo: a corrida bem-sucedida deixa uma proposta pendente. Um humano aprova ou recusa. O gate genérico recusa payload vazio; o gate de cada agente entra no roadmap dele.

### Subfase 4.1 — Materializar proposta

* **4.1.1 (TDD - Red):** `ExecuteAgentRun` do agente falso, com payload vazio, completa a corrida como `Failed` com `Agents.ProposalInvalid` e não grava proposta. Payload mínimo aceito grava proposta `PendingApproval` versão 1 ligada ao `runId`.
* **4.1.2 (TDD - Green):** `IProposalGate` na Application. Registro por `AgentKind`. Kind sem gate devolve `Agents.ProposalInvalid`.
* **4.1.3 (Docs):** Contrato do gate na spec: entra JSON, sai `Result<ProposalDocument>`.

### Subfase 4.2 — Decisão humana

* **4.2.1 (TDD - Red):** `DecideAgentProposalCommandTests`:
  * aprovar `PendingApproval` grava `ApprovalDecision` com usuário, instante UTC e comentário opcional;
  * recusar exige comentário não vazio;
  * decidir proposta `Approved`, `Rejected` ou `Superseded` falha com `Agents.ProposalSuperseded`;
  * a decisão ocorre na mesma transação do status da proposta.
* **4.2.2 (TDD - Green):** `POST /api/v1/agents/proposals/{id}:approve` e `:reject`. Permissão `agents.proposal.decide`. 200, 404, 409.
* **4.2.3 (TDD - Red / Green):** Auditoria no `TenantAuditLog` via contrato já existente, disparado pelo host. Agents não referencia o repositório de auditoria de Tenants.
* **4.2.4 (Docs):** Exemplos de approve e reject. Deixar explícito que aprovar aqui não publica, não gera mídia e não cria campanha.

### Subfase 4.3 — Vigência

* **4.3.1 (TDD - Red):** Para o mesmo workspace e `AgentKind`, no máximo uma proposta `Approved` vigente. Aprovar uma nova supersede a anterior. Ler “vigente” devolve a aprovada de maior versão.
* **4.3.2 (TDD - Green):** `GetCurrentApprovedProposalQuery`.
* **4.3.3 (Docs):** Regra de vigência na spec.

---

## 6. Fase 5 — Handoff

Objetivo: registrar que uma proposta aprovada autoriza o próximo agente. O handoff não enfileira o próximo sozinho. Quem enfileira é o comando do agente destino, e ele recusa se o handoff não estiver vigente.

### Subfase 5.1 — Registro

* **5.1.1 (TDD - Red):** `AgentHandoffTests`. Estratégia `Approved` cria elegibilidade `SocialIdeation` e `PaidMeta` / `PaidGoogle` / `PaidTikTok` / `PaidBing` para os canais que o dossiê listou. Canal fora do dossiê não gera elegibilidade. Proposta ainda `PendingApproval` não gera handoff.
* **5.1.2 (TDD - Red):** Superseder a estratégia marca handoffs antigos como `Stale`. `EnqueueAgentRun` do social ou do pago, apontando handoff `Stale`, devolve `Agents.HandoffStale`.
* **5.1.3 (TDD - Green):** `AgentHandoff` persistido em `agents.AgentHandoffs`. Criação na mesma transação de `DecideAgentProposal` quando o kind é `Strategist`. Os kinds de conteúdo e de mídia entram nos roadmaps 02 e 03 e reutilizam este agregado.
* **5.1.4 (Docs):** Tabela de elegibilidade (origem → destinos) na spec. Nesta fase só a linha da estratégia. As linhas de conteúdo e de verba são acrescentadas quando aqueles gates existirem.

### Subfase 5.2 — Consulta para a UI

* **5.2.1 (TDD - Red / Green):** `GET /api/v1/agents/handoffs?workspaceId=` lista destinos elegíveis, bloqueados e stale.
* **5.2.2 (Docs):** JSON na spec.

---

## 7. Fase 6 — Cota, custo e kill switch

Objetivo: um tenant não dispara crawl, LLM, imagem ou vídeo sem teto. Operação consegue desligar o dispatch sem deploy.

### Subfase 6.1 — Ledger

* **6.1.1 (TDD - Red):** `AgentUsageLedgerTests` soma unidades por mês civil UTC e por classe (`LanguageTokens`, `Image`, `VideoSeconds`, `SiteCrawl`). Estourar o teto do plano devolve `Agents.QuotaExceeded` antes de gravar outbox. Corrida idempotente já sucedida não consome de novo.
* **6.1.2 (TDD - Green):** Tetos lidos da feature de plano no Master via consulta no host, injetados no comando. Agents não abre `MasterDbContext`. Consumo efetivo é gravado quando a corrida completa, com o uso reportado pelo adaptador. Reserva pessimista na entrada, liberada se a corrida falha antes de chamar o provedor.
* **6.1.3 (Docs):** Unidades e o que cada classe conta. O ledger não guarda prompt.

### Subfase 6.2 — Flags

* **6.2.1 (TDD - Red):** Com a flag `agents.studio` desligada, `EnqueueAgentRun` devolve `Agents.AgentDisabled`. Flags por kind (`agents.seo`, `agents.geo`, `agents.strategist`, `agents.social.ideation`, `agents.social.image`, `agents.social.video`, `agents.paid.meta`, `agents.paid.google`, `agents.paid.tiktok`, `agents.paid.bing`, `agents.paid.auto-apply`) desligam só aquele kind. Todas nascem desligadas.
* **6.2.2 (TDD - Red):** `killswitch.agents.dispatch` avaliado no dispatcher antes de publicar, no mesmo mecanismo do ADR 0015. `killswitch.agents.paid-mutations` avaliado no consumidor, antes de qualquer comando de escrita em Integrations. Ligado, a corrida falha com `Agents.DispatchKilled` ou `Agents.PaidMutationsKilled` e não chama a rede.
* **6.2.3 (TDD - Green):** Chaves no catálogo de flags do Master, com teste de catálogo no módulo que já é dono das flags. Resolução da flag no host, como em `social.planning.agent`.
* **6.2.4 (Docs):** Tabela de flags em `docs/modules/agents.md` e menção no módulo de feature flags.

---

## 8. Fase 7 — Estúdio no Blazor

Objetivo: a agência vê dossiê, corridas, propostas pendentes e handoffs. Aprovar e recusar passam pela API da Fase 4.

### Subfase 7.1 — Página

* **7.1.1 (TDD - Red):** bUnit de `AgentStudioPage` cobre dossiê ausente, lista de corridas, proposta pendente com botões aprovar e recusar, erro `Agents.QuotaExceeded` e handoff stale. Cliente HTTP tipado mockado.
* **7.1.2 (TDD - Green):** Rota `/workspaces/{workspaceId}/agents`. Componentes em `Shared/Components` só se forem reutilizados; a página do estúdio pode compor componentes locais do módulo de UI de agentes.
* **7.1.3 (Docs):** Fluxo da tela na spec. Permissões exigidas em cada botão.

### Subfase 7.2 — Acompanhamento de corrida

* **7.2.1 (TDD - Red):** O componente de status consulta `GET` da corrida de novo enquanto `Queued` ou `Running`, e para em `Succeeded` ou `Failed`. O teste bUnit dispara o relógio falso e afirma que não há laço depois do estado terminal.
* **7.2.2 (TDD - Green):** Intervalo e cancelamento no `Dispose` do componente.
* **7.2.3 (Docs):** Estados vazios e de falha na spec da UI.

---

## 9. Fora de escopo desta plataforma

* Crawl de site, relatório de SEO, relatório de GEO e texto de estratégia: roadmap 01.
* Ideias de post, carrossel, stories, imagem além de `FeedImage` e vídeo: roadmap 02.
* Criar, editar ou pausar campanha: roadmap 03.
* Publicar no site do cliente, responder comentário, enviar e-mail de aprovação novo (o portal orgânico existente é reutilizado no roadmap 02).
* Escolher fornecedor de modelo. Cada roadmap de agente abre o ADR do adaptador. A plataforma só exige a porta e o `Result`.

## 10. Critério de aceite da plataforma

* [ ] Os quatro projetos de `Agents` passam na suíte de conformidade arquitetural.
* [ ] Dossiê versionado, corrida idempotente, proposta com uma vigente por kind e handoff que fica `Stale` quando a estratégia é substituída.
* [ ] Outbox na mesma transação; consumidor só com `tenantId` e `runId`.
* [ ] Flags desligadas por padrão e os dois kill switches cobertos por teste.
* [ ] Blazor sem referência de Infrastructure, coberto por bUnit.
* [ ] `docs/modules/agents.md` e ADR 0055 publicados.
