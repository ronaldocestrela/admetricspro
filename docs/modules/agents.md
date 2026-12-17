# Especificação Funcional & Técnica: Agents (plataforma dos agentes)

## 1. Visão geral

O bounded context **Agents** é a plataforma compartilhada dos agentes de aquisição. Ele guarda dossiê, execução, proposta, aprovação, handoff e cota. Os donos atuais permanecem nos seus módulos: ideias, posts, imagens e vídeos em **SocialPublishing**; campanhas em **Integrations**; métricas em **Analytics**. Estratégia é agregado de Agents porque é o artefato que os outros agentes citam.

O módulo persiste execução, proposta e decisão no schema `agents` do banco do tenant (subfase 1.3). A subfase 1.4 expõe `GET /api/v1/agents/status`. O dossiê do cliente existe como agregado de domínio (subfase 2.1) e ainda não tem tabela, comando nem rota: isso entra nas subfases 2.2 e 2.3. Ainda não há outbox nem efeito externo. Aprovar ou recusar uma proposta aqui não publica, não gera mídia e não cria campanha.

Stack e limites (detalhados no ADR 0055):

- `Agents.Domain` referencia somente `BuildingBlocks.Domain`.
- `Agents.Contracts` referencia somente `BuildingBlocks.Domain` e `BuildingBlocks.Application`.
- `Agents.Application` referencia `Agents.Domain`, `Agents.Contracts` e `BuildingBlocks.Application`. Não referencia `Tenants.Application`: workspace, Brand Voice e métricas entram depois, por consulta MediatR disparada na raiz `WebApi`.
- `Agents.Infrastructure` referencia `Agents.Application` e `BuildingBlocks.Infrastructure`.
- `WebApi` referencia Application e Infrastructure e chama `AddAgentsModule` uma vez. `WebApp` e `BackofficeApp` não referenciam `Agents.Infrastructure`.

`AddAgentsModule` registra o pipeline MediatR (`AddMessaging`) do assembly `Agents.Application`, o `AgentsDbContext`, os repositórios, o `IAgentsUnitOfWork` e o `IAgentsSchemaMigrator`. Não registra hosted service nem cliente de modelo. O host aplica a migração no provisionamento e no startup, no mesmo laço do Social Publishing. Master não referencia repositório de Agents.

## 2. Catálogo de erros de negócio

Códigos estáveis da plataforma. O modelo emite `Agents.WorkspaceRequired`, `Agents.ProposalSuperseded`, `Agents.InvalidTransition`, `Agents.DossierInvalid` e `Agents.DossierNotFound`. Os demais entram nas subfases seguintes. Nenhum handler emite esses códigos: o dossiê ainda não tem comando.

| Código | Quando |
| :--- | :--- |
| `Agents.WorkspaceRequired` | `WorkspaceId` vazio. |
| `Agents.DossierNotFound` | `SelectCurrent` sem revisão vigente: sequência vazia ou só com revisões `Superseded`. A consulta HTTP de workspace sem linha entra na subfase 2.2 e reutiliza este código. |
| `Agents.DossierInvalid` | URL, oferta, ICP, orçamento, canal, praça ou restrição fora do contrato. Também ao chamar `Replace` numa revisão que já está `Superseded`. |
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

## 3. Erros operacionais do migrador

Não fazem parte do catálogo de negócio. O migrador devolve `Result` e não lança exceção de fluxo.

| Código | Quando |
| :--- | :--- |
| `Agents.ConnectionStringRequired` | Connection string do tenant vazia em `ApplyAsync`. |
| `Agents.MigrationFailed` | `MigrateAsync` falhou ou foi cancelado. A falha de execução inclui a mensagem da exceção. |

## 4. Fora de escopo desta subfase

- Comando, repositório, migração, `PUT`/`GET` e tela do dossiê: subfases 2.2 e 2.3. O agregado já existe.
- Comando de enfileirar execução, outbox, gate de proposta, rotas de aprovar e recusar, handoff, cota, kill switch e estúdio Blazor: fases 3 a 7 do roadmap 00.
- Crawl, relatório de SEO, relatório de GEO e texto de estratégia: roadmap 01.
- Ideias de post, imagem além de `FeedImage` e vídeo: roadmap 02.
- Criar, editar ou pausar campanha: roadmap 03.

## 5. Modelo

