# Especificação Funcional & Técnica: Social Publishing (AI Social Copilot & Scheduling)

## 1. Visão geral

O bounded context **SocialPublishing** cobre gestão e publicação orgânica na plataforma AdMetricsPro: conexão com Meta (Instagram Professional/Business e Facebook Pages) e TikTok Content Posting API, geração de cronograma e criativos com IA, calendário com aprovação white-label e sugestão de impulsionamento quando um post orgânico ganha tração. A fase 5 do roadmap 02 gera MP4 de Reel, TikTok e Story em vídeo após aprovação (`POST :generate-video`, ADR 0060). A fase 6 entrega a UI do calendário: painel de pacote de ideias, portal white-label do pacote e geração de imagem/vídeo no post aprovado.

Até a **Subfase 6.4** o módulo inclui scan de tração, sugestões `PaidBoostSuggestion`, aceite/dispensa, handoff `CreatePaidBoostDraftCommand` para rascunho pausado em Integrations e **superfície Blazor** (`BoostSuggestionBanner` na grade do calendário, métodos de boost em `ISocialPublishingClient`). Até a **Subfase 5.4** já incluía o **modelo de domínio puro**, **persistência EF no schema `social`**, `GET /api/v1/social/status`, permissões RBAC `SocialRead` (`social.read`), **`SocialConnectionsManage`** (`social.connections.manage`), **`SocialMediaManage`** (`social.media.manage`) e **`SocialCopilotGenerate`** (`social.copilot.generate`), **state OAuth HMAC-SHA256**, adaptadores com **`ExchangeCodeAsync`** e **`PublishAsync`**, **`OrganicTokenProtector`**, rotas OAuth **`authorize`** / **`callback`**, porta **`IOrganicMediaStore`** (local ou S3-compatível), **`POST /api/v1/social/media`**, **ingestão de Brand Voice**, **planner editorial** e **geração de cópia** (`GenerateSlotCopyCommand` / `GenerateEditorialPlanCommand`), **aprovação interna e agendamento** (`:submit`, `:approve`, `:schedule`, `:reject`, `:reschedule`), **outbox `PublicationJob`**, **`DispatchDuePublicationsCommand`** (somente worker) e **`SocialPublishingDispatchWorker`** com kill switch `killswitch.social-publishing.dispatch` (desligado por padrão), **listagem/revogação local de conexões** (`GET`/`DELETE /api/v1/social/connections`), **UI Blazor** `/social/connections`, **grade de calendário** `/social/calendar` com drag-and-drop de reagendamento, **portal público de aprovação** (`/approve/{token}`), **formulário de voz de marca** `/social/brand-voice` e **geração de cronograma** no calendário — tudo via **`ISocialPublishingClient`** (sem `DbContext`, repositório ou ICommandBus no frontend). Sinergia orgânica + mídia paga concluída na Fase 6 (ADR 0048).

Stack e limites (detalhados no ADR 0043):

- .NET 10: `SocialPublishing.Domain`, `SocialPublishing.Contracts`, `SocialPublishing.Application`, `SocialPublishing.Infrastructure`, controllers em `WebApi` e consumo via `HttpClient` tipado no `WebApp` (referência apenas a `SocialPublishing.Application`).
- Dados do módulo no SQL Server dedicado do tenant, com `SocialPublishingDbContext` e histórico `social.__EFMigrationsHistory` (implementação na Subfase 1.3).
- Cofre orgânico separado do cofre de mídia paga (ADR 0026); o módulo não referencia `Integrations.*`, `Analytics.*` nem `Tenants.Infrastructure`.
- Comunicação entre módulos via ICommandBus e tipos em `SocialPublishing.Contracts`.

---

## 2. Máquina de estados do post orgânico

Fluxo principal:

`Draft` → `PendingApproval` → `Approved` → `Scheduled` → `Publishing` → `Published`.

Saídas laterais:

- `Rejected` e `ChangesRequested` a partir de `PendingApproval`.
- `Failed` a partir de `Publishing`.
- `Cancelled` a partir de `Draft`, `PendingApproval`, `Approved`, `Scheduled` ou `Failed`.

Reagendamento permitido em `Draft`, `PendingApproval`, `Approved`, `Scheduled` e `ChangesRequested`.

Post materializado de pacote aprovado sai de `Draft` para `Approved` por `AcceptMaterializedIdea`, sem segundo portal, quando há `IdeaId`, legenda preenchida e pacote `Approved`. Posts do planner sem `IdeaId` seguem o portal atual.

Após o cliente solicitar alterações (`ChangesRequested`), a equipe pode revisar a legenda (`:revise-caption`), reagendar e reenviar para aprovação (`:submit`).

Formatos previstos: `FeedImage`, `FeedCarousel`, `Reel`, `TikTokVideo`, `StoryImage`, `StoryVideo`.

Story existe no domínio (proporção 9:16, teto de legenda próprio e rascunho editorial sem mídia). A publicação automática de Story permanece desligada até existir adaptador da rede: `:schedule` devolve `Social.PublishFormatUnsupported` e não cria `PublicationJob`. O planner editorial desta fase não inclui Story no ciclo.

Pilares de conteúdo: `Authority`, `Sale`, `Connection`, `SocialProof`.

---

## 3. Catálogo de erros de negócio

| Código | Quando |
| :--- | :--- |
| `Social.WorkspaceRequired` | `WorkspaceId` vazio. |
| `Social.ConnectionNotFound` | Conexão orgânica inexistente no workspace. |
| `Social.TokenRevoked` | Conexão revogada ou refresh rejeitado pela rede. |
| `Social.OAuthStateInvalid` | State ausente, expirado, adulterado ou de outro tenant/workspace. |
| `Social.RedirectUriInvalid` | Redirect ausente, não absoluto ou HTTP fora de loopback. |
| `Social.TenantRequired` | Tenant não resolvido ao iniciar OAuth orgânico. |
| `Social.OAuthConfigurationMissing` | AppId / ClientKey da rede orgânica não configurado. |
| `Social.OAuthExchangeFailed` | Troca de código rejeitada ou falha de transporte com o provedor. |
| `Social.VaultPurposeMismatch` | Propósito criptográfico não corresponde ao envelope do token. |
| `Social.OrganicAccountNotFound` | Nenhuma conta elegível para publicação após o consentimento. |
| `Social.OrganicAccountAmbiguous` | Mais de uma conta elegível (seleção automática não permitida). |
| `Social.PlatformUnsupported` | Rede fora de `Instagram`, `FacebookPage`, `TikTok`. |
| `Social.FormatNotAllowedOnPlatform` | Combinação de rede e formato fora da matriz (ex.: Story no TikTok, Reel na Page, `TikTokVideo` no Instagram, carrossel no TikTok). |
| `Social.MediaAspectInvalid` | Mídia fora da proporção exigida pelo formato. |
| `Social.MediaMimeInvalid` | MIME fora de `image/jpeg`, `image/png`, `video/mp4` ou incompatível com o formato. |
| `Social.MediaUnreadable` | Cabeçalho do arquivo não permite ler dimensões/duração. |
| `Social.MediaTooLarge` | Arquivo acima do teto configurado (`SocialPublishing:Media:MaxUploadBytes`). |
| `Social.CarouselItemCountInvalid` | Carrossel com menos de 2 ou mais de 10 itens. |
| `Social.CaptionTooLong` | Legenda acima do teto da rede. |
| `Social.CaptionRequired` | Legenda ausente ou só espaços em revisão. |
| `Social.CopyContainsForbiddenTerm` | Legenda gerada contém termo proibido do Brand Voice. |
| `Social.CopyGenerationFailed` | Provedor de IA indisponível, timeout ou resposta inválida. |
| `Social.AiConfigurationMissing` | `SocialAi:BaseUrl`, `Model` ou `ApiKey` ausentes. |
| `Social.ImageGenerationFailed` | Falha de rede ou resposta inválida do Gemini (imagem). |
| `Social.ImageAiConfigurationMissing` | `SocialImageAi:BaseUrl`, `Model` ou `ApiKey` ausentes. |
| `Social.ImageGenerationFormatUnsupported` | Geração de imagem só para `FeedImage`, `FeedCarousel` e `StoryImage`. |
| `Social.ImageGenerationDirectionTooLong` | Campo `direction` acima de 500 caracteres. |
| `Social.IdeaNotApproved` | Geração ou aceite com post materializado em `Draft`, ou pacote de origem que não está `Approved`. |
| `Social.CarouselSlideCountInvalid` | Carrossel gerado fora de 2–10 slides. |
| `Social.VideoGenerationFailed` | Falha de rede ou resposta inválida do Gemini (vídeo), inclusive sonda sem duração. |
| `Social.VideoAiConfigurationMissing` | `SocialVideoAi:BaseUrl`, `Model` ou `ApiKey` ausentes. |
| `Social.VideoDurationInvalid` | Duração do vídeo gerado fora de 1–15 segundos. |
| `Social.VideoGenerationFormatUnsupported` | Geração de vídeo só para `Reel`, `TikTokVideo` e `StoryVideo`. |
| `Social.VideoProviderTransient` | 429, 5xx ou timeout do provedor de vídeo; a corrida pode ser retentada. |
| `Social.HashtagPolicyViolated` | Hashtag duplicada, com espaço ou acima do teto configurado. |
| `Social.PillarWeightsInvalid` | Pesos dos pilares somam valor diferente de 100 ou algum peso é negativo. |
| `Social.BrandVoiceNotFound` | Workspace sem DNA de marca persistido. |
| `Social.PlanRangeInvalid` | Data final do cronograma anterior à data inicial. |
| `Social.PostsPerWeekInvalid` | Posts por semana fora do intervalo 1–7. |
| `Social.TimeZoneInvalid` | Fuso IANA ausente ou desconhecido no planner. |
| `Social.SlotNotReschedulable` | Post em `Publishing`, `Published` ou `Cancelled`. |
| `Social.InvalidTransition` | Transição de status não permitida pela máquina de estados. |
| `Social.ApprovalTokenInvalid` | Link de aprovação indisponível (token inválido, expirado ou revogado). |
| `Social.ApprovalLinkExpirationInvalid` | Expiração do link inválida na emissão autenticada. |
| `Social.ApprovalCommentRequired` | Comentário ausente em solicitação de alterações no portal público. |
| `Social.ApprovalPostSelectionRequired` | Nenhum post selecionado na decisão pública. |
| `Social.ApprovalTokenInvalid` | Link de aprovação indisponível (token inválido, expirado ou revogado). |
| `Social.ApprovalLinkExpirationInvalid` | Expiração do link inválida na emissão. |
| `Social.ApprovalCommentRequired` | Comentário ausente em solicitação de alterações. |
| `Social.ApprovalPostSelectionRequired` | Nenhum post selecionado na decisão pública. |
| `Social.PostNotFound` | Post inexistente ou de outro workspace. |
| `Social.ScheduleInThePast` | Post em `Scheduled` recebeu `scheduledAtUtc` anterior ao instante atual. |
| `Social.ScheduleInstantNotUtc` | Instant de reagendamento ou revisão sem `DateTimeKind.Utc`. |
| `Social.UserRequired` | Operação exige usuário autenticado no tenant. |
| `Social.ApprovalTokenInvalid` | Token ausente, expirado, revogado ou de outro workspace. |
| `Social.PublishRateLimited` | Rede respondeu 429 ou quota esgotada. |
| `Social.PublishFailed` | Falha definitiva após o teto de tentativas ou erro funcional da rede. |
| `Social.PublishFormatUnsupported` | Formato sem publicação automática nesta versão (Story) ou formato recusado pelo adaptador da plataforma do post. |
| `Social.BoostAlreadyRequested` | Já existe sugestão aberta para o mesmo post. |
| `Social.BoostSuggestionNotFound` | Sugestão inexistente ou de outro workspace (mesma resposta nos dois casos). |
| `OrganicTraction.InsufficientData` | Menos de três posts com impressões na janela de 28 dias em todas as redes do workspace. |
| `Social.InsightsReadFailed` | Falha HTTP ou corpo inválido ao ler métricas orgânicas na rede. |
| `Social.StrategyRequired` | Ideação com flag `agents.social.ideation` ligada e sem estratégia vigente neste workspace. |
| `Social.IdeaPackInvalid` | Gate recusou o pacote (pilar, formato, rede, termo proibido, roteiro, citação ou intervalo). |
| `Social.IdeaPackNotFound` | Pacote inexistente, de outro workspace, ou corrida ainda sem pacote persistido. |

Todas as operações futuras devem retornar `Result` / `Result<T>` com esses códigos estáveis, sem `throw` para regra de negócio.

---

## 4. Modelo de domínio (Subfase 1.2)

Implementação em `SocialPublishing.Domain`, sem Entity Framework. Fábricas estáticas retornam `Result` / `Result<T>`; regras de negócio não lançam exceção.

### Agregados

| Tipo | Responsabilidade |
| :--- | :--- |
| `OrganicConnection` | Conexão OAuth orgânica por workspace; tokens apenas como `EncryptedAccessToken` / `EncryptedRefreshToken`; `Revoke` idempotente emite `OrganicConnectionRevoked`. |
| `OrganicPost` | Post agendado com máquina de estados, legenda, mídia (dimensões), `ScheduledAtUtc` e histórico `ScheduleRevision`. |
| `PublicationJob` | Job outbox por slot agendado: status, chave de idempotência, tentativas, `ClaimedAtUtc` (correlação com mensagem) e claim otimista via `RowVersion`. |
| `BrandVoiceProfile` | DNA de marca: tom, persona, contexto de negócio, cores da identidade visual, links absolutos, termos proibidos, `EmojiPolicy`, teto de hashtags e pesos dos pilares. |

### Value objects e constantes

| Tipo | Invariantes |
| :--- | :--- |
| `AspectRatio` / `AspectRatioRules` | Proporções nomeadas com tolerância relativa de **1%**: `1:1`, `4:5` (feed/carrossel), `9:16` (Reel/TikTok/Story). Constantes: `AspectRatioRules.Label11`, `Label45`, `Label916`. |
| `OrganicFormatSupport` | Matriz rede × formato. `Create` e `CreateEditorialDraft` recusam combinação ilegal com `Social.FormatNotAllowedOnPlatform`. O gate da ideia reusa esta regra e devolve `Social.IdeaPackInvalid` quando a combinação é ilegal no pacote. |
| `HashtagGroup` | Sem duplicata (case insensitive, `#` opcional), sem espaço interno; quantidade ≤ `min(tetoDoPerfil, tetoDaRede)` (Instagram/Page: 30, TikTok: 8). |
| `PillarWeights` | Quatro inteiros ≥ 0 somando exatamente 100. |
| `BrandBusinessProfile` | Resumo do negócio, público-alvo, oferta principal e diferenciais (todos opcionais, com tetos de tamanho). |
| `BrandVisualIdentity` | Cores primária, secundária e de destaque em hexadecimal (`#RGB`, `#RRGGBB`, `#RRGGBBAA`). |
| `CaptionLimits` | Instagram, Facebook Page e TikTok: **2200** caracteres no feed, carrossel, Reel e TikTok. Story (`StoryImage` / `StoryVideo`): constante `CaptionLimits.Story` = **250**. |
| `EditorialSlot` | Slot planejado: `LocalDate`, `UtcInstant`, pilar, rede e formato; sem legenda. |
| `EditorialCalendarPlanner` | Serviço estático de domínio; entrada intervalo, fuso IANA, posts/semana e semente; usa pesos de `BrandVoiceProfile`. |

### Transições de `OrganicPost`

| De | Para (permitido) | Rota HTTP autenticada (Subfase 4.1) |
| :--- | :--- | :--- |
| `Draft` | `PendingApproval`, `Cancelled` | `POST /api/v1/social/posts/{id}:submit?workspaceId=` |
| `ChangesRequested` | `PendingApproval`, `Cancelled` | `:submit` (reenvio após revisão); `POST /api/v1/social/posts/{id}:revise-caption?workspaceId=` (atualizar legenda, permanece em `ChangesRequested`) |
| `PendingApproval` | `Approved`, `Rejected`, `ChangesRequested`, `Cancelled` | `:approve`, `:reject` |
| `Approved` | `Scheduled`, `Cancelled` | `POST /api/v1/social/posts/{id}:schedule?workspaceId=` |
| `Scheduled` | `Publishing`, `Cancelled` | — |
| `Publishing` | `Published`, `Failed` | — |
| `Failed` | `Cancelled` | — |

