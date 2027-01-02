# Roadmap 02 — Social media, imagens e vídeos

Três agentes em cima do `SocialPublishing` que já existe. A estratégia vigente diz o que comunicar. O social media transforma isso em ideias. A agência e o cliente aprovam. Só então imagem e vídeo geram arquivo. A publicação continua no worker e na máquina de estados atuais.

Pré-requisito: [plataforma](agentes-00-plataforma-roadmap.md) fase 5 (handoff) e, para o caminho principal, [estratégia vigente](agentes-01-estrategia-seo-geo-roadmap.md) fase 6. Sem estratégia vigente, a flag `agents.social.ideation` fica sem efeito e o calendário segue o planner determinístico e o `IEditorialPlanningAgent` do ADR 0054.

| Agente | Entrada | Saída | Quando gera arquivo |
| :--- | :--- | :--- | :--- |
| Social media | Estratégia vigente, Brand Voice, intervalo de datas | Pacote de ideias: feed, carrossel, Reel, Story e TikTok | Não gera arquivo |
| Gerador de imagens | Ideia aprovada de imagem ou carrossel | JPEG/PNG no bucket orgânico | Depois da aprovação do pacote |
| Gerador de vídeos | Ideia aprovada de Reel, Story em vídeo ou TikTok | MP4 9:16 no bucket orgânico | Depois da aprovação do pacote |

## O que este roadmap estende

| Já existe | Limite atual | Extensão |
| :--- | :--- | :--- |
| `EditorialCalendarPlanner` e `IEditorialPlanningAgent` | Grade por pesos de pilar, sem estratégia | Vira fallback |
| `GenerateSlotCopyCommand` | Legenda por slot | A ideia aprovada vira o brief da legenda |
| Portal de aprovação white-label (ADR 0047) | Um post por vez | Também aprova o pacote de ideias |
| `GeneratePostImageCommand` (ADR 0051) | Só `FeedImage` em post `Approved` | Carrossel e Story estático, ainda só após aprovação |
| Formatos `FeedImage`, `FeedCarousel`, `Reel`, `TikTokVideo` | Sem Story | Novos valores `StoryImage` e `StoryVideo` |
| Publicação orgânica | Feed, carrossel, Reel e TikTok conforme o adaptador já suportar | Story entra no calendário e na mídia. A publicação automática de Story só é ligada quando o adaptador da rede existir; até lá o código é `Social.PublishFormatUnsupported` |

## Premissas

1. Ideia não é post. O pacote aprovado é que materializa `OrganicPost` em `Draft`, pelo comando que já existe. Reprovar o pacote não deixa rascunho órfão.
2. Imagem e vídeo não aceitam prompt livre digitado na UI. O brief sai da ideia aprovada, do Brand Voice e da legenda, no servidor, como no ADR 0051.
3. Uma ideia de vídeo não passa pelo gerador de imagens. Uma ideia de carrossel não passa pelo gerador de vídeos. Story estático e Story em vídeo são formatos distintos.
4. Bytes só em `IObjectStore`. Metadado e `ObjectKey` no SQL. Put de mídia com falha devolve `Storage.WriteFailed` e não troca a coleção de mídia do post.
5. Geração é corrida da plataforma (`ImageGeneration`, `VideoGeneration`), com cota. O comando de domínio do SocialPublishing continua sendo quem altera o agregado `OrganicPost`.
6. Custo: imagem e vídeo só sob demanda, depois da aprovação. Não há geração em massa no momento em que o plano editorial nasce.

### Erros novos

| Código | Quando |
| :--- | :--- |
| `Social.StrategyRequired` | Ideação com flag ligada e sem estratégia vigente. |
| `Social.IdeaPackInvalid` | Gate recusou o pacote (pilar, formato, rede, termo proibido, roteiro vazio). |
| `Social.IdeaNotApproved` | Geração de mídia apontando para ideia que não está aprovada. |
| `Social.PublishFormatUnsupported` | Formato ainda sem adaptador de publicação, hoje Story. |
| `Social.VideoGenerationFailed` | Provedor de vídeo falhou depois da retentativa transitória. |
| `Social.VideoAiConfigurationMissing` | Opções do provedor de vídeo ausentes. |
| `Social.VideoDurationInvalid` | Arquivo fora da duração aceita pelo formato. |
| `Social.CarouselSlideCountInvalid` | Menos de 2 ou mais de 10 slides. |

