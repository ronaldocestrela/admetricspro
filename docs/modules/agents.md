# Especificação Funcional & Técnica: Agents (plataforma dos agentes)

## 1. Visão geral

O bounded context **Agents** é a plataforma compartilhada dos agentes de aquisição. Ele guarda dossiê, execução, proposta, aprovação, handoff e cota. Os donos atuais permanecem nos seus módulos: ideias, posts, imagens e vídeos em **SocialPublishing**; campanhas em **Integrations**; métricas em **Analytics**. Estratégia é agregado de Agents porque é o artefato que os outros agentes citam.

Nesta subfase (1.2) o módulo tem o modelo de execução e proposta em `Agents.Domain`. Ainda não há persistência, rota HTTP, outbox nem efeito externo. Aprovar ou recusar uma proposta aqui não publica, não gera mídia e não cria campanha.

Stack e limites (detalhados no ADR 0055):

- `Agents.Domain` referencia somente `BuildingBlocks.Domain`.
- `Agents.Contracts` referencia somente `BuildingBlocks.Domain` e `BuildingBlocks.Application`.
- `Agents.Application` referencia `Agents.Domain`, `Agents.Contracts` e `BuildingBlocks.Application`. Não referencia `Tenants.Application`: workspace, Brand Voice e métricas entram depois, por consulta MediatR disparada na raiz `WebApi`.
- `Agents.Infrastructure` referencia `Agents.Application` e `BuildingBlocks.Infrastructure`.
- `WebApi` referencia Application e Infrastructure e chama `AddAgentsModule` uma vez. `WebApp` e `BackofficeApp` não referenciam `Agents.Infrastructure`.

`AddAgentsModule` registra o pipeline MediatR (`AddMessaging`) do assembly `Agents.Application`. Não registra `DbContext`, repositório, hosted service nem cliente de modelo.

## 2. Catálogo de erros de negócio

Códigos estáveis da plataforma. O modelo desta subfase emite `Agents.WorkspaceRequired`, `Agents.ProposalSuperseded` e `Agents.InvalidTransition`. Os demais entram nas subfases seguintes. Nenhum handler desta subfase os emite.

| Código | Quando |
| :--- | :--- |
| `Agents.WorkspaceRequired` | `WorkspaceId` vazio. |
| `Agents.DossierNotFound` | Workspace sem dossiê persistido. |
| `Agents.DossierInvalid` | URL do site, orçamento ou canal fora do contrato. |
| `Agents.RunNotFound` | Execução inexistente no workspace. |
| `Agents.RunInProgress` | Já existe execução ativa da mesma chave idempotente. |
| `Agents.InvalidTransition` | Transição de status da execução não permitida pela máquina de estados. |
| `Agents.ProposalNotFound` | Proposta inexistente. |
| `Agents.ProposalInvalid` | O gate de domínio recusou o JSON do modelo. |
| `Agents.ApprovalRequired` | Efeito externo pedido sem proposta aprovada vigente. Não é emitido por `Approve`, `Reject` nem `Supersede`. |
| `Agents.ProposalSuperseded` | Decisão ou substituição em proposta que não está `PendingApproval` (ou, na substituição, que não está `PendingApproval` nem `Approved`). |
| `Agents.HandoffStale` | A estratégia citada deixou de ser a vigente. |
| `Agents.QuotaExceeded` | Cota do plano estourou (tokens, imagens, vídeos ou crawls). |
| `Agents.AgentDisabled` | Flag do agente desligada para o tenant. |
| `Agents.DispatchKilled` | Kill switch de dispatch ligado. |
| `Agents.PaidMutationsKilled` | Kill switch de escrita em mídia paga ligado. |

## 3. Fora de escopo desta subfase

- Persistência no schema `agents` e histórico `agents.__EFMigrationsHistory`: subfase 1.3.
- `GET /api/v1/agents/status` e permissão `agents.read`: subfase 1.4.
- Comando de enfileirar execução, outbox, gate de proposta, rotas de aprovar e recusar, handoff, cota, kill switch e estúdio Blazor: fases 2 a 7 do roadmap 00.
- Crawl, relatório de SEO, relatório de GEO e texto de estratégia: roadmap 01.
- Ideias de post, imagem além de `FeedImage` e vídeo: roadmap 02.
- Criar, editar ou pausar campanha: roadmap 03.

## 4. Modelo

Implementação em `Agents.Domain`, sem Entity Framework. Fábricas estáticas devolvem `Result` / `Result<T>`. Regras de negócio não lançam exceção. O payload da proposta é uma string opaca: esta subfase não interpreta JSON e aceita string vazia. O gate que aplica `Agents.ProposalInvalid` entra na fase 4.

### Tipos

| Tipo | Responsabilidade |
| :--- | :--- |
| `AgentKind` | `Seo`, `Geo`, `Strategist`, `SocialIdeation`, `ImageGeneration`, `VideoGeneration`, `PaidMeta`, `PaidGoogle`, `PaidTikTok`, `PaidBing`. |
| `AgentRun` | Execução por workspace, kind, chave idempotente opaca e `correlationId`. A fila grava tentativa `1`. |
| `AgentProposal` | Proposta versionada. A versão 1 nasce em `PendingApproval`. `Supersede` copia workspace, kind e `runId`. |
| `ApprovalDecision` | Entidade da decisão (usuário, instante UTC, comentário opcional). Não é agregado. A recusa ainda não exige comentário; essa regra entra na subfase 4.2, na mesma assinatura de `Reject`. |

`Queue` e `Create` com `workspaceId` vazio devolvem `Agents.WorkspaceRequired`.

### Transições de `AgentRun`

| De | Para | Método |
| :--- | :--- | :--- |
| — | `Queued` | `Queue` |
| `Queued` | `Running` | `MarkRunning` |
| `Running` | `Succeeded` | `Complete` |
| `Running` | `Failed` | `Fail` |
| `Succeeded` | `Succeeded` | `Complete` de novo (idempotente; não grava erro) |
| `Failed` | `Failed` | `Fail` de novo (idempotente; conserva `FailureCode` e `FailureDescription`) |

`MarkRunning` fora de `Queued`, `Complete` e `Fail` fora de `Running`, `Complete` em `Failed` e `Fail` em `Succeeded` devolvem `Agents.InvalidTransition` e não alteram status nem erro já gravado.

### Transições de `AgentProposal`

| De | Para | Método |
| :--- | :--- | :--- |
| — | `PendingApproval` versão 1 | `Create` |
| `PendingApproval` | `Approved` | `Approve` |
| `PendingApproval` | `Rejected` | `Reject` |
| `PendingApproval` | `Superseded`, e nasce versão + 1 em `PendingApproval` | `Supersede` |
| `Approved` | `Superseded`, e nasce versão + 1 em `PendingApproval` | `Supersede` |

`Supersede` a partir de `Rejected` ou `Superseded` devolve `Agents.ProposalSuperseded` e não cria sucessora. `Approve` e `Reject` em `Approved`, `Rejected` ou `Superseded` devolvem o mesmo código e não trocam status nem a decisão já gravada. `Agents.ApprovalRequired` não sai destes métodos.