Reagendamento (`Reschedule`): permitido em `Draft`, `PendingApproval`, `Approved`, `Scheduled` e `ChangesRequested`. Entrada HTTP: **`scheduledAtUtc`** (UTC). Cada alteração grava `ScheduleRevision` (de/para, `revisedByUserId`, `revisedAtUtc`). Post em `Scheduled` não aceita instante anterior ao relógio da aplicação → `Social.ScheduleInThePast`. Bloqueado em `Publishing`, `Published`, `Cancelled` → `Social.SlotNotReschedulable`. Permissão: `social.copilot.generate` (`SocialCopilotGenerate`).

**Persistência:** colunas `datetime2` do schema `social` não armazenam fuso; o `SocialPublishingDbContext` aplica conversores EF que materializam todos os `DateTime` / `DateTime?` relidos com `DateTimeKind.Utc`, alinhando o domínio (`ScheduleRevision`, `PublicationJob`, etc.) sem alterar o tipo SQL.

Carrossel (`FeedCarousel`): entre **2** e **10** itens de mídia.

Rascunho editorial (`CreateEditorialDraft`) permite Story sem mídia, no mesmo precedente de Reel. `Create` de `StoryVideo` exige mídia 9:16; `StoryImage` aceita nascer sem mídia e, quando houver item, exige exatamente um arquivo 9:16.

### Matriz rede × formato

| Formato | Instagram | Facebook Page | TikTok |
| :--- | :---: | :---: | :---: |
| `FeedImage` | sim | sim | sim |
| `FeedCarousel` | sim | sim | não |
| `Reel` | sim | não | não |
| `TikTokVideo` | não | não | sim |
| `StoryImage` | sim | sim | não |
| `StoryVideo` | sim | sim | não |

Combinação marcada como não → `Social.FormatNotAllowedOnPlatform` na criação do post. `FeedImage` no TikTok permanece permitido no domínio; a publicação continua sujeita ao adaptador.

### Exemplo JSON — post em `Draft`

```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "connectionId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
  "platform": "Instagram",
  "format": "FeedImage",
  "pillar": "Authority",
  "status": "Draft",
  "caption": "Legenda dentro do teto da rede.",
  "scheduledAtUtc": "2026-06-02T13:00:00Z",
  "media": [
    {
      "width": 1080,
      "height": 1350,
      "sortOrder": 0
    }
  ]
}
```

---

## 5. Persistência no banco do tenant (Subfase 1.3)

Contexto: `SocialPublishingDbContext` (não herda `TenantDbContext`). Histórico EF: `social.__EFMigrationsHistory`. Repositórios: `IOrganicConnectionRepository`, `IOrganicPostRepository`, `IBrandVoiceRepository`; commit transacional: `ISocialPublishingUnitOfWork` (publica eventos de domínio via ICommandBus após `SaveChanges`).

### Diagrama lógico (schema `social`)

| Tabela | Colunas principais | Índices / FK |
| :--- | :--- | :--- |
| `OrganicConnections` | `Id`, `WorkspaceId`, `Platform`, `ExternalAccountId`, `DisplayName`, `EncryptedAccessToken`, `EncryptedRefreshToken`, `AccessTokenExpiresAtUtc`, `Scopes`, `Status`, `CreatedAtUtc` | Único `(WorkspaceId, Platform, ExternalAccountId)` |
| `OrganicPosts` | `Id`, `WorkspaceId`, `ConnectionId`, `Platform`, `Format`, `Pillar`, `Caption`, `ScheduledAtUtc`, `Status`, `CreatedAtUtc`, `IdeaId` | `(WorkspaceId, ScheduledAtUtc)`; único filtrado `IdeaId` |
| `GeneratedCarouselSlideCheckpoints` | `Id`, `PostId`, `SlideIndex`, `AssetId`, `ObjectKey`, `MimeType`, `Width`, `Height`, `CreatedAtUtc` | Único `(PostId, SlideIndex)` |
| `ScheduleRevisions` | `Id`, `OrganicPostId`, `PreviousScheduledAtUtc`, `NewScheduledAtUtc`, `RevisedByUserId`, `RevisedAtUtc` | FK → `OrganicPosts` (cascade) |
| `OrganicMediaAssets` | `Id`, `OrganicPostId` (nullable), `WorkspaceId`, `Format`, `ObjectKey`, `MimeType`, `DurationMilliseconds`, `AspectLabel`, `Width`, `Height`, `SortOrder` | FK opcional → `OrganicPosts` (cascade); índice `WorkspaceId`. **Sem coluna de binário.** A leitura do agregado expõe `OrganicPost.Media` ordenada por `SortOrder` (índice 0-based do carrossel), independentemente da ordem física do SQL. |
| `BrandVoiceProfiles` | `Id`, `WorkspaceId`, `Tone`, `Persona`, `EmojiPolicy`, `HashtagLimit`, pilares (`PillarAuthority`…), `LanguageCode`, `BusinessSummary`, `TargetAudience`, `MainOffer`, `Differentiators`, `PrimaryColor`, `SecondaryColor`, `AccentColor`, `LogoObjectKey`, `LogoContentType`, `MandatoryLinksJson`, `ForbiddenTermsJson`, `CreatedAtUtc` | Único `WorkspaceId` |

Exemplo de valor persistido para token (nunca plaintext):

```json
{
  "encryptedAccessToken": "AES256-CBC-BASE64-CIPHERTEXT-EXAMPLE",
  "encryptedRefreshToken": null
}
```

---

## 6. HTTP — resumo do módulo (Subfase 1.4)

### `GET /api/v1/social/status`

- **Autenticação:** esquema `Tenant` (JWT) + tenant resolvido (`X-Tenant-Id` ou claim `tenant_id`).
- **Autorização:** `TenantPermission.SocialRead` (`social.read`), com validação de carteira quando o papel exige.
- **Query:** `workspaceId` (GUID obrigatório).

#### Exemplo de resposta (`200 OK`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "connections": 0,
    "scheduledPosts": 0
  }
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | Usuário sem `SocialRead` ou fora da carteira |
| `Social.WorkspaceRequired` | 400 | `workspaceId` vazio |
| `Workspace.NotFound` | 404 | Workspace inexistente no inquilino (consulta Tenants na composição) |

---

## 6.1 OAuth orgânico — início do fluxo (Subfase 2.1 / rota 2.2)

Consulta ICommandBus **`StartOrganicAuthorizationQuery`** (Application), exposta via **`POST /api/v1/social/connections/authorize`** com permissão **`social.connections.manage`**.

### Entrada (query)

| Campo | Tipo | Regra |
| :--- | :--- | :--- |
| `WorkspaceId` | GUID | Obrigatório |
| `Platform` | `Instagram` \| `FacebookPage` \| `TikTok` | Enum suportado |
| `RedirectUri` | string | Absoluta; HTTPS ou HTTP em loopback |

### State anti-CSRF

- Formato: `{base64url(json)}.{base64url(hmac-sha256)}`.
- Payload: `TenantId`, `WorkspaceId`, `OrganicPlatform`, `RedirectUri`, `IssuedAtUtc`, `Nonce` (32 bytes hex).
- TTL: **15 minutos**; mesma resposta `Social.OAuthStateInvalid` para adulteração, expiração ou tenant/workspace divergente.
- Chave HMAC: `SocialPublishing:OAuth:StateSigningKey` (variável `SocialPublishing__OAuth__StateSigningKey`, distinta de `Integrations:OAuth:StateSigningKey`). O Compose entrega essa variável somente ao serviço `webapi`. Sem ela, o host falha em `ValidateOnStart` porque a chave precisa ter pelo menos 32 caracteres.

### Provedores e escopos default (`OrganicOAuthOptions`)

| Plataforma | Host de autorização | Escopos default |
| :--- | :--- | :--- |
| Instagram | `https://www.facebook.com/{GraphApiVersion}/dialog/oauth` | `pages_show_list,pages_read_engagement,instagram_basic,instagram_content_publish` |
| Facebook Page | idem Meta | `pages_show_list,pages_read_engagement,pages_manage_posts` |
| TikTok | `https://www.tiktok.com/v2/auth/authorize/` | `user.info.basic,video.publish,video.upload` |

`META_APP_ID`, `META_APP_SECRET` e `META_GRAPH_API_VERSION` podem alimentar a Meta orgânica; TikTok orgânico usa `SocialPublishing:OAuth:TikTok:ClientKey`.

### Exemplo de retorno (`Result<StartOrganicAuthorizationResponse>`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "authorizationUrl": "https://www.facebook.com/v26.0/dialog/oauth?client_id=...&redirect_uri=...&state=...&scope=...&response_type=code",
    "state": "eyJUZXNhbnRJZCI6...signature",
    "expiresAtUtc": "2026-11-02T15:15:00Z"
  }
}
```

| Código | Quando |
| :--- | :--- |
| `Social.WorkspaceRequired` | `WorkspaceId` vazio |
| `Social.PlatformUnsupported` | Plataforma inválida |
| `Social.RedirectUriInvalid` | Redirect inválido |
| `Social.TenantRequired` | Contexto de tenant ausente |
| `Social.OAuthConfigurationMissing` | Credencial do app da rede não configurada |

---

## 6.2 OAuth orgânico — callback e cofre (Subfase 2.2)

Comando ICommandBus **`CompleteOrganicAuthorizationCommand`**, rota **`POST /api/v1/social/connections/callback`**, mesma permissão **`social.connections.manage`**.

### Entrada (`CompleteOrganicAuthorizationRequest`)

| Campo | Tipo | Regra |
| :--- | :--- | :--- |
| `workspaceId` | GUID | Obrigatório; deve coincidir com o payload do `state` |
| `code` | string | Obrigatório salvo `providerError` |
| `state` | string | State HMAC emitido no authorize |
| `redirectUri` | string | Deve ser idêntica à usada na emissão do state |
| `providerError` | string? | Se presente → `Social.OAuthExchangeFailed` (sem troca de código) |

### Cofre (`OrganicTokenProtector`)

- Envelope JSON `{ purpose, secret }` cifrado com **`IEncryptionService`** (AES-256-CBC do kernel).
- Propósito: `organic:{platform}:{workspaceId}:{connectionId}` (`OrganicConnection.EncryptionPurpose`).
- Decifrar com propósito divergente → **`Social.VaultPurposeMismatch`** (resposta não contém o segredo).
- A API **nunca** retorna access token ou refresh token.

### Resolução de conta (Meta)

- **Instagram:** exatamente uma Page com `instagram_business_account`; persiste id/username do IG e **token da Page**.
- **Facebook Page:** exatamente uma Page em `/me/accounts`.
- **TikTok:** `open_id` + `display_name` via Content Posting API; refresh token cifrado quando fornecido.

### Reconexão

- Índice único `(WorkspaceId, Platform, ExternalAccountId)`: segunda conclusão **atualiza** a mesma linha (`Reauthorize`), preservando `ConnectionId`.
- Conexão previamente `Revoked` volta a `Active` após novo consentimento.

### Exemplo de sucesso (`200 OK`, sem segredos)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "connectionId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "platform": "Instagram",
    "displayName": "brand",
    "accessTokenExpiresAtUtc": "2026-12-02T12:00:00Z"
  }
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Social.OAuthStateInvalid` | 422 | State inválido ou `redirectUri` divergente |
| `Social.OAuthExchangeFailed` | 422 | Provedor rejeitou código ou negou consentimento |
| `Social.OrganicAccountNotFound` | 422 | Nenhuma conta publicável encontrada |
| `Social.OrganicAccountAmbiguous` | 422 | Múltiplas contas elegíveis |
| `Social.VaultPurposeMismatch` | 422 | Falha interna de propósito ao decifrar (testes/consumo futuro) |
| `Auth.Forbidden` | 403 | Sem `social.connections.manage` ou fora da carteira |
| `Workspace.NotFound` | 404 | Workspace inexistente no inquilino |

**Fora da Subfase 2.2:** nonce/state de uso único persistido em banco (state continua stateless; o code é single-use no provedor). **Refresh preventivo** e **revogação remota na rede** permanecem na Subfase 2.3 (pendente).

---

## 6.3 OAuth orgânico — listagem e revogação local (Subfase 2.3 parcial / 5.1)

Consulta **`ListOrganicConnectionsQuery`** (`social.read`) e comando **`RevokeOrganicConnectionCommand`** (`social.connections.manage`). A revogação local zera o refresh token e substitui o ciphertext por marcador fixo (`OrganicConnection.RevokedCredentialMarker`); **não** chama a API da Meta/TikTok.

| Rota | Permissão | Descrição |
| :--- | :--- | :--- |
| `GET /api/v1/social/connections?workspaceId=` | `social.read` | Lista metadados sem segredos |
| `DELETE /api/v1/social/connections/{connectionId}?workspaceId=` | `social.connections.manage` | Revoga localmente (idempotente) |

### Exemplo de listagem (`200 OK`)

```json
{
  "isSuccess": true,
  "value": [
    {
      "connectionId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
      "platform": "Instagram",
      "displayName": "marca",
      "externalAccountId": "17841400000000000",
      "status": "Active",
      "accessTokenExpiresAtUtc": "2026-12-02T12:00:00Z"
    }
  ]
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Social.ConnectionNotFound` | 404 | `connectionId` inexistente ou de outro workspace |
| `Social.TenantRequired` | 401 | Tenant não resolvido no pipeline |
| `Social.WorkspaceRequired` | 400 | `workspaceId` vazio |

---

## 7. Mídia orgânica — metadados e object store (Subfase 2.4)

### Decisão

O SQL Server do tenant guarda **somente metadados** (`ObjectKey`, MIME, dimensões, duração, rótulo de proporção). O binário fica na porta **`IOrganicMediaStore`** (`SaveAsync`, `OpenReadAsync`, `DeleteAsync`). Upload inválido não deixa objeto órfão: gravação em **staging**, validação de domínio, `DeleteAsync` em falha; promoção para **durable** só após sucesso.

### Proporções (fixadas nos testes `OrganicMediaAssetTests`)

| Formato | Proporções aceitas |
| :--- | :--- |
| `FeedImage`, `FeedCarousel` | `1:1`, `4:5` |
| `Reel`, `TikTokVideo`, `StoryImage`, `StoryVideo` | `9:16` |
| `FeedCarousel` (itens após o primeiro) | Mesmo rótulo da mídia âncora (`carouselAnchorAssetId`) |

### MIME permitidos

- Imagens: `image/jpeg`, `image/png` (feed/carrossel/`StoryImage`).
- Vídeo: `video/mp4` (Reel/TikTok/`StoryVideo`).

### Porta `IOrganicMediaStore`

| Método | Contrato |
| :--- | :--- |
| `SaveAsync` | Recebe `OrganicMediaStorageTier` (`Staging` ou `Durable`). Chave durável: `{KeyPrefix}/durable/{tenantId}/{workspaceId}/{assetId}`. |
| `OpenReadAsync` | Retorna `Stream` legível para inspeção de cabeçalho ou publicação futura. |
| `DeleteAsync` | Remove objeto por chave (limpeza de staging ou rollback). |

Implementação: com `ObjectStorage:Provider=Local` (padrão), **`LocalOrganicMediaStore`** em `SocialPublishing:Media:LocalRoot`. Com `ObjectStorage:Provider=MinIO`, **`ObjectStoreOrganicMediaStore`** no bucket `admetricspro-organic` via `IObjectStore` (Fase 4 entregue — [object-storage.md](object-storage.md)). `MaxUploadBytes` e `KeyPrefix` permanecem em `SocialPublishing:Media`.

**Leitura pública (publicação nas redes):** `IOrganicMediaPublicUrlResolver` emite `https://{ObjectStorage:PublicBaseUrl}/api/v1/public/media/{token}` (HMAC, MIME no token). Endpoint anônimo `GET /api/v1/public/media/{token}` faz stream após validar tenant e expiração. Prévia autenticada no Blazor continua em `GET /api/v1/social/posts/{id}/media/{assetId}` + ticket `/social/media-preview/{ticket}` quando não há URL pública.

### `POST /api/v1/social/media`

- **Autenticação:** esquema `Tenant` + tenant resolvido.
- **Autorização:** `social.media.manage` (`TenantPermission.SocialMediaManage`).
- **Content-Type:** `multipart/form-data`
- **Campos:** `workspaceId` (GUID), `format` (`FeedImage`, `FeedCarousel`, `Reel`, `TikTokVideo`, `StoryImage`, `StoryVideo`), `file`, `carouselAnchorAssetId` (opcional).
- **Limite:** `SocialPublishing:Media:MaxUploadBytes` (padrão 110 MB); acima → **413**.

**Resposta 201:**