Os códigos já existentes (`Social.ImageGenerationFormatUnsupported`, `Social.ImageGenerationFailed`, `Social.CopyContainsForbiddenTerm`, `Social.InvalidTransition`) continuam valendo.

---

## 1. Fases

| Fase | Objetivo | Entregável |
| :--- | :--- | :--- |
| **1. Formato Story** | Abrir Story no domínio sem publicar. | Enum, limites e testes de transição. |
| **2. Ideias alinhadas à estratégia** | O social media propõe o pacote. | `ContentIdeaPack` e gate. |
| **3. Aprovação do pacote** | Cliente ou agência decide antes de existir arquivo. | Portal estendido e materialização em `Draft`. |
| **4. Imagens além do feed** | Carrossel e Story estático. | Geração por slide, mesma porta de imagem. |
| **5. Vídeo** | Reel, TikTok e Story em vídeo. | Porta de vídeo, MP4, duração e proporção. |
| **6. Calendário** | Operar ideias, aprovação e geração na UI. | Grade e estados vazios. |

---

## 2. Fase 1 — Story no domínio

Objetivo: o enum e as regras existem. Nenhum worker chama a rede para Story.

### Subfase 1.1 — Formatos

* **1.1.1 (TDD - Red):** `OrganicPostTests` ganha `StoryImage` e `StoryVideo`. Proporção aceita 9:16 com a mesma tolerância de 1% já usada em Reel. Outra proporção em Story devolve `Social.MediaAspectInvalid`. Legenda de Story tem teto próprio (constante nomeada, menor que o feed). Story sem mídia pode nascer como rascunho editorial, no mesmo precedente de Reel.
* **1.1.2 (TDD - Red):** Pedido de publicação de `StoryImage` ou `StoryVideo` devolve `Social.PublishFormatUnsupported` e não cria `PublicationJob`. Os formatos já publicados continuam criando job.
* **1.1.3 (TDD - Green):** Valores novos no enum. Gate de publicação consulta suporte do adaptador. Persistência EF dos valores novos, com teste de round-trip.
* **1.1.4 (Docs):** Atualizar a máquina de formatos em `docs/modules/social-publishing.md`.

### Subfase 1.2 — Pillar e rede

* **1.2.1 (TDD - Red):** Story só em `Instagram` e `FacebookPage`. TikTok com formato Story falha no gate da ideia. Reel continua exclusivo de Instagram. `TikTokVideo` exclusivo de TikTok. `FeedCarousel` em TikTok falha.
* **1.2.2 (Docs):** Matriz rede × formato na spec.

---

## 3. Fase 2 — Agente de social media

**Status:** implementada em 2026-12-29. Spec em [social-publishing.md](../modules/social-publishing.md) seção 7.5. Decisão em [ADR 0059](../adr/0059-content-ideation-from-strategy.md).

Objetivo: dado um intervalo e a estratégia vigente, devolver ideias. Não criar `OrganicPost` ainda.

### Subfase 2.1 — Ideia

* **2.1.1 (TDD - Red):** `ContentIdeaTests` exige rede, formato, pilar, gancho, ângulo, CTA, e o `strategyProposalId` da vigente. Reel, TikTok e `StoryVideo` exigem roteiro com falas ou cenas (lista não vazia, teto de cenas). Carrossel exige de 2 a 10 slides com título e direção visual de cada um. `FeedImage` e `StoryImage` exigem uma direção visual. Termo proibido do Brand Voice ou do dossiê devolve `Social.IdeaPackInvalid`.
* **2.1.2 (TDD - Red):** O pacote cobre o intervalo pedido. Cada ideia tem data local do workspace. Duas ideias de pilar `Sale` não ficam em dias adjacentes, reusando a regra já testada do planner. A soma dos pilares respeita os pesos do Brand Voice com a mesma tolerância do `EditorialPlanProposalGate`.
* **2.1.3 (TDD - Red):** Cada ideia cita qual item do plano 30/60/90 ou qual mensagem de funil da estratégia ela executa. Citação para id que não está na estratégia falha o gate.
* **2.1.4 (TDD - Green):** Agregado `ContentIdeaPack` e entidade `ContentIdea` no domínio de SocialPublishing. Status do pacote: `Proposed`, `PendingApproval`, `Approved`, `Rejected`. A ideia não tem status próprio: o pacote é a unidade de decisão. Uma ideia pode ser marcada `Dropped` na revisão da agência antes de enviar ao cliente, e aí não entra na materialização.
* **2.1.5 (Docs):** JSON de um pacote com os cinco formatos. ADR `0059-content-ideation-from-strategy.md`.

