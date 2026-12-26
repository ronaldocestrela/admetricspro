# Especificação Funcional & Técnica: SiteIntelligence (SEO e GEO)

## 1. Visão geral

O bounded context **SiteIntelligence** é o dono dos relatórios de SEO e de GEO (Generative Engine Optimization). Ele mede o site, persiste achados e entrega o relatório que a corrida da plataforma transforma em proposta `Seo` ou `Geo`. A estratégia aprovada permanece em **Agents**, porque o handoff cita proposta desse contexto. Ideias, posts e mídia continuam em **SocialPublishing**. Campanhas e métricas continuam em **Integrations** e **Analytics**.

Os agentes deste módulo produzem relatório e estratégia de correção. Eles não alteram o site, não publicam post e não criam campanha. A aprovação é da agência.

A subfase 1.1 abre os quatro projetos, a composição `AddSiteIntelligenceModule` e as fronteiras de referência. A subfase 1.2 introduz o agregado `SiteReport`, o achado `SiteFinding` e a persistência no schema `siteintel`. Crawl, síntese, PDF e tela entram nas subfases seguintes.

Stack e limites (detalhados no [ADR 0057](../adr/0057-site-intelligence-seo-and-geo.md)):

- `SiteIntelligence.Domain` referencia somente `BuildingBlocks.Domain`.
- `SiteIntelligence.Contracts` referencia somente `BuildingBlocks.Domain` e `BuildingBlocks.Application`.
- `SiteIntelligence.Application` referencia `SiteIntelligence.Domain`, `SiteIntelligence.Contracts` e `BuildingBlocks.Application`. Não referencia `Agents.*`, `SocialPublishing.*`, `Integrations.*`, `Analytics.*` nem `Tenants.*`: dossiê, Brand Voice e corrida entram depois, montados na raiz `WebApi`.
- `SiteIntelligence.Infrastructure` referencia `SiteIntelligence.Application` e `BuildingBlocks.Infrastructure`.
- `WebApi` referencia Application e Infrastructure e chama `AddSiteIntelligenceModule` uma vez. `WebApp` e `BackofficeApp` não referenciam `SiteIntelligence.Infrastructure`. Nesta subfase o `WebApp` ainda não referencia Application.

`AddSiteIntelligenceModule` registra o pipeline in-process (`AddMessaging`) do assembly `SiteIntelligence.Application`, o `SiteIntelligenceDbContext`, o `ISiteReportRepository`, o `ISiteIntelligenceUnitOfWork` e o `ISiteIntelligenceSchemaMigrator`. Não registra hosted service, crawler nem cliente de modelo. O host inclui o assembly de Application na descoberta Wolverine. O host aplica a migração `siteintel` no provisionamento e no startup, depois de `agents`. Master não referencia repositório de SiteIntelligence.

## 2. Catálogo de erros de negócio

Códigos estáveis do módulo. As fábricas da subfase 1.2 emitem `Site.WorkspaceRequired`, `Site.FindingInvalid` e `Site.ReportInvalid`. O migrador emite `Site.ConnectionStringRequired` e `Site.MigrationFailed`. Os demais entram nas fases seguintes.

| Código | Quando |
| :--- | :--- |
| `Site.WorkspaceRequired` | `WorkspaceId` vazio na fábrica do relatório. |
| `Site.FindingInvalid` | Código vazio ou acima de 64 caracteres, severidade desconhecida, evidência ou recomendação vazia ou acima do teto, ou URL acima de 2048 caracteres. |
| `Site.ReportInvalid` | Kind fora de `Seo`/`Geo`, `pagesCrawled` negativo, ou crawl concluído com `pagesCrawled < 1`. |
| `Site.UrlUnreachable` | Host não respondeu dentro do teto. A corrida falha e pode ser repetida. |
| `Site.CrawlLimitExceeded` | Reservado ao teto interno; o coletor para no teto e segue, sem falhar a corrida. |
| `Site.RobotsDisallow` | `robots.txt` proíbe o user-agent do coletor na URL. A URL é pulada e vira achado. |
| `Site.SummaryUnavailable` | Aviso. Achados determinísticos permanecem quando a síntese falha. |
| `Site.ReportNotFound` | Relatório inexistente no workspace. |
| `Site.ConnectionStringRequired` | Migrador chamado sem connection string. |
| `Site.MigrationFailed` | Falha ou cancelamento ao aplicar migrações do schema `siteintel`. |