```json
{
  "isSuccess": true,
  "value": {
    "assetId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "format": "FeedImage",
    "mimeType": "image/jpeg",
    "width": 1080,
    "height": 1080,
    "durationMilliseconds": null,
    "aspectLabel": "1:1",
    "objectKey": "organic-media/durable/{tenantId}/{workspaceId}/{assetId}"
  }
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Social.MediaAspectInvalid` | 422 | Proporção ou carrossel inconsistente |
| `Social.MediaMimeInvalid` | 422 | MIME não permitido ou incompatível |
| `Social.MediaUnreadable` | 422 | Cabeçalho ilegível |
| `Social.MediaTooLarge` | 413 | Arquivo acima do teto |
| `Auth.Forbidden` | 403 | Sem `social.media.manage` |

Comando ICommandBus: **`RegisterOrganicMediaCommand`** (stream não é persistido; apenas metadados e chave).

---

## 7.1 Brand Voice — ingestão (Subfase 3.1)

Um perfil por workspace (`social.BrandVoiceProfiles`, índice único em `WorkspaceId`). Segunda gravação **atualiza** o mesmo registro (`Id` e `CreatedAtUtc` preservados).

Comandos ICommandBus: **`UpsertBrandVoiceCommand`**, consulta **`GetBrandVoiceQuery`**.

| Rota | Permissão | Descrição |
| :--- | :--- | :--- |
| `PUT /api/v1/social/brand-voice/{workspaceId}` | `social.copilot.generate` | Cria ou atualiza o DNA de marca |
| `GET /api/v1/social/brand-voice/{workspaceId}` | `social.read` | Lê o perfil persistido |
| `POST /api/v1/social/brand-voice/{workspaceId}/logo` | `social.copilot.generate` | Envia ou substitui a logo do cliente (multipart `file`; exige perfil já salvo) |
| `DELETE /api/v1/social/brand-voice/{workspaceId}/logo` | `social.copilot.generate` | Remove logo e objeto no bucket orgânico |
| `GET /api/v1/social/brand-voice/{workspaceId}/logo` | `social.read` | Retorna bytes da logo para prévia autenticada (`Content-Type` da imagem) |

A logo do **cliente do workspace** é distinta da marca white-label da agência. O binário fica no bucket orgânico (`IBrandLogoStore`, chave `{prefix}/{tenantId:N}/brand-voice/{workspaceId:N}/logo`). Formatos: PNG, JPEG, WebP; teto **2 MB**; SVG não é aceito (referência na Interactions API do Gemini).

### Entrada (`UpsertBrandVoiceRequest`)

```json
{
  "tone": "Profissional e acolhedor",
  "persona": "Especialista em performance digital",
  "mandatoryLinks": ["https://cliente.com/sobre"],
  "forbiddenTerms": ["grátis", "milagre"],
  "emojiPolicy": "Sparingly",
  "hashtagLimit": 20,
  "authorityWeight": 40,
  "saleWeight": 20,
  "connectionWeight": 25,
  "socialProofWeight": 15,
  "languageCode": "pt-BR",
  "businessSummary": "Clínica odontológica premium em São Paulo",
  "targetAudience": "Adultos 30-55 com foco em estética",
  "mainOffer": "Implantes e clareamento",
  "differentiators": "Equipe 100% especializada",
  "primaryColor": "#2563EB",
  "secondaryColor": "#FFFFFF",
  "accentColor": "#F59E0B"
}
```

`emojiPolicy`: `Allowed`, `Sparingly`, `Forbidden`. Campos de negócio e cores são opcionais; cores inválidas retornam `Social.BrandColorInvalid`; textos acima do teto retornam `Social.BrandBusinessInfoTooLong`.

### Exemplo de sucesso (`200 OK`, `Result<BrandVoiceDto>`)

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "tone": "Profissional e acolhedor",
    "persona": "Especialista em performance digital",
    "mandatoryLinks": ["https://cliente.com/sobre"],
    "forbiddenTerms": ["grátis", "milagre"],
    "emojiPolicy": "Sparingly",
    "hashtagLimit": 20,
    "authorityWeight": 40,
    "saleWeight": 20,
    "connectionWeight": 25,
    "socialProofWeight": 15,
    "languageCode": "pt-BR",
    "businessSummary": "Clínica odontológica premium em São Paulo",
    "targetAudience": "Adultos 30-55 com foco em estética",
    "mainOffer": "Implantes e clareamento",
    "differentiators": "Equipe 100% especializada",
    "primaryColor": "#2563EB",
    "secondaryColor": "#FFFFFF",
    "accentColor": "#F59E0B",
    "hasLogo": true,
    "logoContentType": "image/png",
    "createdAtUtc": "2026-11-03T12:00:00Z"
  }
}
```

`hasLogo` e `logoContentType` refletem metadados persistidos; a chave do objeto **não** é exposta na API.

### Erros de borda

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Social.WorkspaceRequired` | 400 | `workspaceId` vazio na rota |
| `Social.PillarWeightsInvalid` | 422 | Soma dos quatro pesos ≠ 100 ou peso negativo (repositório **não** é chamado) |
| `Social.BrandVoiceRequired` | 422 | Tom ou persona vazios |
| `Social.HashtagLimitInvalid` | 422 | Teto de hashtags ≤ 0 |
| `Social.MandatoryLinkInvalid` | 422 | Link não absoluto |
| `Social.BrandColorInvalid` | 422 | Cor informada fora do formato hexadecimal aceito |
| `Social.BrandBusinessInfoTooLong` | 422 | Campo de negócio acima do teto (resumo 2000, público/oferta 1000, diferenciais 2000) |
| `Social.BrandVoiceNotFound` | 404 | `GET` sem perfil para o workspace |
| `Social.BrandLogoInvalid` | 422 | MIME/extensão/cabeçalho inválido |
| `Social.BrandLogoTooLarge` | 422 | Arquivo acima de 2 MB |
| `Social.BrandLogoNotFound` | 404 | `GET`/`DELETE` de logo sem metadados |
| `Social.BrandLogoUnavailable` | 500 | Logo configurada mas objeto ilegível na geração de imagem |

Na geração de arte (`GeneratePostImageCommand`), quando `hasLogo` é verdadeiro o handler carrega os bytes e o `HttpGeminiImageGenerator` envia `input` multimodal (`text` + `image` em Base64) para o modelo incorporar o logotipo na composição.

---

## 7.2 Cronograma editorial determinístico (Subfase 3.2)

Serviço puro em `SocialPublishing.Domain.Planning`: **`EditorialCalendarPlanner.Plan`**. Não há rota HTTP, persistência nem provedor de IA nesta subfase. Os pesos vêm exclusivamente de `BrandVoiceProfile.PillarWeights`.

### Entrada lógica

| Parâmetro | Regra |
| :--- | :--- |
| `brandVoice` | Obrigatório; `null` → `Social.BrandVoiceNotFound` |
| `rangeStart` / `rangeEnd` | `DateOnly` inclusivos; fim &lt; início → `Social.PlanRangeInvalid` |
| `timeZoneId` | IANA (ex.: `America/Sao_Paulo`); vazio ou inválido → `Social.TimeZoneInvalid` |
| `postsPerWeek` | Inteiro **1–7**; fora → `Social.PostsPerWeekInvalid` |
| `seed` | Altera ordem de pilares e deslocamento do ciclo rede/formato; **não** altera contagens por pilar |

Horário local fixo por slot: **10:00** no fuso informado. Conversão via `TimeZoneInfo.ConvertTimeToUtc` (inclui regras históricas de horário de verão).

### Semanas e dias

- Semana editorial começa na **segunda-feira** (calendário civil no fuso do workspace).
- Por semana, dias candidatos na ordem seg → ter → qua → qui → sex → sáb → dom, limitados a `postsPerWeek` e ao intervalo `[rangeStart, rangeEnd]`.
- Semana parcial usa a **contagem real** de slots daquela semana (`N`) para quotas, não `postsPerWeek` quando há menos dias no intervalo.

### Quotas por pilar (maior resto / Hamilton)

Para cada semana com `N` slots:

1. `cota = N × peso / 100` (decimal).
2. Atribui o piso inteiro de cada pilar.
3. Distribui assentos restantes pelos maiores restos fracionários.
4. Empate de resto: `Authority`, `Connection`, `SocialProof`, `Sale`.

Exemplo **N = 5**, pesos **40 / 20 / 25 / 15**: contagens **2 / 1 / 1 / 1** (`Authority` recebe 2; `SocialProof` recebe o assento extra pelo resto 0,75).

### Ordem dos pilares e espaçamento de `Sale`

1. Monta lista na ordem fixa `Authority`, `Sale`, `Connection`, `SocialProof`, repetindo cada pilar conforme a contagem.
2. Rotação à esquerda de `seed % N`.
3. Se dois `Sale` ocupam **datas locais consecutivas** e existe um slot não-`Sale` separável, troca o segundo `Sale` com o não-`Sale` mais próximo à frente (depois para trás). Se não for possível, mantém adjacência.

### Ciclo rede / formato

Índice `(ordinalNaSemana + seed) % 5`, zero-based na semana:

| Índice | Rede | Formato |
| :---: | :--- | :--- |
| 0 | Instagram | FeedImage |
| 1 | FacebookPage | FeedImage |
| 2 | Instagram | Reel |
| 3 | TikTok | TikTokVideo |
| 4 | Instagram | FeedCarousel |

### Exemplo de semana (2026-11-02 a 2026-11-06, 5 posts, 40/20/25/15, seed 0, `America/Sao_Paulo`)

| Dia local | UTC (10:00 local) | Pilar | Rede | Formato |
| :--- | :--- | :--- | :--- | :--- |
| 2026-11-02 (seg) | 2026-11-02T13:00:00Z | Authority | Instagram | FeedImage |
| 2026-11-03 (ter) | 2026-11-03T13:00:00Z | Sale | FacebookPage | FeedImage |
| 2026-11-04 (qua) | 2026-11-04T13:00:00Z | Connection | Instagram | Reel |
| 2026-11-05 (qui) | 2026-11-05T13:00:00Z | SocialProof | TikTok | TikTokVideo |
| 2026-11-06 (sex) | 2026-11-06T13:00:00Z | Authority | Instagram | FeedCarousel |

Prova de fuso (DST histórico): segunda **2018-10-29** 10:00 → **13:00Z**; segunda **2018-11-05** 10:00 → **12:00Z** (UTC−2 na segunda semana).

### Saída (`EditorialSlot`)

Cada item contém `localDate`, `utcInstant`, `pillar`, `platform`, `format`. Sem caption, hashtags ou mídia. Materialização em `OrganicPost` fica na Subfase 3.4.

---

## 7.3 Legendas, copys e hashtags por rede (Subfase 3.3)

Comando ICommandBus **`GenerateSlotCopyCommand`** (permissão `social.copilot.generate`). Consumido internamente pelo **`POST /api/v1/social/plans:generate`** (Subfase 3.4).

### Fluxo

1. Carrega `BrandVoiceProfile` do workspace (`Social.BrandVoiceNotFound` se ausente).
2. Monta **`CopyBrief`** determinístico (`CopyBriefBuilder` + `CopyFormatInstructions`) — persona, tom, termos proibidos, links, pilar, rede, formato e instrução específica (carrossel → sequência de cards; Reel/TikTok → gancho falado; feed Instagram vs Facebook Page distintos). **Nenhum token OAuth** entra no brief.
3. Chama **`ISocialCreativeGenerator`** (`HttpSocialCreativeGenerator`: `POST {BaseUrl}/chat/completions`, API compatível com OpenAI; `response_format: json_object`, até **duas tentativas** em 429/5xx/timeout/JSON inválido ou `finish_reason=length`; extração do primeiro objeto JSON quando o modelo envolver texto extra).
4. **`AiHashtagDraftSanitizer`** ajusta hashtags da IA (remove duplicatas entre grupos, descarta tokens com espaço, trunca no teto efetivo `min(perfil, rede)`).
5. **`CopyAcceptanceGate`** valida legenda (`CaptionLimits`, termos proibidos) e hashtags unificadas (`HashtagGroup.Create` com teto `min(perfil, rede)`).
6. Retorna **`GeneratedCopyDto`**; falhas não persistem post.

### Configuração (`SocialAi` / ADR 0018)

| Chave | Descrição |
| :--- | :--- |
| `SocialAi:BaseUrl` | URL base da API (ex.: `https://api.openai.com/v1`) |
| `SocialAi:Model` | Identificador do modelo |
| `SocialAi:ApiKey` | Chave Bearer (ou `SOCIAL_AI_API_KEY`) |
| `SocialAi:Temperature` | Padrão `0.7` |
| `SocialAi:MaxTokens` | Padrão `800` |
| `SocialAi:TimeoutSeconds` | Padrão `60` |

Em **Docker Compose**, defina as chaves no `.env` do host e use `docker compose --env-file .env up` (ou arquivo equivalente). O serviço **`webapi`** precisa receber `SocialAi__BaseUrl`, `SocialAi__Model`, `SocialAi__ApiKey` (e opcionais de temperatura/timeout) na seção `environment` do compose — o `--env-file` sozinho não injeta variáveis no processo .NET dentro do contêiner.

### Entrada do comando (exemplo)

```json
{
  "workspaceId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "localDate": "2026-11-02",
  "utcInstant": "2026-11-02T13:00:00Z",
  "pillar": "Authority",
  "platform": "Instagram",
  "format": "FeedImage"
}
```

### Brief lógico (campos inspecionáveis em teste)

O texto enviado ao modelo agrega: persona, tom, idioma, **data civil do slot** (`localDate`, com instrução de legenda única por dia), pilar, rede, formato, política de emoji, tetos de legenda, teto do perfil, **teto da rede**, **teto efetivo**, regra de hashtag única entre grupos, termos proibidos, links obrigatórios, `formatInstruction` e, quando informados no Brand Voice, resumo do negócio, público-alvo, oferta principal, diferenciais e paleta de cores. O adaptador instrui o modelo a usar esse contexto sem inventar dados ausentes. O modelo deve responder JSON:

```json
{
  "caption": "Texto da legenda…",
  "hashtags": {
    "brand": ["marca"],
    "niche": ["nicho"],
    "reach": ["alcance"]
  }
}
```

### Saída (`Result<GeneratedCopyDto>`)

```json
{
  "isSuccess": true,
  "value": {
    "caption": "Texto validado…",
    "hashtagGroups": {
      "brand": ["marca"],
      "niche": ["nicho"],
      "reach": ["alcance"]
    },
    "network": "Instagram",
    "pillar": "Authority",
    "warnings": ["Link obrigatório ausente na legenda: https://example.com/…"]
  }
}
```

`warnings` não bloqueiam a cópia (link obrigatório ausente). Termo proibido, legenda longa ou hashtag inválida reprovam antes de expor o DTO.

### Erros mapeados

| Código | HTTP (quando exposto na 3.4) | Quando |
| :--- | :---: | :--- |
| `Social.WorkspaceRequired` | 400 | `workspaceId` vazio |
| `Social.BrandVoiceNotFound` | 404 | Sem perfil de marca |
| `Social.CopyContainsForbiddenTerm` | 422 | Termo proibido na legenda |
| `Social.CaptionTooLong` | 422 | Acima de `CaptionLimits` |
| `Social.HashtagPolicyViolated` | 422 | Duplicata, espaço ou teto |
| `Social.CopyGenerationFailed` | 502 (comando isolado) / item em `failedSlots` (`plans:generate`) | Falha do provedor |
| `Social.AiConfigurationMissing` | 422 | Config incompleta |

---

## 7.4 Materializar plano em rascunhos (Subfase 3.4)

Orquestra resolução da grade de slots (`EditorialPlanSlotsResolver`: agente **`IEditorialPlanningAgent`** + **`EditorialPlanProposalGate`** quando a feature flag `social.planning.agent` está ativa para o tenant; senão **`EditorialCalendarPlanner.Plan`**), **`GenerateSlotCopyCommand`** (via `ISender`) e persistência de um **`OrganicPost`** em **`Draft`** por slot cuja cópia foi aceita. Permissão **`social.copilot.generate`**. Leitura do calendário: **`GET /api/v1/social/posts`** com **`social.read`**.

### Agente de planejamento (ADR 0054)

| Item | Detalhe |
| :--- | :--- |
| Flag | `social.planning.agent` no MasterDb (padrão desligada) |
| Porta | `IEditorialPlanningAgent` / `HttpEditorialPlanningAgent` (mesma seção `SocialAi`) |
| Validação | `EditorialPlanProposalGate` — pesos, fuso, redes conectadas, `Social.PlanProposalRejected` |
| Fallback | Proposta inválida, `Social.PlanAgentFailed`, `Social.AiConfigurationMissing` → planner determinístico |
| Persistência | `EditorialPlanGenerations.PlanningSource`, `PlanningRationale` no replay idempotente |

