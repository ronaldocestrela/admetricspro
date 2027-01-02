# 0060 — Geração de vídeo orgânico com Gemini Omni Flash

## Status

Aceito em 2027-01-01.

## Contexto

O roadmap 02 reserva a fase 5 ao gerador de vídeos. A fase 4 ([ADR 0066](0066-organic-carousel-and-story-image-generation.md)) gera imagem de carrossel e Story estático numa corrida `ImageGeneration`. Reel, TikTok e Story em vídeo continuavam sem arquivo gerado. O handoff `VideoGeneration` da aprovação do pacote ([ADR 0065](0065-idea-pack-approval-and-materialization.md)) só registrava intenção.

O fornecedor não estava fixo no roadmap. O critério do adaptador: 9:16, duração configurável dentro do teto, devolver bytes, prompt só no servidor, segredo em `.env`. A imagem já usa a Interactions API do Gemini com chave em `SocialImageAi`.

O Gemini Omni Flash (`gemini-omni-1.2-flash`) gera clipes de 3 a 15 segundos, aceita `aspect_ratio` `9:16` e devolve MP4. O teto de 60 segundos do rascunho do roadmap não cabe num único clip deste modelo.

## Decisão

1. **Porta e adaptador.** `ISocialVideoGenerator` na Application de SocialPublishing. `HttpGeminiOmniVideoGenerator` na Infrastructure chama `POST v1beta/interactions`. Opções `SocialVideoAi` (`BaseUrl`, `Model`, `ApiKey`, `Resolution`, `TimeoutSeconds`), separadas de `SocialImageAi`. Overrides `SOCIAL_VIDEO_AI_*`.

2. **Brief no servidor.** `VideoBriefBuilder` monta cenas, CTA, Brand Voice e legenda sem hashtags. Duração alvo e teto: 15 segundos (`VideoDurationLimits`). Proporção `9:16`. Resolução padrão `1080p`. Sem prompt livre na UI.

3. **Corrida `VideoGeneration`.** `POST /api/v1/social/posts/{id}:generate-video` abre a corrida e devolve `runId`. `POST /api/v1/agents/runs` continua recusando o kind (`Agents.KindRequiresSocialTrigger`). Flags `agents.studio` + `agents.social.video`. Cota: reserva 15 `VideoSeconds`; sucesso liquida a duração sondada, arredondada para cima.

4. **Storage e sonda.** Put durable em `organic-media/durable/{tenant:N}/{workspace:N}/{asset:N}` via `IOrganicMediaStore`. `IMediaProbe` lê o cabeçalho (o mesmo inspetor do upload). Só então `OrganicPost.ReplaceGeneratedVideo`. Falha de put não altera o post. Falha de sonda chama `DeleteAsync`. Se o delete também falhar, o cliente vê `Storage.WriteFailed` ou `Social.VideoGenerationFailed`, sem nome de bucket.

5. **Aprovação.** Geração só em `Approved`. Post materializado em `Draft` ou pacote que não está `Approved` devolve `Social.IdeaNotApproved`. Formato de imagem devolve `Social.VideoGenerationFormatUnsupported`.

6. **Fora deste adaptador.** Sem concatenar clipes para passar de 15 s. Sem pessoa real identificável. Sem trilha de marca licenciada. Áudio nativo do modelo entra no MP4. Legenda queimada não é suportada: o Omni não oferece faixa de legendas sem segundo binário; o caption da rede permanece no campo do post. Upload manual de MP4 continua exigindo só duração positiva.

7. **Publicação.** Reel e TikTok com MP4 válido seguem o `PublicationJob` atual. Story em vídeo continua `Social.PublishFormatUnsupported`.

## Consequências

### Positivas

- O mesmo desenho da imagem (corrida, flag, object storage, brief no servidor) cobre vídeo.
- A sonda impede anexar arquivo fora de 9:16 ou acima de 15 s.
- Story gera arquivo sem publicar.

### Negativas / mitigações

- Teto de 15 s, abaixo dos 60 s originais do roadmap. Mitigação: documentado neste ADR; concatenação fica para fase futura.
- Geração longa (timeout padrão 240 s). Mitigação: a HTTP devolve aceite; o cliente acompanha `GET /api/v1/agents/runs/{runId}`.
- Entrega por URI exige poll no Files API. Mitigação: testes com `TestHttpMessageHandler`; 429/5xx são transitórios.