### Subfase 2.2 — Agente e fallback

* **2.2.1 (TDD - Red):** `ISocialIdeationAgent` recebe estratégia (DTO de Contracts), Brand Voice, intervalo e ideias já aprovadas no intervalo para não repetir gancho. JSON inválido ou recusado pelo gate: uma correção. Segunda falha devolve `Social.IdeaPackInvalid` e a corrida `SocialIdeation` termina `Failed`. Flag `agents.social.ideation` desligada: o comando não chama o modelo e o caller do calendário segue o caminho do ADR 0054.
* **2.2.2 (TDD - Red):** Sem estratégia vigente e flag ligada: `Social.StrategyRequired`. O planner determinístico não é substituído por um pacote vazio.
* **2.2.3 (TDD - Green):** Adaptador HTTP na Infrastructure de SocialPublishing, mesma família de opções de cópia, modelo configurável à parte. Prompt sem token e sem HTML do site. A corrida da plataforma guarda `packId` como saída.
* **2.2.4 (Docs):** Diferença entre este agente e o `IEditorialPlanningAgent` na spec.

### Subfase 2.3 — Persistência e API

* **2.3.1 (TDD - Red / Green):** Tabelas no schema `social`. Repositório com `CancellationToken`. `POST /api/v1/social/idea-packs:generate` enfileira a corrida e devolve `runId`. `GET /api/v1/social/idea-packs/{id}`.
* **2.3.2 (Docs):** Rotas, permissão `social.copilot.generate` para gerar e `social.read` para ler.

---

## 4. Fase 3 — Aprovação e materialização

**Status:** implementada em 2026-12-30. Spec em [social-publishing.md](../modules/social-publishing.md) seção 7.6. Decisão em [ADR 0065](../adr/0065-idea-pack-approval-and-materialization.md). A UI Blazor foi entregue na Fase 6.

Objetivo: o cliente aprova o pacote. Os posts nascem em `Draft` com legenda. Mídia continua vazia.

### Subfase 3.1 — Revisão da agência

* **3.1.1 (TDD - Red):** A agência pode editar gancho, roteiro e direção visual enquanto o pacote está `Proposed`. Editar pacote `Approved` falha com `Social.InvalidTransition`. Dropar uma ideia no meio do pacote revalida quotas; se o pacote ficar ilegal, a edição é recusada e o estado anterior permanece.
* **3.1.2 (TDD - Green):** `ReviseContentIdeaCommand`.
* **3.1.3 (Docs):** O que é editável antes do envio.

### Subfase 3.2 — Envio ao cliente

* **3.2.1 (TDD - Red):** `SubmitIdeaPackCommand` leva `Proposed` → `PendingApproval`, emite token opaco no mesmo desenho do ADR 0047 (persistido só como hash, escopo do workspace, expiração). Pacote vazio não envia.
* **3.2.2 (TDD - Green):** Rota autenticada `:submit`. Rota anônima do portal, tenant resolvido pelo host antes de abrir o banco.
* **3.2.3 (Docs):** Payload do portal: ideias sem custo interno, sem nome de modelo, sem margem.

### Subfase 3.3 — Decisão do cliente

