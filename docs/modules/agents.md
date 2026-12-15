# Especificação Funcional & Técnica: Agents (plataforma dos agentes)

## 1. Visão geral

O bounded context **Agents** é a plataforma compartilhada dos agentes de aquisição. Ele guarda dossiê, execução, proposta, aprovação, handoff e cota. Os donos atuais permanecem nos seus módulos: ideias, posts, imagens e vídeos em **SocialPublishing**; campanhas em **Integrations**; métricas em **Analytics**. Estratégia é agregado de Agents porque é o artefato que os outros agentes citam.

Nesta subfase (1.1) o módulo só existe como quatro assemblies `net10.0`, com MediatR registrado na `WebApi` e sem regra de negócio, persistência ou rota HTTP.

Stack e limites (detalhados no ADR 0055):

- `Agents.Domain` referencia somente `BuildingBlocks.Domain`.
- `Agents.Contracts` referencia somente `BuildingBlocks.Domain` e `BuildingBlocks.Application`.
- `Agents.Application` referencia `Agents.Domain`, `Agents.Contracts` e `BuildingBlocks.Application`. Não referencia `Tenants.Application`: workspace, Brand Voice e métricas entram depois, por consulta MediatR disparada na raiz `WebApi`.
- `Agents.Infrastructure` referencia `Agents.Application` e `BuildingBlocks.Infrastructure`.
- `WebApi` referencia Application e Infrastructure e chama `AddAgentsModule` uma vez. `WebApp` e `BackofficeApp` não referenciam `Agents.Infrastructure`.

`AddAgentsModule` registra o pipeline MediatR (`AddMessaging`) do assembly `Agents.Application`. Não registra `DbContext`, repositório, hosted service nem cliente de modelo.

## 2. Catálogo de erros de negócio

Códigos estáveis da plataforma. As fábricas que os devolvem entram nas subfases seguintes; nenhum handler desta subfase os emite.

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

## 3. Fora de escopo desta fase

- Modelo de execução e proposta (`AgentRun`, `AgentProposal`, `ApprovalDecision`): subfase 1.2.
- Persistência no schema `agents` e histórico `agents.__EFMigrationsHistory`: subfase 1.3.
- `GET /api/v1/agents/status` e permissão `agents.read`: subfase 1.4.
- Dossiê, execução durável, aprovação, handoff, cota, kill switch e estúdio Blazor: fases 2 a 7 do roadmap 00.
- Crawl, relatório de SEO, relatório de GEO e texto de estratégia: roadmap 01.
- Ideias de post, imagem além de `FeedImage` e vídeo: roadmap 02.
- Criar, editar ou pausar campanha: roadmap 03.