Proposta JSON esperada do modelo:

```json
{
  "rationale": "Semana focada em autoridade com espaçamento de vendas.",
  "slots": [
    {
      "local_date": "2026-11-02",
      "pillar": "Authority",
      "platform": "Instagram",
      "format": "FeedImage"
    }
  ]
}
```

### Rotas

| Método | Rota | Descrição |
| :--- | :--- | :--- |
| `POST` | `/api/v1/social/plans:generate` | Materializa o plano (corpo JSON abaixo). Com `Messaging:Enabled=true`, aceita o job assíncrono (`social.editorial-plan-generate.v1`) e retorna `UserInitiatedJobDto`; consulta em `GET /api/v1/workspaces/{workspaceId}/jobs/{jobId}`. |
| `GET` | `/api/v1/social/posts?workspaceId=&from=&to=` | Lista posts no intervalo UTC inclusivo de `ScheduledAtUtc`. |

### Entrada (`GenerateEditorialPlanRequest`)

```json
{
  "workspaceId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "rangeStart": "2026-11-02",
  "rangeEnd": "2026-11-06",
  "timeZoneId": "America/Sao_Paulo",
  "postsPerWeek": 5,
  "seed": 0
}
```

### Idempotência

Chave lógica: **`workspaceId` + `rangeStart` + `rangeEnd` + `seed`**. Persistida em `social.EditorialPlanGenerations` (índice único). Reexecução com a mesma chave devolve o **`GeneratedPlanDto`** já gravado quando o plano concluiu **sem** `failedSlots` retentáveis. Se o plano concluiu **com posts e `failedSlots`** cujos códigos são retentáveis (`Social.CopyGenerationFailed`, `Social.HashtagPolicyViolated`, `Social.AiConfigurationMissing`, `Social.ConnectionRequired`, `Social.CopyContainsForbiddenTerm`, `Social.CaptionTooLong`), uma nova chamada **reprocessa somente os slots falhos**, mantém `createdPostIds` e não duplica rascunhos. Se concluiu **sem posts** e só com `Social.AiConfigurationMissing`, `Social.CopyGenerationFailed` ou `Social.ConnectionRequired`, **reabre** o plano inteiro. `postsPerWeek` e `timeZoneId` **não** entram na chave.

### Fluxo por slot

1. Gera cópia via **`GenerateSlotCopyCommand`** (a LLM é chamada mesmo sem conta conectada).
2. Resolve conexão **`Active`** mais recente da plataforma do slot. Se ausente, o rascunho é gravado com `connectionId` vazio; a conta passa a ser obrigatória só na publicação.
3. Compõe legenda persistida: texto aceito + linha em branco + hashtags `#tag` (validação final contra `CaptionLimits`).
4. Cria post com **`OrganicPost.CreateEditorialDraft`** (Reel / carrossel / TikTok **sem mídia** nesta subfase).
5. **`CommitAsync` próprio por slot** (sucesso ou falha registrada no snapshot).

### Saída (`Result<GeneratedPlanDto>`) — sucesso parcial = HTTP 200

```json
{
  "isSuccess": true,
  "value": {
    "createdPostIds": ["a1b2c3d4-e5f6-7890-abcd-ef1234567890"],
    "failedSlots": [
      {
        "localDate": "2026-11-05",
        "utcInstant": "2026-11-05T13:00:00Z",
        "pillar": "SocialProof",
        "platform": "TikTok",
        "format": "TikTokVideo",
        "errorCode": "Social.CopyGenerationFailed",
        "errorDescription": "Não foi possível gerar a cópia com o provedor de IA. Tente novamente."
      }
    ],
    "planningSource": "Agent",
    "planningRationale": "Semana focada em autoridade com espaçamento de vendas."
  }
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Social.PlanProposalRejected` | — (interno) | Proposta do agente rejeitada pelo gate (fallback silencioso ao planner) |
| `Social.PlanAgentFailed` | — (interno) | Falha do provedor na proposta de cronograma (fallback ao planner) |

### Casos de borda

| Cenário | HTTP | Comportamento |
| :--- | :---: | :--- |
| Brand Voice ausente | **404** | Nenhum post criado; nenhum `CommitAsync` de slot. |
| Provedor indisponível no meio do plano | **200** | Slots anteriores permanecem; falha listada em `failedSlots`. |
| Chave de idempotência repetida (com posts e sem `failedSlots` retentáveis) | **200** | Mesmo `createdPostIds` / `failedSlots` do snapshot; sem duplicar. |
| Mesma chave após sucesso parcial (posts + `failedSlots` retentáveis) | **200** | Reinvoca a LLM só nos slots falhos; atualiza `createdPostIds` sem duplicar posts existentes. |
| Mesma chave após falha total de IA/config (`createdPostIds` vazio) | **200** | Reabre materialização e chama o provedor novamente (configure `SocialAi` no `webapi` antes). |
| Geração concorrente mesma chave (registro `InProgress`) | **409** | `Social.PlanGenerationInProgress`. |
| `to` &lt; `from` no GET | **422** | `Social.PostsRangeInvalid`. |

---

## 7.5 Pacote de ideias alinhado à estratégia (roadmap 02, fase 2)

O agente de social media propõe um `ContentIdeaPack` a partir da estratégia vigente, do Brand Voice e do intervalo pedido. Nenhum `OrganicPost` nasce nesta fase. Aprovação, drop e materialização estão na seção 7.6. Imagem, vídeo e calendário ficam nas fases 4 a 6. `POST /api/v1/social/plans:generate` e o fallback do ADR 0054 permanecem intactos.

### Diferença entre os dois agentes

| Porta | Entrada | Saída | Fallback |
| :--- | :--- | :--- | :--- |
| `IEditorialPlanningAgent` | Brand Voice, intervalo, redes | Grade de slots (data, pilar, rede, formato) | Planner determinístico (`EditorialCalendarPlanner`) |
| `ISocialIdeationAgent` | Estratégia vigente, Brand Voice, intervalo, ganchos já aprovados | Ideias com gancho, ângulo, CTA, roteiro ou slides, citando a estratégia | Sem fallback: segunda recusa devolve `Social.IdeaPackInvalid` e a corrida `SocialIdeation` termina `Failed` |

### Domínio

`ContentIdeaPack` é a unidade de decisão. Status da fase 2: `Proposed`, `PendingApproval`, `Approved`, `Rejected`. Nesta fase o pacote só nasce `Proposed`. A ideia não tem status próprio. O campo `Dropped` nasce `false`. A fase 3 acrescenta `ChangesRequested` e as mutações de revisão, drop, envio e decisão (seção 7.6).

`ContentIdea.Create` exige rede, formato, pilar, gancho, ângulo, CTA e `strategyProposalId`. Reel, TikTok e `StoryVideo` exigem roteiro com lista não vazia e teto `ContentIdeaLimits.MaxScenes` (12). Carrossel exige 2 a 10 slides com título e direção visual. `FeedImage` e `StoryImage` exigem uma direção visual. Par rede × formato reusa `OrganicFormatSupport`. Termo proibido do Brand Voice ou do dossiê devolve `Social.IdeaPackInvalid`. A geração de carrossel fora de 2–10 slides devolve `Social.CarouselSlideCountInvalid`.

O gate do pacote exige data local dentro do intervalo, soma de pilares igual a `EditorialCalendarPlanner.ComputeExpectedPillarCounts`, no máximo um `Sale` em dias civis adjacentes, slots por semana ISO até `postsPerWeek`, e ao menos uma citação estável da estratégia: `plan.d30.{i}`, `plan.d60.{i}`, `plan.d90.{i}`, `message.attract`, `message.capture`, `message.convert`.

O pedido de geração fica em `social.ContentIdeaPackGenerations` (intervalo, fuso, `postsPerWeek`, `strategyProposalId`). O `InputHash` da corrida é o id desse pedido em formato `N`. O payload da outbox continua só `{ tenantId, runId }`.

### JSON de um pacote com os cinco formatos

```json
{
  "id": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "workspaceId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "runId": "9b2c1d0e-4f5a-6789-abcd-ef0123456789",
  "strategyProposalId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
  "rangeStart": "2026-11-02",
  "rangeEnd": "2026-11-06",
  "timeZoneId": "America/Sao_Paulo",
  "postsPerWeek": 5,
  "status": "Proposed",
  "ideas": [
    {
      "id": "11111111-1111-1111-1111-111111111111",
      "localDate": "2026-11-02",
      "platform": "Instagram",
      "format": "FeedImage",
      "pillar": "Authority",
      "hook": "O erro que esvazia o funil",
      "angle": "Diagnóstico em 3 passos",
      "cta": "Salve este post",
      "strategyProposalId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      "strategyCitation": "plan.d30.0",
      "visualDirection": "Produto em fundo claro, texto curto no terço superior",
      "scenes": [],
      "slides": [],
      "dropped": false
    },
    {
      "id": "22222222-2222-2222-2222-222222222222",
      "localDate": "2026-11-03",
      "platform": "Instagram",
      "format": "FeedCarousel",
      "pillar": "Authority",
      "hook": "Três sinais de oferta fraca",
      "angle": "Checklist visual",
      "cta": "Arraste para o último slide",
      "strategyProposalId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      "strategyCitation": "message.attract",
      "visualDirection": null,
      "scenes": [],
      "slides": [
        { "title": "Sinal 1", "visualDirection": "Ícone de alerta em fundo neutro" },
        { "title": "Sinal 2", "visualDirection": "Comparativo antes e depois" }
      ],
      "dropped": false
    },
    {
      "id": "33333333-3333-3333-3333-333333333333",
      "localDate": "2026-11-04",
      "platform": "Instagram",
      "format": "Reel",
      "pillar": "Sale",
      "hook": "Fecha hoje com condição da semana",
      "angle": "Prova rápida da oferta",
      "cta": "Chame no direct",
      "strategyProposalId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      "strategyCitation": "message.convert",
      "visualDirection": null,
      "scenes": [
        { "text": "Abre no problema do ICP" },
        { "text": "Mostra a oferta em 5 segundos" }
      ],
      "slides": [],
      "dropped": false
    },
    {
      "id": "44444444-4444-4444-4444-444444444444",
      "localDate": "2026-11-05",
      "platform": "Instagram",
      "format": "StoryImage",
      "pillar": "Connection",
      "hook": "Bastidor da equipe",
      "angle": "Pessoa por trás da marca",
      "cta": "Responda o story",
      "strategyProposalId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      "strategyCitation": "plan.d60.0",
      "visualDirection": "Selfie no escritório, sticker de enquete",
      "scenes": [],
      "slides": [],
      "dropped": false
    },
    {
      "id": "55555555-5555-5555-5555-555555555555",
      "localDate": "2026-11-06",
      "platform": "TikTok",
      "format": "TikTokVideo",
      "pillar": "SocialProof",
      "hook": "Cliente resume o resultado em 15s",
      "angle": "Depoimento curto",
      "cta": "Veja o caso completo",
      "strategyProposalId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      "strategyCitation": "plan.d90.0",
      "visualDirection": null,
      "scenes": [
        { "text": "Gancho falado nos 2 primeiros segundos" },
        { "text": "Prova e CTA final" }
      ],
      "slides": [],
      "dropped": false
    }
  ]
}
```

A proposta da plataforma guarda só o JSON fino `{ "schema": "social.idea-pack.v1", "packId": "..." }`. Aprovar essa proposta no estúdio não aprova o pacote e não cria post. O GET do pacote não devolve prompt nem nome de modelo.

### Rotas

| Método | Rota | Permissão |
| :--- | :--- | :--- |
| `POST` | `/api/v1/social/idea-packs:generate` | `social.copilot.generate` |
| `GET` | `/api/v1/social/idea-packs/{id}?workspaceId=` | `social.read` |
| `GET` | `/api/v1/social/idea-packs?workspaceId=&runId=` | `social.read` |
| `GET` | `/api/v1/social/idea-packs?workspaceId=&from=&to=` | `social.read` |

A listagem por intervalo devolve os pacotes cujo `RangeStart`/`RangeEnd` cruzam `from`/`to`, com ideias, status, `createdPostIds` e `failedSlots`. Sem `runId` e sem `from`/`to`, a rota devolve `Social.PostsRangeInvalid`. `GET ?runId=` permanece para acompanhar a corrida. O calendário recarrega o painel com essa listagem ao abrir e ao trocar de workspace.

O POST não exige `agents.runs.write`. O host chama `IAgentRunEnqueueService` depois da permissão social. Status HTTP do generate: `200` + `runId`, igual a `POST /api/v1/agents/runs`. Com broker desligado, o execute pode concluir na mesma requisição e `packId` pode vir preenchido.

#### Entrada (`GenerateIdeaPackRequest`)

```json
{
  "workspaceId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "rangeStart": "2026-11-02",
  "rangeEnd": "2026-11-06",
  "timeZoneId": "America/Sao_Paulo",
  "postsPerWeek": 5
}
```

#### Saída do generate (`Result<IdeaPackGenerationAcceptedDto>`)

```json
{
  "isSuccess": true,
  "value": {
    "runId": "9b2c1d0e-4f5a-6789-abcd-ef0123456789",
    "status": "Queued",
    "attempt": 1,
    "packId": null
  },
  "error": null
}
```

### Erros de borda

| Cenário | HTTP | Código |
| :--- | :---: | :--- |
| Flag `agents.social.ideation` ou `agents.studio` desligada | **403** | `Agents.AgentDisabled` |
| Sem estratégia vigente | **422** | `Social.StrategyRequired` |
| Sem handoff `Current` de `SocialIdeation` | **409** | `Agents.HandoffStale` |
| Sem Brand Voice | **404** | `Social.BrandVoiceNotFound` |
| Pacote ou corrida sem pacote | **404** | `Social.IdeaPackNotFound` |
| Gate recusou depois da correção única | corrida `Failed` | `Social.IdeaPackInvalid` |
| Sem permissão | **403** | `Auth.Forbidden` |

Testes: `ContentIdeaTests`, `ContentIdeaPackGateTests`, `ContentIdeaPackTests`, `ExecuteSocialIdeationCommandTests`, `HttpSocialIdeationAgentTests`, `SocialIdeaPackEndpointTests`, round-trip em `SocialPublishingRepositoryTests`. ADR: [0059](../adr/0059-content-ideation-from-strategy.md).

---

## 7.6 Aprovação e materialização do pacote de ideias (roadmap 02, fase 3)

A agência revisa o pacote `Proposed` ou `ChangesRequested`, envia ao portal e o cliente decide o pacote inteiro. Aprovação materializa `OrganicPost` em `Draft` com legenda. A mídia continua vazia até a geração no post aprovado. A UI Blazor do painel, do portal e da geração está na seção 11.5. Decisão: [ADR 0065](../adr/0065-idea-pack-approval-and-materialization.md).

### Estados do pacote

```text
Proposed --submit--> PendingApproval --approve--> Approved --materialize--> OrganicPost Draft
ChangesRequested --submit--> PendingApproval
PendingApproval --reject + comentário--> Rejected
PendingApproval --request changes + comentário--> ChangesRequested
Proposed / ChangesRequested --revise / drop--> o mesmo status
```

Transição ilegal devolve `Social.InvalidTransition` (HTTP 409). Recusa e pedido de ajuste exigem comentário (`Social.ApprovalCommentRequired`). Recusa ou ajuste não criam `OrganicPost`.

### O que é editável antes do envio

Enquanto o pacote está `Proposed` ou `ChangesRequested`, a agência pode alterar gancho, ângulo, CTA, roteiro, slides e direção visual. Data, rede, formato, pilar e citação da estratégia ficam fixos. Drop marca `Dropped` e revalida o gate nas ideias restantes. Se o pacote ficar ilegal (quota de pilar, `Sale` adjacente, teto semanal ou termo proibido), a operação devolve `Social.IdeaPackInvalid` e o estado anterior permanece. Pacote `Approved` não se edita.

### Envio ao cliente

`POST /api/v1/social/idea-packs/{id}:submit?workspaceId=` leva `Proposed` ou `ChangesRequested` a `PendingApproval`. Pacote só com ideias dropadas não envia (`Social.IdeaPackInvalid`). O token segue o ADR 0047: persistido só como hash SHA-256, escopo do workspace, expiração obrigatória (14 dias). Sem link ativo, o submit cria um `ApprovalLink` e devolve o token em claro uma única vez. Com link ativo, o pacote transiciona e o token **não** é rotacionado, para não invalidar o portal de posts.