* **3.3.1 (TDD - Red):** Aprovar no portal leva o pacote a `Approved` e grava handoff da plataforma para `ImageGeneration` e `VideoGeneration` só para as ideias daquele tipo que não foram dropadas. Recusar exige comentário e volta para `Rejected`. Pedido de ajuste (`ChangesRequested` no pacote) devolve à agência sem materializar post.
* **3.3.2 (TDD - Green):** Reusar o padrão de token do portal. A decisão do cliente também pode ser feita pela agência com permissão `social.approval.decide` quando o contrato do workspace dispensar o portal. As duas rotas chamam o mesmo comando.
* **3.3.3 (Docs):** Estados do pacote na spec.

### Subfase 3.4 — Materializar rascunhos e legendas

* **3.4.1 (TDD - Red):** `MaterializeIdeaPackCommand` só aceita pacote `Approved`. Para cada ideia não dropada cria um `OrganicPost` editorial em `Draft`, idempotente por `ideaId`. Segunda chamada não duplica post. Legenda sai de `GenerateSlotCopyCommand` com brief enriquecido pela ideia (gancho, CTA, roteiro). Falha de cópia em um slot entra em `failedSlots` no mesmo padrão do plano editorial, e os slots já criados permanecem.
* **3.4.2 (TDD - Green):** Handler via `ISender`. `CommitAsync` por post, como na geração de plano atual. O post guarda `ideaId`.
* **3.4.3 (Docs):** Ligação ideia → post. Deixar escrito que mídia ainda está vazia e a publicação segue bloqueada sem mídia válida.

---

## 5. Fase 4 — Gerador de imagens

**Status:** implementada em 2026-12-31. Spec em [social-publishing.md](../modules/social-publishing.md) (POST `:generate-image`) e [agents.md](../modules/agents.md). Decisão em [ADR 0066](../adr/0066-organic-carousel-and-story-image-generation.md). A UI Blazor foi entregue na Fase 6. Vídeo permanece na Fase 5.

Objetivo: estender o ADR 0051 para carrossel e Story estático. `FeedImage` permanece como está.

### Subfase 4.1 — Brief

* **4.1.1 (TDD - Red):** `ImageBriefBuilder` passa a aceitar `FeedCarousel` (um brief por slide, com a direção daquele slide e um estilo compartilhado do pacote) e `StoryImage` (9:16). `Reel`, `TikTokVideo` e `StoryVideo` devolvem `Social.ImageGenerationFormatUnsupported`. A aprovação do cliente é a do pacote, não um segundo portal. Materializar deixa o post em `Draft` até a legenda existir. Com legenda aceita e pacote `Approved`, `AcceptMaterializedIdeaCommand` leva o post a `Approved` sem novo token de cliente. Geração em `Draft`, ou com pacote que não está `Approved`, devolve `Social.IdeaNotApproved`. Agendar e publicar continuam exigindo mídia válida e a transição já existente para `Scheduled`.
* **4.1.2 (TDD - Green):** Proporções: feed Instagram 4:5, feed Facebook 1:1, carrossel na mesma proporção do feed da rede, Story 9:16. Hashtags fora do prompt, como hoje.
* **4.1.3 (Docs):** Atualizar a seção de imagem em `social-publishing.md`. A regra “só depois de aprovado” cobre post e pacote.

### Subfase 4.2 — Carrossel

* **4.2.1 (TDD - Red):** Gerar o carrossel produz N arquivos, N entre 2 e 10. Falha no slide k não apaga os slides já gravados no storage; o comando devolve falha e o post não substitui a coleção até o conjunto completo existir. Sucesso chama `ReplaceGeneratedCarousel` com a coleção inteira.
* **4.2.2 (TDD - Green):** Uma corrida `ImageGeneration` por post de carrossel, cota debitada por slide. Jobs filhos ou laço interno do consumidor, com idempotência por `postId + slideIndex`. Flag `agents.social.image`. A flag não desliga o `FeedImage` já entregue se `SocialImageAi` estiver configurado; documentar as duas chaves para não haver surpresa: a geração nova de carrossel e Story obedece `agents.social.image`; o endpoint atual de feed obedece à configuração já existente.
* **4.2.3 (Docs):** Contagem de cota e comportamento de falha parcial.

### Subfase 4.3 — Story estático

