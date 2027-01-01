# 0066 — Geração de imagem de carrossel e Story estático

## Status

Aceito em 2026-12-31.

## Contexto

O ADR 0051 gera só `FeedImage` em post `Approved`, com `SocialImageAi` e, se a mensageria estiver ligada, `UserInitiatedJob`. A fase 3 do roadmap 02 materializa rascunhos com `IdeaId` e deixa `AcceptMaterializedIdea` para esta fase ([ADR 0065](0065-idea-pack-approval-and-materialization.md)). A plataforma já reserva cota e flag para `ImageGeneration`, mas o executor do host ainda caía no agente falso. O ADR 0060 fica reservado ao vídeo da fase 5.

`SocialPublishing` não lê repositório de Agents. O host orquestra via `ICommandBus` e `IAgentRunEnqueueService`. Bytes continuam em `IOrganicMediaStore`.

## Decisão

1. **Aceite sem segundo portal.** `OrganicPost.AcceptMaterializedIdea` leva `Draft` → `Approved` só com `IdeaId`, legenda preenchida e pacote `Approved`. O host chama isso depois da materialização e no retry `:materialize`. Posts do planner sem `IdeaId` seguem o portal atual.

2. **Geração só em `Approved`.** `Draft` ou pacote que não está `Approved` devolve `Social.IdeaNotApproved`. Agendar e publicar continuam exigindo mídia válida. Story estático não dispara `PublicationJob`.

3. **Brief no servidor.** Post com `IdeaId` usa direção visual e slides da ideia. `direction` HTTP livre permanece só no `FeedImage` legado sem ideia. Hashtags fora do prompt. Proporções: Instagram feed/carrossel `4:5`, Facebook feed/carrossel `1:1`, Story `9:16` (1080×1920). Se o provedor recusar `9:16`, a falha é `Social.ImageGenerationFailed`.

4. **Duas chaves de liga.** `FeedImage` legado continua em `SocialImageAi`. Carrossel e Story obedecem `agents.studio` + `agents.social.image`. Flag desligada não desliga o feed já entregue.

5. **Uma corrida por post.** Carrossel e Story nascem só de `POST /api/v1/social/posts/{id}:generate-image`. `POST /api/v1/agents/runs` recusa `ImageGeneration` solto (`Agents.KindRequiresSocialTrigger`). O consumidor gera slide a slide, idempotente por `postId + slideIndex`, com checkpoint em `social.GeneratedCarouselSlideCheckpoints`. A coleção do post só troca em `ReplaceGeneratedCarousel` com o conjunto completo. Cota reservada e liquidada por slide. Falha parcial preserva objetos já gravados.

6. **HTTP.** `FeedImage` legado mantém `OrganicPostDto` síncrono ou `UserInitiatedJobDto`. Carrossel e Story devolvem aceite com `runId`; o `GET` da corrida vai até estado terminal. Payload da proposta: `social.post-image.v1` com `postId`.

## Consequências

### Positivas

- O cliente aprova o pacote uma vez; a geração não abre segundo portal.
- Falha no meio do carrossel não troca a mídia publicada no calendário.
- O feed legado continua operando com a chave já entregue.

### Negativas / mitigações

- Duas chaves de liga exigem documentação explícita. Mitigação: spec do módulo e este ADR.
- Checkpoint e replace não compartilham transação com o object storage. Mitigação: put durable antes do checkpoint; replace só com o conjunto completo; retry reusa o checkpoint.
- `GET` da corrida exige `agents.read`. Mitigação: o mesmo acompanhamento já usado pelas outras corridas do estúdio.