#### Saída do submit (`Result<IdeaPackSubmittedDto>`)

Sem link ativo:

```json
{
  "isSuccess": true,
  "value": {
    "packId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "status": "PendingApproval",
    "plainToken": "xY9k…",
    "expiresAtUtc": "2026-11-16T12:00:00Z",
    "relativePath": "/approve/xY9k…"
  },
  "error": null
}
```

Com link ativo, `plainToken`, `expiresAtUtc` e `relativePath` vêm `null`.

### Payload público

`GET /api/v1/public/social/approvals/{token}` inclui `ideaPacks` com ideias não dropadas: gancho, ângulo, CTA, formato, rede, data, roteiro e slides. Sem custo, nome de modelo, margem, prompt ou `runId` interno de cota. Token inválido, expirado ou revogado devolve 404 homogêneo `Social.ApprovalTokenInvalid`. O tenant é resolvido pelo host antes de abrir o banco.

```json
{
  "ideaPacks": [
    {
      "id": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
      "rangeStart": "2026-11-02",
      "rangeEnd": "2026-11-06",
      "ideas": [
        {
          "id": "11111111-1111-1111-1111-111111111111",
          "localDate": "2026-11-02",
          "platform": "Instagram",
          "format": "FeedImage",
          "pillar": "Authority",
          "hook": "O erro que esvazia o funil",
          "angle": "Diagnóstico em 3 passos",
          "cta": "Salve este post",
          "visualDirection": "Produto em fundo claro, texto curto no terço superior",
          "scenes": [],
          "slides": []
        }
      ]
    }
  ]
}
```

### Decisão

O pacote inteiro é aprovado, recusado ou devolvido. O cliente não aprova ideia a ideia. As rotas anônima e autenticada chamam o mesmo `DecideIdeaPackCommand`.

- Portal: `POST /api/v1/public/social/approvals/{token}/idea-packs/{packId}/decisions` com `{ "decision": "Approve" | "Reject" | "RequestChanges", "comment": "..." }`.
- Agência: `POST /api/v1/social/idea-packs/{id}:approve|:reject|:request-changes?workspaceId=`. Recusa e ajuste exigem `{ "comment": "..." }`.

`Workspace.ClientOrganicApprovalRequired` nasce `true`. Com portal obrigatório, só a rota anônima decide (`Auth.Forbidden` na rota autenticada). Com portal dispensado, a agência decide com `social.approval.decide`. A flag se altera em `PATCH /api/v1/workspaces/{id}/client-organic-approval`.

Aprovar leva o pacote a `Approved`. O domínio não materializa nessa transição. O host, em seguida, abre handoff de mídia e chama `MaterializeIdeaPackCommand`. Recusar ou pedir ajuste não deixa post órfão.

### Handoff de mídia

Depois de `Approved`, o host envia `OpenIdeaPackMediaHandoffsCommand` ao módulo Agents. Origem `SocialIdeation`, `sourceProposalId` = proposta da corrida do pacote. Destino `ImageGeneration` se houver `FeedImage`, `FeedCarousel` ou `StoryImage` não dropada; `VideoGeneration` se houver `Reel`, `TikTokVideo` ou `StoryVideo` não dropada. O handoff não enfileira `AgentRun`, não chama provedor e não marca `Stale` os handoffs da estratégia. `POST /api/v1/agents/runs` continua sem aceitar esses kinds (fases 4 e 5). Se o handoff falhar depois do `Approved`, a aprovação permanece e o host retenta de forma idempotente.

### Materialização

Só pacote `Approved`. Cada ideia não dropada vira `OrganicPost` editorial em `Draft`, horário local 10:00, conexão ativa da rede ou `Guid.Empty`, mídia vazia, `IdeaId` preenchido. Segunda chamada não duplica: índice único filtrado `IX_OrganicPosts_IdeaId`. O brief de `GenerateSlotCopyCommand` ganha gancho, CTA, roteiro/slides e direção visual da ideia. O plano editorial atual continua chamando o comando sem esses campos. Falha de cópia entra em `failedSlots`; posts já criados permanecem. `CommitAsync` ocorre por ideia. Snapshot em `social.ContentIdeaPackMaterializations`. Retry autenticado: `POST /api/v1/social/idea-packs/{id}:materialize?workspaceId=` (`social.copilot.generate`). O `GET` autenticado do pacote pode incluir `createdPostIds` e `failedSlots`.

Depois da materialização, o host chama `AcceptMaterializedIdeaCommand` por post (`CommitAsync` por post). O aceite leva o rascunho a `Approved` sem novo token de cliente. Retry de `POST .../idea-packs/{id}:materialize` também aceita os posts criados.

`:schedule` e a publicação seguem exigindo mídia válida. Story continua `Social.PublishFormatUnsupported`. Sem estratégia vigente, o calendário e o planner atuais continuam iguais.

#### Saída da materialização (`Result<MaterializedIdeaPackDto>`)

```json
{
  "isSuccess": true,
  "value": {
    "packId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "createdPostIds": ["aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"],
    "failedIdeas": []
  },
  "error": null
}
```

### Rotas

| Método | Rota | Permissão |
| :--- | :--- | :--- |
| `POST` | `/api/v1/social/idea-packs/{id}/ideas/{ideaId}:revise?workspaceId=` | `social.copilot.generate` |
| `POST` | `/api/v1/social/idea-packs/{id}/ideas/{ideaId}:drop?workspaceId=` | `social.copilot.generate` |
| `POST` | `/api/v1/social/idea-packs/{id}:submit?workspaceId=` | `social.copilot.generate` |
| `POST` | `/api/v1/social/idea-packs/{id}:approve?workspaceId=` | `social.approval.decide` |
| `POST` | `/api/v1/social/idea-packs/{id}:reject?workspaceId=` | `social.approval.decide` |
| `POST` | `/api/v1/social/idea-packs/{id}:request-changes?workspaceId=` | `social.approval.decide` |
| `POST` | `/api/v1/social/idea-packs/{id}:materialize?workspaceId=` | `social.copilot.generate` |
| `GET` | `/api/v1/public/social/approvals/{token}` | anônimo |
| `POST` | `/api/v1/public/social/approvals/{token}/idea-packs/{packId}/decisions` | anônimo |
| `PATCH` | `/api/v1/workspaces/{id}/client-organic-approval` | `ManageWorkspaces` |

### Erros de borda

| Cenário | HTTP | Código |
| :--- | :---: | :--- |
| Pacote inexistente | **404** | `Social.IdeaPackNotFound` |
| Transição ilegal ou edição de `Approved` | **409** | `Social.InvalidTransition` |
| Gate recusou revisão ou drop | **422** | `Social.IdeaPackInvalid` |
| Recusa ou ajuste sem comentário | **422** | `Social.ApprovalCommentRequired` |
| Agência decide com portal obrigatório | **403** | `Auth.Forbidden` |
| Token público inválido | **404** | `Social.ApprovalTokenInvalid` |
| Sem permissão | **403** | `Auth.Forbidden` |

Testes: `ContentIdeaPackTests`, `ContentIdeaTests`, `IdeaPackApprovalCommandTests`, `OpenIdeaPackMediaHandoffsCommandTests`, `SetWorkspaceClientOrganicApprovalCommandTests`, `SocialIdeaPackEndpointTests`, `PublicApprovalEndpointTests`, round-trip em `SocialPublishingRepositoryTests`.

---

## 8. HTTP — aprovação interna e reagendamento (Subfase 4.1)

Todas as rotas exigem JWT tenant, header `X-Tenant-Id`, permissão **`social.copilot.generate`** e query **`workspaceId`**. Corpo vazio em submit, approve e reject.

### `POST /api/v1/social/posts/{id}:submit`

Transição `Draft` → `PendingApproval`.

### `POST /api/v1/social/posts/{id}:approve`

Transição `PendingApproval` → `Approved` (não abre job outbox; use `:schedule` em seguida).

### `POST /api/v1/social/posts/{id}:generate-image`

Gera imagem para post já **`Approved`**. Permissão **`social.copilot.generate`**. O brief é montado no servidor (Brand Voice + legenda sem hashtags). Post com `IdeaId` usa a direção visual da ideia; `direction` HTTP livre permanece só no `FeedImage` legado sem ideia. Hashtags ficam fora do prompt.

Duas chaves de liga: o `FeedImage` legado obedece à configuração **`SocialImageAi`**. Carrossel e Story estático obedecem `agents.studio` + `agents.social.image`. Flag de imagem desligada não desliga o feed já entregue.

**`FeedImage` legado.** Com **`Messaging:Enabled=true`**, o POST retorna **`Result<UserInitiatedJobDto>`** em `200` com `status: Accepted` e a execução ocorre no consumidor `social.post-image-generate.v1`. Status: `GET /api/v1/workspaces/{workspaceId}/jobs/{jobId}`. Com mensageria desligada, a resposta síncrona é `Result<OrganicPostDto>`.

**`FeedCarousel` e `StoryImage`.** O host abre uma corrida `ImageGeneration` (`InputHash` = `postId` em formato `N`; nova geração após sucesso usa sufixo `r{n}`). A resposta é `Result<PostImageGenerationAcceptedDto>` com `runId`. Acompanhar em `GET /api/v1/agents/runs/{runId}?workspaceId=`. `POST /api/v1/agents/runs` continua recusando `ImageGeneration` solto.

```json
{
  "direction": "Foco em produto com fundo minimalista"
}
```

| Campo | Regra |
| :--- | :--- |
| `direction` | Opcional; até **500** caracteres → `Social.ImageGenerationDirectionTooLong`. Ignorado quando o post tem `IdeaId`. |

Aceite de carrossel/Story:

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "runId": "9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d",
    "status": "Queued",
    "attempt": 1,
    "postId": "7c9e6679-7425-40de-944b-e07fc1f90ae7"
  }
}
```

Configuração: seção **`SocialImageAi`** / variáveis `SOCIAL_IMAGE_AI_*` (ADR 0051, ADR 0018). Modelo padrão `gemini-nano-banana-2.1`, resolução `1K`. O adaptador envia `aspect_ratio` `4:5` (Instagram feed/carrossel), `1:1` (Facebook feed/carrossel) ou `9:16` (Story). Se o provedor recusar `9:16`, a falha é `Social.ImageGenerationFailed`.

O adaptador `HttpGeminiImageGenerator` lê a imagem na resposta REST da **Interactions API** em `steps[].content[]` com `type: image` e `data` (base64), típico de `model_output` com `status: completed`. O atalho `output_image` existe no SDK oficial, mas **não** vem no JSON HTTP; quando há vários blocos, usa-se a **última** imagem em `model_output`. Modelos com thinking podem expor rascunhos em `steps[].summary[]` — fallback opcional. Falha de parse gera log com `status` e tipos de step/content (sem payload sensível) e retorna `Social.ImageGenerationFailed`.

O PNG retornado pelo modelo é **recortado e redimensionado** no servidor para **1080×1350** (Instagram), **1080×1080** (Facebook) ou **1080×1920** (Story) antes de `ReplaceGeneratedImage` ou `ReplaceGeneratedCarousel`. Carrossel gera um arquivo por slide, grava checkpoint `postId + slideIndex` e só troca a coleção quando o conjunto completo existe. Falha no slide k preserva os objetos já gravados e o checkpoint; o retry não regenera slide pronto. Cota: uma imagem por slide. A prévia no calendário usa `publicUrl` quando `ObjectStorage:PublicBaseUrl` e `ObjectStorage:PublishUrlSigningKey` estão configurados; sem URL pública, o WebApp lê `GET /api/v1/social/posts/{id}/media/{assetId}` e serve bytes via ticket curto `GET /social/media-preview/{ticket}` (evita data URLs grandes no circuito Blazor Server). Com `ObjectStorage:Provider=Local`, montar volume em `SocialPublishing__Media__LocalRoot` (`/app/data/social-media`) — destino em disco **ou** origem da cópia para MinIO ([Fase 5 em object-storage.md](object-storage.md)). Modo MinIO nas réplicas de produção: só depois do runbook de cópia; overlay: `docker compose -f docker-compose.yml -f docker-compose.minio.yml up`.

| Código | HTTP | Quando |
| :--- | :--- | :--- |
| `Social.ImageGenerationFormatUnsupported` | 422 | Formato de vídeo |
| `Social.InvalidTransition` | 422 | `FeedImage` legado fora de `Approved` |
| `Social.IdeaNotApproved` | 409 | Post materializado em `Draft` ou pacote que não está `Approved` |
| `Social.CarouselSlideCountInvalid` | 422 | Carrossel sem 2–10 slides na ideia |
| `Social.BrandVoiceNotFound` | 404 | Workspace sem DNA de marca |
| `Social.ImageAiConfigurationMissing` | 422 | `SocialImageAi` incompleto |
| `Social.ImageGenerationFailed` | 400 | Falha de rede ou resposta inválida do Gemini |
| `Agents.AgentDisabled` | 403 | `agents.studio` ou `agents.social.image` desligada |
| `Agents.QuotaExceeded` | 409 | Teto mensal de imagens estourado |

A imagem gerada pode incluir marca d'água **SynthID** (política Google). Story estático não dispara `PublicationJob`.

### `POST /api/v1/social/posts/{id}:generate-video`

Gera MP4 para post já **`Approved`** de `Reel`, `TikTokVideo` ou `StoryVideo`. Permissão **`social.copilot.generate`**. O brief é montado no servidor (cenas do roteiro, CTA, Brand Voice e legenda sem hashtags). Sem prompt livre. Flags `agents.studio` + `agents.social.video`. O host abre uma corrida `VideoGeneration` (`InputHash` = `postId` em formato `N`; nova geração após sucesso usa sufixo `r{n}`) e devolve `Result<PostVideoGenerationAcceptedDto>` com `runId`. Acompanhar em `GET /api/v1/agents/runs/{runId}?workspaceId=`. `POST /api/v1/agents/runs` continua recusando `VideoGeneration` solto.

O adaptador `HttpGeminiOmniVideoGenerator` chama a Interactions API com `gemini-omni-1.2-flash`, `aspect_ratio` `9:16`, `duration` `15s` e `resolution` `1080p`. Arquivo acima de 4 MB usa `delivery=uri`, poll até `ACTIVE` e download dos bytes. Configuração: seção **`SocialVideoAi`** / variáveis `SOCIAL_VIDEO_AI_*` ([ADR 0060](../adr/0060-organic-video-generation.md)).

Fluxo do consumidor: gera → put durable `organic-media/durable/{tenant}/{workspace}/{asset}` → sonda `IMediaProbe` → `ReplaceGeneratedVideo`. Falha de put não altera o post. Falha de sonda apaga o objeto. Duração gerada: 1–15 s. Upload manual de MP4 continua exigindo só duração positiva.

Legenda queimada: **não suportada pelo adaptador Gemini Omni**. O MP4 sai sem texto queimado; a legenda do post continua no caption da rede. Sem flag `agents.social.video.captions`.

Aceite:

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "runId": "9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d",
    "status": "Queued",
    "attempt": 1,
    "postId": "7c9e6679-7425-40de-944b-e07fc1f90ae7"
  }
}
```

| Código | HTTP | Quando |
| :--- | :--- | :--- |
| `Social.VideoGenerationFormatUnsupported` | 422 | Formato de imagem |
| `Social.IdeaNotApproved` | 409 | Post materializado em `Draft` ou pacote que não está `Approved` |
| `Social.VideoDurationInvalid` | 422 | Duração sondada fora de 1–15 s |
| `Social.MediaAspectInvalid` | 422 | Proporção diferente de 9:16 |
| `Social.VideoAiConfigurationMissing` | 422 | `SocialVideoAi` incompleto |
| `Social.VideoGenerationFailed` | 400 | Falha do provedor ou sonda ilegível após delete |
| `Social.VideoProviderTransient` | 400 | 429/5xx; a corrida permanece para retry |
| `Agents.AgentDisabled` | 403 | `agents.studio` ou `agents.social.video` desligada |
| `Agents.QuotaExceeded` | 409 | Teto mensal de segundos de vídeo estourado |
| `Storage.WriteFailed` | 400 | Put durable falhou; o post não muda |

Cota: reserva 15 `VideoSeconds` na entrada; sucesso liquida a duração real sondada (arredondada para cima).

### `POST /api/v1/social/posts/{id}:schedule`

Transição `Approved` → `Scheduled` e criação de `PublicationJob` em `Pending` com chave `{postId:D}:{scheduledAtUtc:O}` no mesmo `CommitAsync` do post.