Os códigos `Strategy.BudgetMismatch`, `Strategy.ChannelNotInDossier`, `Strategy.MissingOffer` e `Strategy.ForbiddenClaim` pertencem ao estrategista em **Agents**, não a este módulo.

## 3. Modelo

### 3.1 Achado

`SiteFinding` é entidade filha do relatório. A fábrica `SiteFinding.Create` apara textos e devolve `Result<SiteFinding>`.

| Campo | Regra |
| :--- | :--- |
| `Code` | Obrigatório, estável, até 64 caracteres. |
| `Severity` | `Critical`, `High`, `Medium`, `Low` ou `Info`. Valor fora do enum falha. |
| `Url` | Opcional. Nulo ou em branco permanece nulo. Teto 2048. |
| `Evidence` | Obrigatória, até 500 caracteres. |
| `Recommendation` | Obrigatória, até 500 caracteres. |

### 3.2 Relatório

`SiteReport` é o agregado. `SiteReportKind` é `Seo` ou `Geo` e não reutiliza `AgentKind` de Agents. Lista vazia de achados é válida: o site está limpo.

`CrawlRan` distingue relatório ainda sem coleta de relatório pós-crawl:

- `crawlRan = false`: `pagesCrawled` pode ser 0.
- `crawlRan = true`: `pagesCrawled` precisa ser pelo menos 1.

`pagesCrawled` negativo falha em qualquer caso.

### 3.3 JSON de exemplo

Relatório limpo, após crawl de uma página:

```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "kind": "Seo",
  "pagesCrawled": 1,
  "crawlRan": true,
  "createdAtUtc": "2026-12-25T00:00:00Z",
  "findings": []
}
```

Relatório com um achado:

```json
{
  "id": "9b2c1d70-4e5f-4a61-8c3d-2e1f0a9b8c7d",
  "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "kind": "Seo",
  "pagesCrawled": 3,
  "crawlRan": true,
  "createdAtUtc": "2026-12-25T00:00:00Z",
  "findings": [
    {
      "id": "1a2b3c4d-5e6f-4789-8abc-def012345678",
      "code": "Seo.TitleMissing",
      "severity": "High",
      "url": "https://cliente.example/",
      "evidence": "A home não declara a tag title.",
      "recommendation": "Incluir um title único com até 60 caracteres."
    }
  ]
}
```

Estes JSON descrevem o modelo persistido. As rotas HTTP de leitura entram na Fase 3.

## 4. Persistência

Schema `siteintel` no banco do tenant. Histórico exclusivo `siteintel.__EFMigrationsHistory`. Isolamento por database-per-tenant: o mesmo identificador de relatório em outro banco não aparece na conexão do tenant corrente.

### `siteintel.SiteReports`

| Coluna | Tipo | Nulo |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | não |
| `WorkspaceId` | `uniqueidentifier` | não |
| `Kind` | `nvarchar(16)` | não |
| `PagesCrawled` | `int` | não |
| `CrawlRan` | `bit` | não |
| `CreatedAtUtc` | `datetime2` | não |

Índice não único em `(WorkspaceId, Kind)`.

### `siteintel.SiteFindings`

| Coluna | Tipo | Nulo |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | não |
| `SiteReportId` | `uniqueidentifier` | não |
| `Code` | `nvarchar(64)` | não |
| `Severity` | `nvarchar(16)` | não |
| `Url` | `nvarchar(2048)` | sim |
| `Evidence` | `nvarchar(500)` | não |
| `Recommendation` | `nvarchar(500)` | não |

FK `SiteReportId` com cascade. Sem coluna `varbinary`. Sem token, connection string ou prompt.

`ISiteReportRepository.GetByIdAsync` e `ListByWorkspaceAndKindAsync` incluem os achados. Todo método assíncrono recebe `CancellationToken`. A escrita consolida em `ISiteIntelligenceUnitOfWork.CommitAsync`.

## 5. Fora de escopo desta subfase

- Ligação da corrida `Seo`/`Geo` com relatório e proposta (`ISiteReportStore`): subfase 1.3.
- Crawl, regras de achado, PageSpeed, síntese, PDF, rotas HTTP e tela Blazor: fases 2 a 4.
- Estrategista digital, vigência e handoff: fases 5 e 6, no módulo Agents.
- Correção do HTML do cliente, injeção de `llms.txt`, crawl autenticado e raspagem de buscador.