* **4.3.1 (TDD - Red / Green):** `StoryImage` gera um arquivo 9:16. `ReplaceGeneratedImage` generalizado por formato, recusando misturar vídeo. Provedor continua o adaptador do ADR 0051 enquanto o contrato de porta atender proporção e tamanho. Se o provedor não suportar 9:16, o adaptador falha com `Social.ImageGenerationFailed` e o ADR do provedor registra o limite.
* **4.3.2 (Docs):** Limites do provedor atual na spec.

### Subfase 4.4 — API

* **4.4.1 (TDD - Red / Green):** `POST /api/v1/social/posts/{id}:generate-image` aceita carrossel e Story quando as regras passam. `FeedImage` legado mantém `OrganicPostDto` síncrono ou `UserInitiatedJobDto`. Carrossel e Story devolvem aceite com `runId`; o `GET` da corrida vai até estado terminal.
* **4.4.2 (Docs):** Exemplos por formato.

---

## 6. Fase 5 — Gerador de vídeos

**Status:** implementada em 2027-01-01. Spec em [social-publishing.md](../modules/social-publishing.md) (POST `:generate-video`) e [agents.md](../modules/agents.md). Decisão em [ADR 0060](../adr/0060-organic-video-generation.md). Fornecedor: Gemini Omni Flash. Duração gerada: teto de 15 s. Legenda queimada: não suportada pelo adaptador. A UI Blazor foi entregue na Fase 6.

Objetivo: a partir do roteiro aprovado, gravar um MP4 válido. O fornecedor é decisão de ADR na abertura da fase, não um nome fixo neste roadmap. Critério do adaptador: gera 9:16, duração configurável dentro do teto, devolve bytes, não exige prompt livre do browser, segredo em `.env`.

### Subfase 5.1 — Porta e validação de arquivo

* **5.1.1 (TDD - Red):** `VideoBriefBuilderTests` monta o brief com cenas do roteiro, duração alvo (Reel e TikTok padrão 15 segundos, teto 60; Story vídeo teto 15) e CTA. Formato de imagem devolve `Social.ImageGenerationFormatUnsupported` no comando de vídeo, com código próprio `Social.VideoGenerationFormatUnsupported` se ficar mais claro no teste — escolher um código e usar só ele. Ideia não aprovada → `Social.IdeaNotApproved`.
* **5.1.2 (TDD - Red):** `OrganicPost.ReplaceGeneratedVideo` só em `Approved` + formato de vídeo. Proporção diferente de 9:16 ou duração fora do teto → `Social.MediaAspectInvalid` ou `Social.VideoDurationInvalid`. A validação lê metadado do arquivo por uma porta `IMediaProbe`. O teste usa um probe falso. Sem biblioteca de vídeo no Domain.
* **5.1.3 (TDD - Green):** `ISocialVideoGenerator` na Application. Implementação HTTP na Infrastructure, opções `SocialVideoAi` separadas da imagem. Flag `agents.social.video`. Erros `Social.VideoGenerationFailed` e `Social.VideoAiConfigurationMissing`.
* **5.1.4 (Docs):** ADR `0060-organic-video-generation.md` com o fornecedor escolhido na implementação, limites e o que não entra (áudio de marca licenciada, rosto de pessoa real sem autorização registrada no dossiê).

### Subfase 5.2 — Corrida e storage

* **5.2.1 (TDD - Red):** O consumidor gera, faz put no bucket orgânico com chave `organic-media/durable/{tenant}/{workspace}/{asset}`, sonda o arquivo e só então substitui a mídia do post. Falha de put não altera o post. Falha de sonda apaga o objeto (`DeleteAsync`) e devolve erro estável, sem deixar órfão silencioso. Se o delete também falhar, o erro exposto ao cliente continua `Storage.WriteFailed` ou `Social.VideoGenerationFailed`, sem nome de bucket.
* **5.2.2 (TDD - Green):** Cota em `VideoSeconds` com a duração alvo reservada na entrada e ajustada à duração real no sucesso. Corrida idempotente por `postId`.
* **5.2.3 (TDD - Red / Green):** `POST /api/v1/social/posts/{id}:generate-video` devolve job. Permissão `social.copilot.generate`.
* **5.2.4 (Docs):** Chave, duração e erros na spec de social e na de object storage.