`StoryImage` e `StoryVideo` não entram nesse fluxo: a resposta é **422** com `Social.PublishFormatUnsupported`, o post permanece `Approved` e nenhum job é aberto. Os formatos `FeedImage`, `FeedCarousel`, `Reel` e `TikTokVideo` continuam criando job.

### `POST /api/v1/social/posts/{id}:reject`

Transição `PendingApproval` → `Rejected`.

### `POST /api/v1/social/posts/{id}:reschedule`

Corpo:

```json
{
  "scheduledAtUtc": "2026-07-01T14:00:00Z"
}
```

Resposta de sucesso (`Result<OrganicPostDto>`):

```json
{
  "isSuccess": true,
  "value": {
    "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "connectionId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
    "platform": "Instagram",
    "format": "FeedImage",
    "pillar": "Authority",
    "caption": "Legenda",
    "scheduledAtUtc": "2026-07-01T14:00:00Z",
    "status": "Draft",
    "clientApprovalComment": null
  }
}
```

`clientApprovalComment` contém o **último** comentário gravado quando o cliente solicita alterações no portal público (`RequestChanges`); ausente ou nunca solicitado → `null`. Não é limpo automaticamente em transições posteriores (permanece visível para revisão na agência).

| Cenário | HTTP | Código |
| :--- | :---: | :--- |
| Post de outro workspace ou inexistente | **404** | `Social.PostNotFound` |
| Transição ilegal (ex.: approve em `Draft`) | **409** | `Social.InvalidTransition` |
| Reagendar em `Publishing` / `Published` / `Cancelled` | **409** | `Social.SlotNotReschedulable` |
| `Scheduled` com horário no passado | **422** | `Social.ScheduleInThePast` |
| `scheduledAtUtc` sem kind UTC | **422** | `Social.ScheduleInstantNotUtc` |
| `:schedule` de `StoryImage` ou `StoryVideo` | **422** | `Social.PublishFormatUnsupported` |

---

## 9. Outbox de publicação (Subfase 4.2)

### Ciclo de vida do `PublicationJob`

| Status | Significado |
| :--- | :--- |
| `Pending` | Aguardando horário ou claim do worker. |
| `InProgress` | Reivindicado por um worker (claim otimista). |
| `RetryScheduled` | Retentativa após rate limit ou falha recuperável; aguarda `NextAttemptAtUtc`. |
| `Succeeded` | Publicação concluída. |
| `DeadLetter` | Falha definitiva após teto de tentativas (`OrganicPublishOptions.MaxAttempts`). |
| `Cancelled` | Slot substituído por reagendamento. |

Chave de idempotência (índice único): `{postId:D}:{scheduledAtUtc:O}` em UTC, cultura invariante.

Reagendamento de post `Scheduled`: cancela job ativo (`Pending` / `RetryScheduled`), persiste revisão do post e abre novo job com chave nova no mesmo `CommitAsync`. Job `InProgress` bloqueia reagendamento → `Social.PublicationJobInProgress`.

Claim (`IPublicationJobRepository.TryClaimAsync`): aceita apenas `Pending` ou `RetryScheduled`; marca `InProgress` e persiste com `RowVersion`. Segundo claim concorrente recebe `null`.

### Exemplo — job após `:schedule`

```json
{
  "id": "8b1e2f3a-4c5d-6e7f-8091-a2b3c4d5e6f7",
  "postId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "scheduledAtUtc": "2026-07-01T14:00:00.0000000Z",
  "idempotencyKey": "3fa85f64-5717-4562-b3fc-2c963f66afa6:2026-07-01T14:00:00.0000000Z",
  "status": "Pending",
  "attemptCount": 0,
  "nextAttemptAtUtc": null,
  "createdAtUtc": "2026-06-15T12:00:00.0000000Z"
}
```

### Casos de borda (outbox)

| Cenário | Comportamento |
| :--- | :--- |
| Segundo insert mesma chave | `Social.PublicationJobAlreadyExists`; uma linha no banco. |
| Dois `TryClaimAsync` concorrentes | Um job `InProgress`; o outro `null`. |
| Claim em `Succeeded` / `Cancelled` / `DeadLetter` | `null`, sem alteração. |
| Reagendar com job `InProgress` | **409** `Social.PublicationJobInProgress`; sem `CommitAsync`. |

### Worker de disparo (Subfase 4.4)

Sem rota HTTP. O host registra `SocialPublishingDispatchWorker` com `SocialPublishing:Dispatch:Enabled` **false** por padrão e `IntervalSeconds` (mínimo 5).

Fluxo por tenant (`Active` / `Trial`):

1. Kill switch `killswitch.social-publishing.dispatch` armado → ciclo encerra sem despacho.
2. `ListDueAsync(utcNow)` → `Pending` com `scheduledAtUtc <= now` ou `RetryScheduled` com `nextAttemptAtUtc <= now`.
3. `TryClaimAsync` → `InProgress`; post deve estar `Scheduled`.
4. `MarkPublishing` → adaptador `PublishAsync` (token decifrado, URLs via `IOrganicMediaPublicUrlResolver` + `ObjectStorage:PublicBaseUrl`).
5. Sucesso → `MarkPublished(externalId)`, job `Succeeded`, `CommitAsync`.
6. `Social.PublishRateLimited` / `Social.PublishFailed` → se restam tentativas, `RetryScheduled` e post `Scheduled`; senão `DeadLetter` e post `Failed`.
7. `NextAttemptAtUtc` = `utcNow + max(OrganicPublishRateLimitPolicy, PublishRateLimitedError.RetryAfter)`.

| Código | Efeito no worker |
| :--- | :--- |
| `Social.PublishRateLimited` | Retentativa com backoff + `Retry-After` quando presente |
| `Social.PublishFailed` | Mesma régua de retentativa, sem `Retry-After` |
| Teto de tentativas | `DeadLetter` + post `Failed`; adaptador não é chamado |
| Cancelamento do host durante publicação | Reclaim por `InProgressTimeoutSeconds` devolve a `RetryScheduled`; exceção inesperada no consumidor pode manter `InProgress` até o próximo ciclo |

#### Fase 7 — mensageria (`Messaging__Enabled=true`)

`PublicationJob` permanece a fonte da verdade do horário e da idempotência. O worker **não** chama o adaptador: para cada job devido, `IOrganicSlotForwarder` grava `InProgress` com `ClaimedAtUtc` e uma linha `messaging.IntegrationOutboxMessages` (`social.publish-organic-slot.v1`) no mesmo commit do contexto social (tabela `messaging` mapeada com `ExcludeFromMigrations`). O `OutboxDispatchWorker` publica no RabbitMQ; o consumidor restaura o tenant, checa inbox e kill switch, e envia `DispatchDuePublicationsCommand` com `PublicationJobId` e o token de claim.

`Messaging__Enabled=false`: fluxo da Subfase 4.4 inalterado (`DispatchDuePublicationsCommand` em lote no worker). Em ambos os modos, `IOrganicPublicationClaimReclaimer` executa antes do disparo/encaminhamento.

---

## 10. Adaptadores de publicação (Subfase 4.3)

Publicação orgânica na borda HTTP: `IOrganicPlatformAdapter.PublishAsync` recebe token **já decifrado** e URLs HTTPS de mídia (`OrganicPublishRequest`). O adaptador não abre cofre, não lê `IOrganicMediaStore` e não loga o token. Meta envia `access_token` no corpo `application/x-www-form-urlencoded`; TikTok usa `Authorization: Bearer`.

### Formato → adaptador → operação de rede

| Formato | Adaptador | Sequência (Graph `MetaOrganicOAuthOptions.GraphApiVersion` ou TikTok Content Posting) |
| :--- | :--- | :--- |
| `FeedImage` | `MetaFacebookPageOrganicAdapter` | `POST /{page-id}/photos` (`url`, `caption`, `published=true`) |
| `FeedCarousel` | `MetaInstagramOrganicAdapter` | `POST /{ig-user-id}/media` por item (`is_carousel_item=true`) → container `media_type=CAROUSEL` + `children` → `POST .../media_publish` |
| `Reel` | `MetaInstagramOrganicAdapter` | `POST /media` (`media_type=REELS`, `video_url`) → `GET /{container-id}?fields=status_code` (exige `FINISHED`) → `media_publish` |
| `TikTokVideo` | `TikTokContentPostingAdapter` | `POST .../video/init/` (`PULL_FROM_URL`) → `POST .../status/fetch/` (`PUBLISH_COMPLETE`) |
| `StoryImage`, `StoryVideo` | nenhum nesta versão | Sem chamada HTTP; `Social.PublishFormatUnsupported`. O worker não publica Story. |

### Gera arquivo versus publica sozinho (roadmap 02, fase 5)

| Formato | Gera arquivo nesta versão | Publica sozinho |
| :--- | :--- | :--- |
| `FeedImage` | sim (`:generate-image`) | sim |
| `FeedCarousel` | sim (`:generate-image`) | sim |
| `StoryImage` | sim (`:generate-image`) | não (`Social.PublishFormatUnsupported`) |
| `Reel` | sim (`:generate-video`) | sim, com MP4 válido |
| `TikTokVideo` | sim (`:generate-video`) | sim, com MP4 válido |
| `StoryVideo` | sim (`:generate-video`) | não (`Social.PublishFormatUnsupported`) |

`OrganicPublishOptions` (`SocialPublishing:Publish`): `MaxAttempts` (3), `BaseDelayMs` (500), `MaxDelayMs` (10_000), `TikTokPrivacyLevel` (`PUBLIC_TO_EVERYONE`).

Backoff puro no domínio: `OrganicPublishRateLimitPolicy.CalculateDelayMs(attempt, jitterMs)` = `min(2^attempt × BaseDelayMs + jitter, MaxDelayMs)`. O worker (4.4) aplica o atraso e combina com `PublishRateLimitedError.RetryAfter`.

### Payload de entrada (escopo do handler 4.4)

```json
{
  "accessToken": "<decifrado no handler, nunca persistido>",
  "externalAccountId": "page-or-ig-or-open-id",
  "format": "FeedCarousel",
  "caption": "Legenda final",
  "media": [
    { "sourceUrl": "https://cdn.agencia/obj.jpg", "sortOrder": 0 }
  ]
}
```

### Resposta de sucesso (`Result<OrganicPublishReceipt>`)

```json
{
  "isSuccess": true,
  "value": {
    "externalId": "17841400000000000"
  }
}
```

### Erros de borda (publicação)

| Cenário | Código | Observação |
| :--- | :--- | :--- |
| HTTP 429 com `Retry-After` | `Social.PublishRateLimited` | `PublishRateLimitedError.RetryAfter` preenchido quando o header existir |
| HTTP 429 sem header | `Social.PublishRateLimited` | `RetryAfter` nulo; worker usa política pura |
| Erro funcional / 4xx–5xx Meta ou TikTok | `Social.PublishFailed` | Sem exceção propagada ao handler |
| Reel com container não `FINISHED` na primeira leitura | `Social.PublishFailed` | Retentativa fica a cargo do worker |
| Formato fora do adaptador (ex.: Reel na Page) | `Social.PublishFormatUnsupported` | Nenhuma chamada HTTP |
| `StoryImage` ou `StoryVideo` | `Social.PublishFormatUnsupported` | Nenhuma chamada HTTP; `:schedule` já recusa antes de abrir job |

---

## 11. Frontend Blazor — conexões orgânicas (Subfase 5.1)

O **`WebApp`** consome **somente** a Web API via **`ISocialPublishingClient`** / **`SocialPublishingClient`** (`AddHttpClient` em `Program.cs`). É **proibido** injetar `DbContext`, repositórios, ICommandBus ou referenciar `SocialPublishing.Infrastructure`.

### Rotas e componentes

| Rota Blazor | Layout | Componente |
| :--- | :--- | :--- |
| `/social/connections` | `TenantMainLayout` (white-label via `TenantStateProvider`) | `SocialConnectionsPage` + `SocialConnectionsPanel` |

Peças atômicas: **`OrganicConnectionStatusBadge`** em `Components/Shared/Components/`. Navegação lateral: item **Redes orgânicas** (`TenantSidebar`).

### Cliente HTTP

Toda requisição autenticada envia **`Authorization: Bearer`** (sessão do tenant) e **`X-Tenant-Id`** (estado do inquilino), alinhado aos demais clientes do `WebApp`.

| Método | API |
| :--- | :--- |
| `ListConnectionsAsync` | `GET /api/v1/social/connections?workspaceId=` |
| `StartAuthorizationAsync` | `POST /api/v1/social/connections/authorize` |
| `CompleteAuthorizationAsync` | `POST /api/v1/social/connections/callback` |
| `RevokeConnectionAsync` | `DELETE /api/v1/social/connections/{id}?workspaceId=` |

Falhas de rede retornam `Result.Failure` com código `Social.NetworkError` (sem exceção de fluxo na UI). O `RedirectUri` do OAuth é a própria URL canônica de `/social/connections` (mesmo padrão de `/integrations` para mídia paga).

Testes: **`SocialPublishingClientTests`**, **`SocialConnectionsPanelTests`** (bUnit) em `tests/UnitTests/Frontend/`.

---

## 11.1 Frontend Blazor — calendário orgânico (Subfase 5.2)

Grade mensal e semanal com **clique para detalhe**, **aprovação interna no diálogo** (posts em **`Draft`** ou **`PendingApproval`**) e **reagendamento por arrastar e soltar**. Mutações via **`ISocialPublishingClient`**: **`SubmitForApprovalAsync`**, **`ApprovePostAsync`** e **`RescheduleAsync`**. O script `wwwroot/js/socialCalendar.js` só preenche `dataTransfer` no `dragstart` síncrono do navegador; não contém regra de negócio.

### Rotas e componentes

| Rota Blazor | Layout | Componente |
| :--- | :--- | :--- |
| `/social/calendar` | `TenantMainLayout` | `SocialCalendarPage` + `IdeaPackPanel` + `SocialCalendarGrid` + `OrganicPostDetailDialog` |

Peças atômicas: **`OrganicPostStatusBadge`**, **`ContentPillarChip`**. Navegação lateral: **Calendário orgânico** (`TenantSidebar`).

A grade e os cards usam os tokens escuros do **`tenant-app-shell`** (`--tenant-surface`, `--tenant-surface-elevated`, `--tenant-text`, `--tenant-copy`, `--tenant-muted`, `--tenant-border`) em `wwwroot/app.css`, alinhados a `tenant-workspace.css`, para contraste legível no layout autenticado.

### Modos da grade

| Modo | Comportamento |
| :--- | :--- |
| **Month** | Mês civil da data âncora; semana começa na **segunda-feira**; células de preenchimento do mês anterior e seguinte. |
| **Week** | Sete colunas da semana que contém a data âncora (segunda a domingo). |

Cada post é posicionado no dia civil obtido ao converter **`ScheduledAtUtc`** com o fuso IANA informado (padrão da página: **`America/Sao_Paulo`**). O **`WorkspaceDto`** ainda **não** expõe fuso; a UI usa constante até persistência no módulo Tenants.

### Contrato de clique (detalhe e aprovação interna)