Implementação em `Agents.Domain`, sem Entity Framework. Fábricas estáticas devolvem `Result` / `Result<T>`. Regras de negócio não lançam exceção. O payload da proposta é uma string opaca: esta subfase não interpreta JSON e aceita string vazia. O gate que aplica `Agents.ProposalInvalid` entra na fase 4.

### Tipos

| Tipo | Responsabilidade |
| :--- | :--- |
| `AgentKind` | `Seo`, `Geo`, `Strategist`, `SocialIdeation`, `ImageGeneration`, `VideoGeneration`, `PaidMeta`, `PaidGoogle`, `PaidTikTok`, `PaidBing`. |
| `AgentRun` | Execução por workspace, kind, chave idempotente opaca e `correlationId`. A fila grava tentativa `1`. |
| `AgentProposal` | Proposta versionada. A versão 1 nasce em `PendingApproval`. `Supersede` copia workspace, kind e `runId`. |
| `ApprovalDecision` | Entidade da decisão (usuário, instante UTC, comentário opcional). Não é agregado. A recusa ainda não exige comentário; essa regra entra na subfase 4.2, na mesma assinatura de `Reject`. |
| `ClientDossier` | Briefing versionado por workspace. Cada revisão é uma instância. `Create` abre a versão 1; `Replace` abre a seguinte. |
| `AcquisitionChannel` | `OrganicInstagram`, `OrganicFacebook`, `OrganicTikTok`, `MetaAds`, `GoogleAds`, `TikTokAds`, `MicrosoftAds`. |
| `DossierStatus` | `Current` ou `Superseded`. |
| `DossierMarket` | País obrigatório e cidade opcional. |
| `DossierRestrictions` | Termos proibidos extras, concorrentes e promessas que não podem ser feitas. |
| `DossierLimits` | Tetos públicos do contrato. |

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

Exemplo do corpo do dossiê vigente. Ainda não é o envelope HTTP; a rota entra na subfase 2.2.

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
  }
}
```

## 6. Persistência

Banco do tenant, schema `agents`, histórico exclusivo `agents.__EFMigrationsHistory`. A migração inicial é `Initial_AgentsSchema`. O contexto não mapeia `ClientDossier` (subfase 2.2), `Workspace`, o cofre OAuth nem o branding. Nenhuma coluna guarda token, segredo, senha, chave de API, connection string, prompt ou credencial. `PayloadJson` é o JSON opaco da proposta.

O host chama `IAgentsSchemaMigrator` depois das migrações operacional, social e analytics: no provisionamento de um tenant novo e, no startup, para tenants `Active` e `Trial` quando `DatabaseMigrations:ApplyMasterMigrationsOnStartup` está ligado e o papel do processo é `Api` ou `All`. Fora do ambiente `Testing`.

### `agents.AgentRuns`

| Coluna | Tipo | Notas |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | Chave primária, gerada pelo agregado. |
| `WorkspaceId` | `uniqueidentifier` | Obrigatório. |
| `Kind` | `nvarchar(32)` | Nome do enum `AgentKind`. |
| `IdempotencyKey` | `nvarchar(256)` | Chave opaca. Pode repetir: a fase 3 abre outra linha quando a anterior está `Failed`. |
| `CorrelationId` | `uniqueidentifier` | Obrigatório. |
| `Status` | `nvarchar(32)` | Nome do enum `AgentRunStatus`. |
| `Attempt` | `int` | A fila grava 1. |
| `FailureCode` | `nvarchar(128)` | Nulo até a falha. |
| `FailureDescription` | `nvarchar(1024)` | Nulo até a falha. |
| `QueuedAtUtc` | `datetime2` | Relido com `DateTimeKind.Utc`. |

Índice não único em `(WorkspaceId, Kind, IdempotencyKey)`.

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

### `agents.ApprovalDecisions`

| Coluna | Tipo | Notas |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | Chave primária. |
| `ProposalId` | `uniqueidentifier` | Único. Chave estrangeira para `AgentProposals`, com cascade. |
| `DecidedByUserId` | `uniqueidentifier` | Obrigatório. |
| `DecidedAtUtc` | `datetime2` | Relido com `DateTimeKind.Utc`. |
| `Comment` | `nvarchar(2000)` | Opcional. |

A leitura da proposta inclui a decisão quando a linha existe. Ausência de agregado é `null` no repositório; a regra de negócio continua no agregado.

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
