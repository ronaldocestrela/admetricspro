# 0065 — Aprovação e materialização do pacote de ideias

## Status

Aceito em 2026-12-30.

## Contexto

A fase 2 do roadmap 02 grava um `ContentIdeaPack` em `Proposed` e não cria `OrganicPost` ([ADR 0059](0059-content-ideation-from-strategy.md)). O portal white-label já decide posts um a um com token opaco persistido só como hash ([ADR 0047](0047-white-label-organic-approval-portal.md)). A fase 3 precisa da revisão da agência, da decisão do cliente sobre o pacote inteiro e da materialização idempotente de rascunhos, sem gerar imagem ou vídeo e sem a UI Blazor (fase 6).

`SocialPublishing` não lê `Agents` nem `Tenants.Infrastructure`. O host orquestra via `ICommandBus`. Os schemas `social` e `agents` são `DbContext` distintos.

## Decisão

1. **Unidade de decisão.** O pacote inteiro é aprovado, recusado ou devolvido. Ideia dropada some do payload público e da materialização. Status: `Proposed`, `PendingApproval`, `Approved`, `Rejected`, `ChangesRequested`. Revisão e drop valem em `Proposed` e `ChangesRequested`. Reenvio: `ChangesRequested` → `PendingApproval`.

2. **Token reusado.** O submit reusa `ApprovalLink` ativo do workspace e não rotaciona o token, para não invalidar o portal de posts. Sem link ativo, cria um e devolve o token em claro uma única vez. Hash SHA-256, expiração obrigatória.

3. **Portal ou agência.** `Workspace.ClientOrganicApprovalRequired` nasce `true`. Com portal obrigatório, só a rota anônima decide. Com portal dispensado, a agência decide com `social.approval.decide`. As duas rotas chamam o mesmo `DecideIdeaPackCommand`.

4. **Handoff sem arquivo.** Depois de `Approved`, o host abre handoff `ImageGeneration` e/ou `VideoGeneration` só se houver ideia não dropada daquele tipo. O handoff não enfileira corrida, não chama provedor e não marca `Stale` os handoffs da estratégia. Falha de handoff depois do `Approved` não desfaz a aprovação; o retry é idempotente pelo índice do vigente por destino.

5. **Materialização.** O host dispara `MaterializeIdeaPackCommand` após a aprovação. Cada ideia não dropada vira `OrganicPost` em `Draft` com `IdeaId`. Índice único filtrado impede duplicata. Falha de cópia entra em `failedSlots`; `CommitAsync` por ideia. `POST ...:materialize` retenta só slots falhos. Mídia continua vazia. Publicação segue bloqueada sem mídia válida. Story continua `Social.PublishFormatUnsupported`.

6. **UI e geração.** Painel do calendário e página `/approve/{token}` ficam na fase 6. Geração de imagem e vídeo fica nas fases 4 e 5. `AcceptMaterializedIdeaCommand` fica na fase 4.

## Consequências

### Positivas

- O cliente aprova o plano de conteúdo antes de qualquer arquivo de mídia.
- O portal de posts e o de pacotes compartilham o mesmo link ativo.
- Rascunhos nascem idempotentes e o retry não duplica post.

### Negativas / mitigações

- Aprovação e handoff não compartilham transação entre schemas. Mitigação: aprovação permanece e o handoff retenta.
- Sem UI nesta fase, a operação usa as rotas HTTP. Mitigação: contratos OpenAPI e spec 7.6.
- Pacote recusado pelo gate na revisão não vai ao cliente. Mitigação: drop e revisão revalidam o gate e restauram o estado anterior.