1. **Clique**, **Enter** ou **Espaço** no card abre **`OrganicPostDetailDialog`** com legenda integral, status, pilar, rede, formato e horário local (`data-testid` prefixo `organic-post-detail-*`).
2. A legenda passa por **`OrganicPostCaptionDisplay`**: sequências literais `\n` vindas da IA viram quebras reais (`white-space: pre-wrap`); linha(s) final(is) só com hashtags viram chips (`organic-post-detail-hashtag`), com **deduplicação na exibição** (a legenda persistida não é alterada). O diálogo limita altura (`max-height` ~92vh) com rolagem no corpo; a arte gerada (1080×1350) fica no palco **`organic-post-detail-image-frame`** (`data-testid="organic-post-detail-image-frame"`), com `object-fit: contain` e altura máxima para não estourar a viewport. Com prévia carregada, o botão **Baixar imagem** (`data-testid="organic-post-detail-download-image"`) aparece abaixo do palco; no clique chama **`GET /api/v1/social/posts/{id}/media/{assetId}`** (primeira mídia do post) e o helper `fileDownload.downloadBase64` (`wwwroot/js/file-download.js`) grava no navegador como `post-{postId}.{ext}` (`png`, `jpg`, `webp`, etc. derivados do MIME), independentemente da prévia usar `PublicUrl` ou ticket `/social/media-preview/{ticket}`. Status e pilar usam rótulos **Status** / **Pilar** com selos maiores no topo; metadados em blocos (Rede, Formato, Agendado para). Quando `clientApprovalComment` não é vazio, o diálogo exibe a seção **Alteração solicitada pelo cliente** (`data-testid="organic-post-detail-client-change"`) abaixo da legenda — mesmo critério vale para posts já fora de `ChangesRequested` enquanto o comentário persistir no agregado.
3. Fechar: botão **Fechar**, backdrop ou **Escape** (`OnClose` limpa o post selecionado na grade).
4. A listagem inicial vem de **`ListPostsAsync`**. Em **`Draft`** ou **`ChangesRequested`**, o diálogo exibe editor de legenda (`organic-post-detail-caption-editor`) e **Salvar legenda** (`organic-post-detail-save-caption`) via **`ReviseCaptionAsync`** (`POST ...:revise-caption`). No rodapé: **Enviar para aprovação** (`organic-post-detail-submit-for-approval`) nesses status; **Aprovar** (`organic-post-detail-approve`) somente em **`PendingApproval`**.
5. **`Draft`** ou **`ChangesRequested`**: **`SubmitForApprovalAsync`** (`POST ...:submit`) move o post para **`PendingApproval`**. Em **`ChangesRequested`**, o comentário do cliente permanece visível até nova decisão no portal.
6. **`PendingApproval`**: **`ApprovePostAsync`** (`POST ...:approve`) termina em **`Approved`**. **`:schedule`** e outbox **não** são acionados por **Aprovar** (use **Agendar publicação** em seguida). O cliente final decide no portal; a agência pode aprovar internamente após revisão.
7. **`Approved`**: botão **Agendar publicação** (`organic-post-detail-schedule`) chama **`SchedulePostAsync`** (`POST ...:schedule`); sucesso move o post para **`Scheduled`** e cria job **`Pending`** na outbox (horário inalterado — reagendar continua por arraste). Story aprovado com mídia mantém o botão; a API devolve `Social.PublishFormatUnsupported` e o diálogo mostra o código estável.
8. Erros de **`Result`** no diálogo (`organic-post-detail-error`) incluem o código estável (`Social.ImageGenerationFailed`, `Social.VideoGenerationFailed`, `Social.IdeaNotApproved`, `Agents.AgentDisabled`, `Social.PublishFormatUnsupported`); o selo na grade atualiza via **`OnPostUpdated`** na **`SocialCalendarGrid`**.
9. Após **arrastar e soltar**, o primeiro clique é suprimido para não abrir o detalhe acidentalmente.
10. **`Approved`** + `FeedImage` / `FeedCarousel` / `StoryImage`: botão **Gerar imagem** no card e no diálogo. **`Approved`** + `Reel` / `TikTokVideo` / `StoryVideo`: botão **Gerar vídeo**. **`Draft`** não mostra geração. O clique no card não abre o detalhe nem inicia arraste. Enquanto o job ou a corrida corre, a UI mostra **Running**. Sem campo de prompt livre.

### Contrato do drop (reagendamento)

1. Cards reagendáveis renderizam **`draggable="true"`** (string literal); demais posts usam **`draggable="false"`** — o binding booleano do Blazor gera `draggable=""`, que o HTML trata como `auto` e impede o gesto.
2. Durante o arraste, **`ShouldRender`** fica falso para o elemento não ser recriado no circuito Blazor Server; `socialCalendar.js` define `dataTransfer` no capture phase.
3. Só posts em **`Draft`**, **`PendingApproval`**, **`Approved`** ou **`Scheduled`** exibem alça de arraste.
4. **`Published`**, **`Publishing`** e **`Cancelled`** não são arrastáveis (`Social.SlotNotReschedulable` no backend se forçado).
5. Soltar em **outro dia civil** (mesmo fuso): calcula novo **`scheduledAtUtc`** preservando **hora e minuto locais** do slot original; chama **`RescheduleAsync`**.
6. Soltar no **mesmo dia**: nenhuma chamada HTTP.
7. **`Result` de falha**: o card volta à célula de origem e a descrição do erro aparece na grade (`data-testid="social-calendar-error"`).
8. Troca de workspace na barra lateral: a página limpa a lista e chama **`ListPostsAsync`** de novo (sem vazar posts de outro cliente).

### Cliente HTTP (calendário)

| Método | API |
| :--- | :--- |
| `ListPostsAsync` | `GET /api/v1/social/posts?workspaceId=&from=&to=` (UTC inclusivo) |
| `SubmitForApprovalAsync` | `POST /api/v1/social/posts/{id}:submit?workspaceId=` (corpo vazio) |
| `ApprovePostAsync` | `POST /api/v1/social/posts/{id}:approve?workspaceId=` (corpo vazio) |
| `SchedulePostAsync` | `POST /api/v1/social/posts/{id}:schedule?workspaceId=` (corpo vazio) |
| `RescheduleAsync` | `POST /api/v1/social/posts/{id}:reschedule?workspaceId=` corpo `{ "scheduledAtUtc": "..." }` |
| `GeneratePostImageAsync` | `POST /api/v1/social/posts/{id}:generate-image?workspaceId=` — envelope síncrono, job `Accepted` ou `runId` |
| `GeneratePostVideoAsync` | `POST /api/v1/social/posts/{id}:generate-video?workspaceId=` — acompanha `runId` |
| `ListIdeaPacksAsync` | `GET /api/v1/social/idea-packs?workspaceId=&from=&to=` |

Permissões: leitura **`social.read`**; reagendamento, aprovação e agendamento interno **`social.copilot.generate`** (Subfase 4.1).

Testes: **`SocialCalendarGridTests`**, **`OrganicPostDetailDialogTests`**, **`IdeaPackPanelTests`**, extensões em **`SocialPublishingClientTests`**.

---

## 11. Portal de aprovação compartilhável (Subfase 5.3)

Link canônico: `https://{dominio-da-agencia}/approve/{token}`. Sem CNAME, a rota relativa continua sendo `/t/{slug}/approve/{token}`, mas o calendário autenticado **exibe e copia** URL absoluta no host do WebApp: `https://{host-do-webapp}/t/{slug}/approve/{token}` (slug `default` ou vazio: `https://{host-do-webapp}/approve/{token}`). Token opaco (32 bytes, Base64Url) persistido **somente** como SHA-256 hex (64 caracteres). Um link ativo por workspace; nova emissão revoga o anterior.

### Erros

| Código | Quando |
| :--- | :--- |
| `Social.ApprovalTokenInvalid` | Token ausente, malformado, expirado ou revogado (mesma resposta HTTP 404 pública). |
| `Social.ApprovalLinkExpirationInvalid` | Expiração ausente ou no passado na emissão autenticada. |
| `Social.ApprovalCommentRequired` | `RequestChanges` sem comentário. |
| `Social.ApprovalPostSelectionRequired` | Decisão sem posts selecionados. |

### `POST /api/v1/social/approval-links` (autenticado)

Permissão: `social.copilot.generate`.

**Entrada**

```json
{
  "workspaceId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "expiresAtUtc": "2026-06-30T23:59:59Z"
}
```

**Sucesso (`200`, token em claro só aqui)**

```json
{
  "isSuccess": true,
  "value": {
    "plainToken": "xY9k…",
    "expiresAtUtc": "2026-06-30T23:59:59Z",
    "relativePath": "/approve/xY9k…"
  }
}
```

### `GET /api/v1/public/social/approvals/{token}` (anônimo)

Tenant resolvido antes do banco (`X-Tenant-Id` slug ou `X-Forwarded-Host`). Handler Social retorna posts; Web API compõe branding.

**Sucesso (`200`)**

```json
{
  "isSuccess": true,
  "value": {
    "posts": [
      {
        "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
        "caption": "Legenda…",
        "platform": "Instagram",
        "format": "FeedImage",
        "pillar": "Authority",
        "scheduledAtUtc": "2026-07-01T13:00:00Z"
      }
    ],
    "primaryColor": "#2563EB",
    "logoUrl": "https://cdn/logo.png",
    "agencyName": "Agência Alfa",
    "ideaPacks": []
  }
}
```

**Indisponível (`404`, mesmo corpo para expirado/inexistente/revogado)**

```json
{
  "isSuccess": false,
  "error": {
    "code": "Social.ApprovalTokenInvalid",
    "description": "O link de aprovação não está disponível."
  }
}
```

### `POST /api/v1/public/social/approvals/{token}/decisions` (anônimo)

```json
{
  "postIds": ["3fa85f64-5717-4562-b3fc-2c963f66afa6"],
  "decision": "Approve",
  "comment": null
}
```

`decision`: `Approve` | `RequestChanges` (comentário obrigatório).

### Blazor

| Rota | Layout | Componente |
| :--- | :--- | :--- |
| `/approve/{token}` | `EmptyLayout` | `PublicApprovalPage` |
| `/t/{slug}/approve/{token}` | `EmptyLayout` | `PublicApprovalPage` |

`PublicApprovalPage` usa tokens do design system (`theme.css` + escopo CSS isolado), branding via `--tenant-primary` / `--ad-primary-brand`, cards com rede, formato, pilar (`ContentPillarChip`), legenda e hashtags (`OrganicPostCaptionDisplay`), horário local **`America/Sao_Paulo`**, estados de carregamento, link indisponível, quadro vazio (`public-approval-empty`) e confirmação pós-decisão. **Solicitar alterações** exige dois passos: primeiro revela o comentário; segundo envia com texto obrigatório.

Quando o GET público devolve `ideaPacks`, o portal lista cada ideia com gancho, ângulo, CTA, formato, rede, data, roteiro e slides. O cliente **não** vê custo, prompt, nome de modelo nem margem. A decisão é do pacote inteiro: **Aprovar pacote**, **Recusar pacote** ou **Pedir ajuste**. Recusa e ajuste exigem comentário. A rota é `POST /api/v1/public/social/approvals/{token}/idea-packs/{packId}/decisions`. Token inválido continua em **Link indisponível** (`Social.ApprovalTokenInvalid`). Posts pendentes do fluxo antigo seguem no mesmo link. O quadro vazio só aparece quando não há posts **e** não há pacotes.

O cliente vê no **post**: legenda, hashtags, rede, formato, pilar e horário. No **pacote**: ideias ainda não materializadas, sem arquivo de mídia.

Calendário autenticado: botão **Link de aprovação** em `/social/calendar` (`CreateApprovalLinkAsync`). Após emissão, a UI renderiza **âncora clicável** (`data-testid="calendar-approval-link-anchor"`) com URL absoluta e ação **Copiar link** (`navigator.clipboard`), alinhada ao fluxo de relatórios compartilhados.

Testes: `CreateApprovalLinkCommandTests`, `PublicApprovalQueryAndCommandTests`, `PublicApprovalEndpointTests`, `PublicApprovalPageTests`, `SocialCalendarGridTests` (href absoluto com slug e CNAME).

---

## 11.5 Frontend Blazor — pacote de ideias e geração (roadmap 02, fase 6)

A agência acompanha pacote, aprovação e geração em `/social/calendar` sem sair da página. Toda leitura e mutação passa por **`ISocialPublishingClient`** e, no portal, por **`IPublicSocialApprovalClient`**. O `WebApp` não injeta `DbContext`, repositório, MassTransit nem SDK de storage.

### Painel do pacote

`IdeaPackPanel` fica acima da grade. **Gerar ideias** abre `GenerateIdeaPackDialog` (intervalo, `postsPerWeek`, fuso `America/Sao_Paulo`). **Gerar cronograma** permanece para o planner. Ao abrir o calendário, `ListIdeaPacksAsync` recarrega os pacotes do intervalo visível. Troca de workspace recarrega posts e pacotes.

| Estado | O que a UI mostra |
| :--- | :--- |
| Corrida em andamento | **Gerando ideias… Running** |
| `Social.StrategyRequired` | Erro visível; calendário e **Gerar cronograma** continuam |
| `Agents.AgentDisabled` | Painel não substitui o planner; **Gerar cronograma** segue |
| `Proposed` / `ChangesRequested` | Ideias agrupadas por formato; `Dropped` fora da lista; edição de gancho e drop |
| `Social.IdeaPackInvalid` | Mantém o gancho anterior |
| Submit com `plainToken` | Link absoluto `/approve/{token}` |
| `PendingApproval` | Espera do cliente; com portal dispensado, ações da agência e comentário obrigatório na recusa/ajuste |
| `Approved` com `failedSlots` | Retry de `:materialize` |
| Lista vazia | Estado vazio; o planner continua disponível |

Sem prompt livre na UI. Polling da corrida: `IAgentsClient.GetAgentRunAsync`.

### Estados do card e do diálogo

| Status / formato | Card | Diálogo |
| :--- | :--- | :--- |
| `Draft` | Sem geração | Sem geração |
| `Approved` + imagem (`FeedImage`, `FeedCarousel`, `StoryImage`) | **Gerar imagem** | **Gerar imagem** / **Gerar outra imagem** |
| `Approved` + vídeo (`Reel`, `TikTokVideo`, `StoryVideo`) | **Gerar vídeo** | **Gerar vídeo** / **Gerar outro vídeo** |
| Geração em curso | **Running** no card | **Running** no diálogo |
| Falha | Código estável na grade | Código estável em `organic-post-detail-error` |
| Carrossel com mídia | — | Lista os slides |
| Vídeo com mídia | — | Prévia pelo mesmo ticket/URL pública da imagem (`GET .../media/{assetId}`) |
| Story `Approved` com mídia | — | **Agendar publicação** visível; erro `Social.PublishFormatUnsupported` |

`GeneratePostImageAsync` aceita `OrganicPostDto` síncrono, job `Accepted` (feed legado) e `PostImageGenerationAcceptedDto` com `runId`. `GeneratePostVideoAsync` acompanha o `runId`. Direção HTTP continua só no feed legado sem ideia.

Testes: `IdeaPackPanelTests`, `PublicApprovalPageTests`, `SocialCalendarGridTests`, `OrganicPostDetailDialogTests`, `SocialPublishingClientTests`, `ListContentIdeaPacksQueryTests`, `SocialIdeaPackEndpointTests`.

ADR: [0047](../adr/0047-white-label-organic-approval-portal.md).

---

## 11.4 Frontend Blazor — copilot (Subfase 5.4)

Formulário de **Brand Voice** e diálogo **Gerar cronograma** no calendário. Toda leitura e mutação passa por **`ISocialPublishingClient`**; é **proibido** injetar `DbContext`, repositórios ou ICommandBus no `WebApp`.

### Fluxo ponta a ponta (gestor)

1. **Voz da marca** — em `/social/brand-voice`, salvar tom, persona, **informações do negócio** (resumo, público-alvo, oferta, diferenciais), **cores da identidade visual** (primária, secundária, destaque), **logo do cliente** (upload após o primeiro save do DNA; PNG/JPEG/WebP até 2 MB, usada como referência na geração de criativos), links, termos, emoji e pesos dos pilares (`PUT /api/v1/social/brand-voice/{workspaceId}`). A UI **bloqueia** salvar se a soma dos quatro pesos ≠ 100 ou se alguma cor preenchida for hexadecimal inválido; validações adicionais continuam no backend (`Social.PillarWeightsInvalid`, `Social.BrandColorInvalid`, etc.).
2. **Gerar cronograma** — no calendário (`/social/calendar`), botão **Gerar cronograma** abre `GeneratePlanDialog` e chama `POST /api/v1/social/plans:generate` com intervalo (`DateOnly`), `postsPerWeek`, `seed` e fuso IANA (**`America/Sao_Paulo`**, constante da página até o `WorkspaceDto` expor fuso).
3. **Revisar na grade** — posts em **`Draft`** aparecem na grade após fechar o diálogo com sucesso (total ou parcial); a página recarrega `ListPostsAsync`.
4. **Aprovação e agendamento** — no detalhe: **Enviar para aprovação** (`:submit`) em rascunho; compartilhe o **link público** para o cliente; **Aprovar** internamente (`:approve`) quando em **`PendingApproval`**; **Agendar publicação** (`:schedule`) após **`Approved`** até **`Scheduled`**.
5. **Link público** — botão **Link de aprovação** na toolbar do calendário (`CreateApprovalLinkAsync`); cliente final aprova em `/approve/{token}` ou `/t/{slug}/approve/{token}` (Subfase 5.3).
6. **Tração orgânica** — worker detecta anomalia e persiste sugestão `Open`; `BoostSuggestionBanner` na grade lista sugestões e permite **Aceitar** (rascunho pausado via Integrations) ou **Dispensar** (Subfases 6.2–6.4).
7. **Creative Hub** — ativos orgânicos aparecem em `/creatives` com permalink quando persistido; fadiga de anúncios pagos permanece inalterada (Subfase 6.4).