### Subfase 5.3 — Legenda queimada

Fica por último porque o vídeo já é útil sem ela.

* **5.3.1 (TDD - Red):** Um passo opcional, flag `agents.social.video.captions`, queima o texto das cenas. Desligada, o MP4 sai sem texto queimado e a legenda do post continua no campo de caption da rede.
* **5.3.2 (TDD - Green):** Implementação só se o fornecedor escolhido no ADR 0060 oferecer o recurso sem segundo binário no SQL. Caso não ofereça, a subfase fecha como “não suportada pelo adaptador” na spec, sem código morto.
* **5.3.3 (Docs):** Comportamento da flag.

### Subfase 5.4 — Publicação

* **5.4.1 (TDD - Red):** Reel e TikTok com MP4 válido seguem o `PublicationJob` já existente. Story com MP4 válido continua `Social.PublishFormatUnsupported` até um adaptador de Story existir.
* **5.4.2 (TDD - Green):** Nenhuma mudança no worker além do gate de formato da Fase 1, se o teste mostrar que Reel/TikTok já publicam com a mídia nova.
* **5.4.3 (Docs):** Matriz “gera arquivo” versus “publica sozinho”.

---

## 7. Fase 6 — Calendário

Objetivo: a agência acompanha pacote, aprovação e geração sem sair do calendário.

### Subfase 6.1 — Pacote

* **6.1.1 (TDD - Red):** bUnit de `IdeaPackPanel` cobre geração em andamento, erro `Social.StrategyRequired`, lista por formato, edição de gancho, drop de ideia e envio ao cliente.
* **6.1.2 (TDD - Green):** Painel no calendário já existente. Cliente HTTP tipado.
* **6.1.3 (Docs):** Fluxo na spec.

### Subfase 6.2 — Portal

* **6.2.1 (TDD - Red):** bUnit ou teste do cliente do portal cobre aprovar, recusar com comentário obrigatório e token inválido (`Social.ApprovalTokenInvalid`). A página não mostra custo nem prompt.
* **6.2.2 (TDD - Green):** Estender o portal do ADR 0047. Rota pública no domínio da agência.
* **6.2.3 (Docs):** O que o cliente vê.

### Subfase 6.3 — Geração a partir do post

* **6.3.1 (TDD - Red):** No card do post `Approved`, o botão de imagem aparece para `FeedImage`, `FeedCarousel` e `StoryImage`. O botão de vídeo aparece para `Reel`, `TikTokVideo` e `StoryVideo`. Post em `Draft` não mostra geração. Clique dispara o job e a UI acompanha até o status terminal.
* **6.3.2 (TDD - Green):** Reusar o acompanhamento de job que a imagem de feed já tiver. Se ainda for só recarregar a página, o teste exige o estado `Running` visível e o estado `Failed` com o código estável.
* **6.3.3 (Docs):** Estados do card.

**Status:** implementada em 2027-01-01. Spec em [social-publishing.md](../modules/social-publishing.md) seções 11.1, 11.3 e 11.5 e em [frontend-blazor.md](../modules/frontend-blazor.md).

---

## 8. Fora de escopo

* Publicar Story na API da Meta ou do TikTok neste roadmap. O formato existe, a mídia existe, a publicação espera adaptador próprio.
* Gerar imagem ou vídeo antes da aprovação do pacote.
* Avatares com voz de pessoa real, biblioteca musical comercial e variação ilimitada de takes.
* O agente de social media criar campanha paga. Impulsionamento continua no fluxo de tração orgânica já existente (ADR 0048), e a criação de campanha é o roadmap 03.

## 9. Critério de aceite

* [ ] Pacote recusado pelo gate não vira post.
* [ ] Aprovação materializa rascunhos idempotentes e não anexa mídia.
* [ ] Carrossel só substitui a coleção quando todos os slides existem.
* [x] Vídeo passa por object storage e por sonda de proporção e duração.
* [x] Story não dispara `PublicationJob`.
* [x] Sem estratégia vigente, o calendário atual continua funcionando.
* [x] Spec de social atualizada e ADRs 0059 e 0060 publicados.
