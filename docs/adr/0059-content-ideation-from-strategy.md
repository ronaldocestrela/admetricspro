# 0059 — Ideação de conteúdo a partir da estratégia vigente

## Status

Aceito em 2026-12-29.

## Contexto

O roadmap 02 pede um agente de social media que, dado um intervalo e a estratégia vigente, devolva ideias. A ideia ainda não é post. Aprovação do pacote, materialização, imagem, vídeo e calendário ficam nas fases seguintes.

A plataforma Agents já enfileira `AgentKind.SocialIdeation`, exige handoff vigente e reserva 8_000 `LanguageTokens`. A estratégia aprovada é lida em `GET /api/v1/agents/strategy/current` ([ADR 0063](0063-current-strategy-and-channel-role-handoff.md)). O planner editorial e o `IEditorialPlanningAgent` ([ADR 0054](0054-editorial-planning-agent.md)) continuam sendo o caminho do calendário quando a ideação não roda.

`SocialPublishing.Application` não referencia `Agents.*`. O host é quem copia a estratégia, o Brand Voice, os termos do dossiê e as redes conectadas. `AgentRun` só guarda `InputHash`. Os itens do plano 30/60/90 e as mensagens de funil ainda não têm id no DTO da estratégia vigente.

## Decisão

1. **Dono do pacote.** `ContentIdeaPack` e `ContentIdea` vivem em `SocialPublishing`. A corrida, a cota, a flag `agents.social.ideation` e o handoff continuam em Agents. O pacote nasce `Proposed`. A ideia não tem status próprio. `Dropped` nasce `false` e só muda na Fase 3.

2. **Pedido antes da corrida.** `POST /api/v1/social/idea-packs:generate` grava `ContentIdeaPackGeneration` no schema `social` com intervalo, fuso, `postsPerWeek` (1–7) e `strategyProposalId`. O `InputHash` é o id desse pedido em formato `N`. O executor relê o pedido. O payload da outbox continua só `{ tenantId, runId }`.

3. **Montagem no host.** `SocialIdeationInputAssembler` copia a estratégia vigente, o Brand Voice, os termos proibidos e as redes ativas para `SocialIdeationDossier`. Citações aceitas: `plan.d30.{i}`, `plan.d60.{i}`, `plan.d90.{i}`, `message.attract`, `message.capture`, `message.convert`. Sem estratégia: `Social.StrategyRequired` antes de enfileirar. Sem handoff vigente: `Agents.HandoffStale`. Flag desligada: `Agents.AgentDisabled`. O POST exige `social.copilot.generate` e chama `IAgentRunEnqueueService`, sem exigir `agents.runs.write`.

4. **Agente e gate.** `ISocialIdeationAgent` propõe JSON. O `ContentIdeaPackGate` valida formato, rede, pilares, `Sale` adjacente, intervalo, teto semanal, termos proibidos e citação. JSON inválido ou recusado: uma correção. Segunda falha: `Social.IdeaPackInvalid` e corrida `Failed`. `HttpSocialIdeationAgent` usa a seção `SocialAi` com `IdeationModel`. O prompt não leva token, HTML do site nem termo interno de custo.

5. **Proposta fina.** Sucesso persiste o pacote e devolve `{ "schema": "social.idea-pack.v1", "packId": "..." }`. `SocialIdeationProposalGate` confere o `packId` persistido em `Proposed`. `CompensateAsync` descarta pacote órfão se o gate da plataforma falhar depois do persist. Aprovar a proposta no estúdio não aprova o pacote e não cria `OrganicPost`.

6. **Leitura.** `GET /api/v1/social/idea-packs/{id}` e `GET /api/v1/social/idea-packs?workspaceId&runId=` exigem `social.read` e não devolvem prompt nem nome de modelo. `plans:generate` permanece no ADR 0054.

## Consequências

### Positivas

- `SocialIdeation` deixa o payload fake no host completo.
- O gate impede ideia sem citação da estratégia, formato ilegal, termo proibido e pacote fora da quota de pilares.
- O calendário atual continua funcionando sem estratégia vigente e com a flag desligada.

### Negativas / mitigações

- Sem chave `SocialAi` a corrida falha com `Social.AiConfigurationMissing`. Mitigação: documentar `SocialAi__IdeationModel` no `.env.example`.
- As chaves de citação são derivadas da posição do item, porque o DTO da estratégia ainda não persiste id por linha. Quando o documento ganhar ids estáveis, o gate passa a aceitá-los sem mudar o dono do pacote.
- Circuitos que só sobem Agents continuam no agente falso; o host completo é quem troca o executor e o gate.