### Rotas e componentes

| Rota Blazor | Layout | Componente |
| :--- | :--- | :--- |
| `/social/brand-voice` | `TenantMainLayout` | `SocialBrandVoicePage` + `BrandVoiceForm` |
| `/social/calendar` (ação) | `TenantMainLayout` | `GeneratePlanDialog` (modal) |

Navegação lateral: **Voz da marca** (`TenantSidebar`), junto a Redes orgânicas e Calendário orgânico.

### Brand Voice (UI)

| Comportamento | Detalhe |
| :--- | :--- |
| Carregamento | `GetBrandVoiceAsync`; `Social.BrandVoiceNotFound` → formulário vazio **sem** alerta de erro |
| Soma dos pesos | Exibida em tempo real; botão salvar desabilitado se ≠ 100 |
| Falha no PUT | Descrição do erro em `Result`; campos digitados **não** são limpos |
| Troca de workspace | `@key` no formulário recarrega o perfil do cliente ativo |

### Gerar cronograma (UI)

| Cenário | UI |
| :--- | :--- |
| HTTP **200** com `failedSlots` | Lista cada slot (data local, pilar, rede, `errorDescription`); mostra quantidade de `createdPostIds` e link **Ver no calendário orgânico** (`href="social/calendar"`) |
| HTTP **200** com `planningRationale` | Bloco **Estratégia do agente** no `GeneratePlanDialog` quando `planningSource` = `Agent` |
| `Result` de falha (ex. Brand Voice ausente) | Mensagem de erro; **sem** lista de slots nem link de posts criados |
| Fechar após sucesso | `OnGenerationSucceeded` → `ListPostsAsync` na página do calendário |

Corpo HTTP gerado pelo cliente (espelha §7.4):

```json
{
  "workspaceId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "rangeStart": "2026-11-02",
  "rangeEnd": "2026-11-06",
  "timeZoneId": "America/Sao_Paulo",
  "postsPerWeek": 5,
  "seed": 0
}
```

### Cliente HTTP (copilot)

| Método | API |
| :--- | :--- |
| `GetBrandVoiceAsync` | `GET /api/v1/social/brand-voice/{workspaceId}` |
| `UpsertBrandVoiceAsync` | `PUT /api/v1/social/brand-voice/{workspaceId}` |
| `UploadBrandVoiceLogoAsync` | `POST /api/v1/social/brand-voice/{workspaceId}/logo` |
| `DeleteBrandVoiceLogoAsync` | `DELETE /api/v1/social/brand-voice/{workspaceId}/logo` |
| `GetBrandVoiceLogoDataUrlAsync` | `GET /api/v1/social/brand-voice/{workspaceId}/logo` |
| `GeneratePlanAsync` | `POST /api/v1/social/plans:generate` |

Permissões: leitura de Brand Voice **`social.read`**; upsert e geração **`social.copilot.generate`**. Falhas de rede → `Social.NetworkError` no cliente (sem exceção de fluxo na UI).

Testes: **`BrandVoiceFormTests`**, **`GeneratePlanDialogTests`**, extensões em **`SocialPublishingClientTests`**.

---

## 12. Detecção de tração orgânica (Subfase 6.1)

Objetivo: identificar posts publicados com engajamento anômalo em relação à mediana do **mesmo workspace** na **mesma rede**, sem persistir sugestão, sem ICommandBus para outros módulos e sem rota HTTP nesta subfase.

### Fórmula e limiares

Constantes em `OrganicTractionThresholds`:

| Constante | Valor | Uso |
| :--- | :--- | :--- |
| `MinimumSampleSize` | 3 | Mínimo de posts com impressões &gt; 0 na janela, por rede |
| `BaselineWindowDays` | 28 | Janela retroativa a partir de `asOfUtc` |
| `MinimumImpressions` | 1000 | Impressões mínimas para candidato a hit |
| `EngagementMultiple` | 2,0 | Post é hit se taxa ≥ múltiplo × mediana |

**Taxa de engajamento** (por post):

\[
\text{engajamento} = \frac{\text{curtidas} + \text{comentários} + \text{compartilhamentos} + \text{salvamentos}}{\text{impressões}}
\]

**Linha de base:** mediana das taxas dos posts elegíveis na janela (mesma rede, mesmo workspace). Posts com impressões zero ficam fora da janela. A mediana inclui o candidato e posts que já possuem sugestão `Open` (para não inflar artificialmente o limiar).

**Hit:** impressões ≥ `MinimumImpressions` **e** engajamento ≥ `EngagementMultiple` × mediana (igualdade nos dois limiares conta).

**Dados insuficientes:** se **nenhuma** rede atinge `MinimumSampleSize` na janela → `OrganicTraction.InsufficientData` e nenhum hit.

**Sugestão já aberta:** post que passaria no limiar, mas `HasOpenSuggestion = true`, não entra em `Hits`; o relatório lista `SkippedDueToOpenSuggestion` com `Social.BoostAlreadyRequested`.

### Domínio puro

`OrganicTractionDetector.Detect(workspaceId, series, asOfUtc)` em `SocialPublishing.Domain/Traction/`:

- Entrada: `IReadOnlyList<OrganicPostInsightSample>` (métricas já conhecidas pelo chamador).
- Saída: `Result<OrganicTractionReport>` com `Hits` e `SkippedDueToOpenSuggestion`.
- Função pura: mesmo input → mesmo output; sem `DateTime.UtcNow` interno.

Testes: `OrganicTractionDetectorTests`.

### Porta de insights (`IOrganicInsightsReader`)

Coleta de métricas na rede fica atrás de `IOrganicInsightsReader.ReadAsync(OrganicInsightsReadRequest)` → `Result<OrganicPostInsightSnapshot>`. O request traz token **já decifrado**, `ExternalAccountId`, `PublishedExternalId` e `OrganicPlatform`. Falha de leitura → `Social.InsightsReadFailed` (401 → `Social.TokenRevoked`). O adaptador **não** abre cofre, **não** persiste sugestão e **não** referencia repositório.

Implementação: `HttpOrganicInsightsReader` (`SocialPublishing.Infrastructure/Insights/`).

| Rede | Chamada | Métricas mapeadas |
| :--- | :--- | :--- |
| Instagram | `GET /{media-id}/insights?metric=impressions,likes,comments,shares,saved` | Todas as cinco |
| Facebook Page | `GET /{post-id}/insights?metric=post_impressions,post_reactions_like_total,post_comments,post_shares` | Salvamentos = 0 |
| TikTok | `POST https://open.tiktokapis.com/v2/video/query/` (`video_ids`) | `view_count` → impressões; salvamentos = 0 |

Autenticação: header `Authorization: Bearer`; token **não** aparece na URI. Versão Graph: `SocialPublishing:OAuth:Meta:GraphApiVersion` (padrão `v26.0`).

Registro DI: `AddHttpClient<IOrganicInsightsReader, HttpOrganicInsightsReader>().RemoveAllLoggers()` em `AddSocialPublishingModule`.

Testes: `HttpOrganicInsightsReaderTests`.

### Scan, sugestão e notificação (Subfase 6.2)

Comando interno `ScanOrganicTractionCommand` (sem rota HTTP). O `SocialPublishingDispatchWorker` executa, **por tenant**, `DispatchDuePublicationsCommand` e em seguida `ScanOrganicTractionCommand`, respeitando o mesmo kill switch `killswitch.social-publishing.dispatch`.

Fluxo do scan:

1. Lista posts `Published` desde `asOfUtc − 28 dias` via `ListPublishedForTractionAsync` (usa `ScheduledAtUtc` como instante de publicação e `PublishedExternalId` obrigatório).
2. Por workspace, lê métricas na rede com `IOrganicInsightsReader` (token decifrado como no disparo). Falha de insights → post ignorado; o comando continua.
3. Monta `OrganicPostInsightSample` com `HasOpenSuggestion` a partir de sugestões `Open` já persistidas.
4. `OrganicTractionDetector.Detect` — mesmas regras da subfase 6.1.
5. Para cada hit: `PaidBoostSuggestion.Open` → `CommitAsync` → **somente então** `IPublisher.Publish(OrganicTractionDetectedNotification)`.

**Fingerprint de mídia:** SHA-256 hexadecimal (UTF-8) da `ObjectKey` do primeiro item de mídia (`OrganicMediaFingerprint.FromObjectKey`). Sem chave → `MediaFingerprint` nulo na notificação.

**Contrato** (`SocialPublishing.Contracts/Notifications/OrganicTractionDetectedNotification`):

```json
{
  "tenantId": "guid",
  "workspaceId": "guid",
  "organicPostId": "guid",
  "network": "Instagram",
  "mediaFingerprint": "a1b2…",
  "permalink": null,
  "impressions": 5000,
  "engagementRate": 0.05,
  "baselineMedianEngagement": 0.02,
  "engagementMultiple": 2.5,
  "detectedAtUtc": "2026-11-03T15:00:00Z"
}
```

**Persistência social:** tabela `social.PaidBoostSuggestions`, índice único filtrado `(WorkspaceId, OrganicPostId)` onde `Status = Open`.

**Creative Hub (Analytics):** handler `LinkOrganicAssetWhenTractionDetected` faz upsert em `analytics.CreativeHubAssets` pela `(WorkspaceId, MediaFingerprint)`. Fingerprint ausente → log com `Analytics.OrganicFingerprintMissing`; nenhuma linha gravada; o post orgânico permanece publicado.

Testes: `ScanOrganicTractionCommandTests`, `LinkOrganicAssetWhenTractionDetectedTests`, extensões em `SocialPublishingDispatchWorkerTests`. ADR: [0048](../adr/0048-organic-traction-boost-and-creative-hub.md).

---

## 13. Aceite da sugestão e rascunho pausado (Subfase 6.3)

Comandos `AcceptPaidBoostSuggestionCommand` e `DismissPaidBoostSuggestionCommand`. Aceite valida sugestão `Open`, carrega legenda e `ObjectKey` da primeira mídia do post orgânico e envia `CreatePaidBoostDraftCommand` (contrato em `SocialPublishing.Contracts`). Integrations persiste `PaidBoostDraft` **pausado** no banco operacional do tenant; nenhuma escrita na rede de anúncios nesta subfase.

### Rotas HTTP

| Método | Rota | Permissão |
| :--- | :--- | :--- |
| `GET` | `/api/v1/social/boost-suggestions?workspaceId=` | `social.read` |
| `POST` | `/api/v1/social/boost-suggestions/{id}:accept?workspaceId=` | `social.copilot.generate` |
| `POST` | `/api/v1/social/boost-suggestions/{id}:dismiss?workspaceId=` | `social.copilot.generate` |

### Exemplo — listagem (`Result` 200)

```json
{
  "isSuccess": true,
  "value": [
    {
      "id": "guid",
      "organicPostId": "guid",
      "platform": "Instagram",
      "status": "Open",
      "impressions": 5000,
      "engagementRate": 0.05,
      "engagementMultiple": 2.5,
      "detectedAtUtc": "2026-11-03T15:00:00Z",
      "paidDraftId": null
    }
  ],
  "error": null
}
```

### Exemplo — aceite com sucesso (`Result` 200)

Mesmo envelope com `status: "Accepted"` e `paidDraftId` preenchido com o identificador do rascunho local.

### Erros de borda

| Cenário | HTTP | Código |
| :--- | :--- | :--- |
| Sugestão ausente ou de outro workspace | **404** | `Social.BoostSuggestionNotFound` |
| Aceite/dispensa fora de `Open` | **409** | `Social.InvalidTransition` |
| Post orgânico ausente | **404** | `Social.PostNotFound` |
| Sem conta Meta conectada | **404** | `Meta.AccountNotLinked` |
| Sem conta TikTok Ads conectada | **404** | `SyncCampaignHierarchy.AccountNotFound` |
| Falha do Integrations no aceite | mesmo status do erro | código original; sugestão permanece `Open` |

Testes: `AcceptPaidBoostSuggestionCommandTests`, `CreatePaidBoostDraftCommandHandlerTests`, `IntegrationsApplication_MayReferenceSocialPublishingContractsOnly`.

---

## 14. Superfície Blazor — sugestão de impulsionamento (Subfase 6.4)

Componentes e cliente HTTP para sugestões `PaidBoostSuggestion`. A grade **não** referencia Integrations; aceite e dispensa usam apenas **`ISocialPublishingClient`**.

### Componentes

| Componente | Onde | Responsabilidade |
| :--- | :--- | :--- |
| `BoostSuggestionBanner` | Filho de `SocialCalendarGrid` | Lista sugestões; Aceitar / Dispensar; exibe `PaidDraftId` após aceite |
| `CreativeHubOrganicAssetCard` | `CreativeHubPage` | Ativos com `OrganicPostId`; link `Permalink` quando não nulo |

### Métodos do cliente (`ISocialPublishingClient`)

| Método | HTTP |
| :--- | :--- |
| `ListBoostSuggestionsAsync` | `GET /api/v1/social/boost-suggestions?workspaceId=` |
| `AcceptBoostSuggestionAsync` | `POST /api/v1/social/boost-suggestions/{id}:accept?workspaceId=` |
| `DismissBoostSuggestionAsync` | `POST /api/v1/social/boost-suggestions/{id}:dismiss?workspaceId=` |

Envelope `Result<T>` em todas as respostas; falha de aceite (ex.: conta Meta ausente) mantém sugestão `Open` e mostra `Error.Description` no banner (`data-testid="boost-suggestion-error"`).

### Comportamento do banner

| Status | UI |
| :--- | :--- |
| `Open` | Rede, múltiplo de engajamento (pt-BR), botões Aceitar e Dispensar |
| `Accepted` | Texto com `PaidDraftId`; sem ações |
| `Dismissed` | Mensagem de dispensado; sem ações |
| Lista vazia | Banner oculto (sem itens) |

### Creative Hub (overview)

`GET` do Creative Hub inclui `organicAssets[]` (`CreativeHubOrganicAssetDto`: rede, `engagementMultiple`, `permalink` opcional). Falha ao ler ativos orgânicos **não** altera contadores Healthy/Warning/Fatigued dos anúncios pagos.

Testes: `BoostSuggestionBannerTests`, `SocialCalendarGridTests` (host do banner), `SocialPublishingClientTests` (rotas de boost), `CreativeHubOrganicAssetCardTests`, `CreativeHubPageTests`, `CreativeHubQueriesTests` (overview orgânico).

### Checklist de aceite (AGENTS.md)

- [x] Testes bUnit/cliente escritos antes da implementação (Red → Green).
- [x] Falhas de negócio via `Result<T>` (sem `throw` para fluxo de regra).
- [x] XML `<summary>` em tipos e métodos públicos novos (WebApp, Analytics.Application, Domain).
- [x] Rotas versionadas `/api/v1/social/...` já expostas na 6.3; cliente alinhado ao OpenAPI.
- [x] WebApp sem `DbContext`/repositório; tenant via header `X-Tenant-Id`.
- [x] Spec viva (`social-publishing.md`, `creative-hub-and-fatigue-detector.md`) e ADR [0048](../adr/0048-organic-traction-boost-and-creative-hub.md) atualizado.

---

## 15. Fora de escopo (após Subfase 6.4)

| Área | Entrega futura |
| :--- | :--- |
| OAuth orgânico (continuação) | Refresh preventivo e revogação remota na rede (Subfase 2.3) |
| Reclaim de jobs `InProgress` órfãos | Timeout operacional ou job dedicado |
| Lifecycle de posts na UI | Ações `:submit` / `:approve` / `:schedule` por card na grade |
| Permalink no scan orgânico | Preencher `Permalink` na notificação quando a API de insights expuser URL pública |

---

## 16. Composição na Web API

Registro em `Program.cs`:

```csharp
builder.Services.AddSocialPublishingModule(builder.Configuration);
builder.Services.AddSocialPublishingTenantPersistenceComposition();
```

`AddSocialPublishingModule` registra o pipeline ICommandBus, repositórios, fábrica de `SocialPublishingDbContext` e `ISocialPublishingSchemaMigrator`. `AddSocialPublishingTenantPersistenceComposition` decora `ITenantProvisioningService` (migrações **social** e **analytics**) e registra o hosted service de migração para tenants existentes.

Worker de disparo (mesmo `Program.cs`):

```csharp
builder.Services.AddOptions<SocialPublishingDispatchOptions>()
    .BindConfiguration(SocialPublishingDispatchOptions.SectionName);
builder.Services.AddHostedService<SocialPublishingDispatchWorker>();
```
