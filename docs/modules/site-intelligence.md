# Especificação Funcional & Técnica: SiteIntelligence (SEO e GEO)

## 1. Visão geral

O bounded context **SiteIntelligence** é o dono dos relatórios de SEO e de GEO (Generative Engine Optimization). Ele mede o site, persiste achados e entrega o relatório que a corrida da plataforma transforma em proposta `Seo` ou `Geo`. A estratégia aprovada permanece em **Agents**, porque o handoff cita proposta desse contexto. Ideias, posts e mídia continuam em **SocialPublishing**. Campanhas e métricas continuam em **Integrations** e **Analytics**.

Os agentes deste módulo produzem relatório e estratégia de correção. Eles não alteram o site, não publicam post e não criam campanha. A aprovação é da agência.

A subfase 1.1 abre os quatro projetos, a composição `AddSiteIntelligenceModule` e as fronteiras de referência. A subfase 1.2 introduz o agregado `SiteReport`, o achado `SiteFinding` e a persistência no schema `siteintel`. A subfase 1.3 liga a corrida `Seo`/`Geo` da plataforma ao relatório e à proposta: o host coordena os dois módulos, o relatório nasce sem crawl e o gate genérico ainda aceita o JSON com `reportId`. A subfase 2.1 entrega o cliente de crawl limitado. Regras `Seo.*`, síntese, PDF e tela entram nas subfases seguintes. A corrida `Seo` continua no stub da 1.3 até a 2.3.

Stack e limites (detalhados no [ADR 0057](../adr/0057-site-intelligence-seo-and-geo.md)):

- `SiteIntelligence.Domain` referencia somente `BuildingBlocks.Domain`.
- `SiteIntelligence.Contracts` referencia somente `BuildingBlocks.Domain` e `BuildingBlocks.Application`.
- `SiteIntelligence.Application` referencia `SiteIntelligence.Domain`, `SiteIntelligence.Contracts` e `BuildingBlocks.Application`. Não referencia `Agents.*`, `SocialPublishing.*`, `Integrations.*`, `Analytics.*` nem `Tenants.*`: dossiê, Brand Voice e corrida entram depois, montados na raiz `WebApi`.
- `SiteIntelligence.Infrastructure` referencia `SiteIntelligence.Application` e `BuildingBlocks.Infrastructure`.
- `WebApi` referencia Application e Infrastructure e chama `AddSiteIntelligenceModule` uma vez. `WebApp` e `BackofficeApp` não referenciam `SiteIntelligence.Infrastructure`. Nesta subfase o `WebApp` ainda não referencia Application.

`AddSiteIntelligenceModule` registra o pipeline in-process (`AddMessaging`) do assembly `SiteIntelligence.Application`, o `SiteIntelligenceDbContext`, o `ISiteReportRepository`, o `ISiteReportStore`, o `ISiteIntelligenceUnitOfWork`, o `ISiteIntelligenceSchemaMigrator` e o cliente HTTP `ISiteCrawler` (`HttpSiteCrawler`). Não registra hosted service nem cliente de modelo. O host inclui o assembly de Application na descoberta Wolverine. O host aplica a migração `siteintel` no provisionamento e no startup, depois de `agents`. Master não referencia repositório de SiteIntelligence. `SiteIntelligence.*` não referencia `Agents.*`.

## 2. Catálogo de erros de negócio

Códigos estáveis do módulo. As fábricas da subfase 1.2 emitem `Site.WorkspaceRequired`, `Site.FindingInvalid` e `Site.ReportInvalid`. A subfase 1.3 também emite `Site.ReportInvalid` para `RunId` vazio ou transição de status inválida, e `Site.ReportNotFound` quando o descarte não encontra o relatório da corrida. O migrador emite `Site.ConnectionStringRequired` e `Site.MigrationFailed`. A subfase 2.1 emite `Site.UrlUnreachable`, `Site.SeedUrlInvalid`, `Site.RobotsDisallow`, `Site.HttpError` e o aviso `Site.CrawlLimitExceeded`. `Site.SummaryUnavailable` entra na Fase 3.

| Código | Quando |
| :--- | :--- |
| `Site.WorkspaceRequired` | `WorkspaceId` vazio na fábrica do relatório. |
| `Site.FindingInvalid` | Código vazio ou acima de 64 caracteres, severidade desconhecida, evidência ou recomendação vazia ou acima do teto, ou URL acima de 2048 caracteres. |
| `Site.ReportInvalid` | Kind fora de `Seo`/`Geo`, `pagesCrawled` negativo, crawl concluído com `pagesCrawled < 1`, `RunId` vazio na fábrica de corrida, ou transição de `Status` fora de `Recorded`. |
| `Site.UrlUnreachable` | Host da home não respondeu dentro do teto (DNS, conexão ou timeout). A corrida falha e pode ser repetida. |
| `Site.SeedUrlInvalid` | URL semente ausente, relativa, ou `http` fora do loopback de teste. Host cujo DNS aponta para rede privada, link-local ou metadata também falha. |
| `Site.CrawlLimitExceeded` | Aviso no snapshot. O coletor para no teto de 25 páginas HTML e segue, sem falhar a corrida. |
| `Site.RobotsDisallow` | `robots.txt` proíbe o user-agent do coletor na URL. A URL é pulada e vira achado. |
| `Site.HttpError` | URL coletada devolveu 4xx ou 5xx, ou uma URL do sitemap não respondeu. Vira achado; não lança. |
| `Site.SummaryUnavailable` | Aviso. Achados determinísticos permanecem quando a síntese falha. |
| `Site.ReportNotFound` | Relatório inexistente no workspace, ou corrida sem relatório no descarte. |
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

Relatório nascido de corrida exige `RunId` não vazio e nasce `Recorded`. `MarkLinked` e `MarkDiscarded` só saem de `Recorded`; segunda transição devolve `Site.ReportInvalid`. Relatórios da fundação 1.2 sem corrida permanecem com `RunId` nulo. `SiteReportStatus` é `Recorded`, `Linked` ou `Discarded`. Relatório `Discarded` não entra em listagem futura de aprováveis.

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

JSON da proposta que a corrida `Seo` ou `Geo` materializa nesta subfase (o gate genérico da plataforma ainda aceita qualquer objeto):

```json
{"schema":"siteintel.report.v1","reportId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","kind":"Seo"}
```

O gate `SeoProposalGate` / `GeoProposalGate` fica nas subfases 3.2 / 4.2.

## 4. Persistência

Schema `siteintel` no banco do tenant. Histórico exclusivo `siteintel.__EFMigrationsHistory`. Isolamento por database-per-tenant: o mesmo identificador de relatório em outro banco não aparece na conexão do tenant corrente.

### `siteintel.SiteReports`

| Coluna | Tipo | Nulo |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | não |
| `WorkspaceId` | `uniqueidentifier` | não |
| `Kind` | `nvarchar(16)` | não |
| `RunId` | `uniqueidentifier` | sim |
| `Status` | `nvarchar(16)` | não |
| `PagesCrawled` | `int` | não |
| `CrawlRan` | `bit` | não |
| `CreatedAtUtc` | `datetime2` | não |

Índice não único em `(WorkspaceId, Kind)`. Índice único filtrado `IX_SiteReports_RunId` em `RunId` quando não nulo. A migração `AddSiteReportRunLink` acrescenta `RunId` e `Status` (padrão `Recorded`) no histórico `siteintel.__EFMigrationsHistory`.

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

`ISiteReportRepository.GetByIdAsync`, `GetByRunIdAsync`, `GetByRunIdForUpdateAsync` e `ListByWorkspaceAndKindAsync` incluem os achados. `ListByWorkspaceAndKindAsync` omite `Discarded`. Todo método assíncrono recebe `CancellationToken`. A escrita consolida em `ISiteIntelligenceUnitOfWork.CommitAsync`.

## 5. Ligação com a corrida (Subfase 1.3)

O consumidor de `agents.run.requested.v1` continua traduzindo o payload (`tenantId` + `runId`) para `ExecuteAgentRunCommand`. O despacho por kind ocorre no executor do host, depois que o handler carregou a corrida.

```mermaid
sequenceDiagram
    participant Exec as ExecuteAgentRun
    participant Host as HostAgentRunExecutor
    participant Site as RecordSiteReport
    participant Store as ISiteReportStore
    participant Gate as IProposalGate

    Exec->>Host: ExecuteAsync(run)
    alt Seo ou Geo
        Host->>Site: RecordSiteReportCommand
        Site->>Store: grava SiteReport
        Site-->>Host: reportId
        Host-->>Exec: JSON com reportId
    else demais kinds
        Host-->>Exec: FakeAgentRunExecutor
    end
    Exec->>Gate: Evaluate
    alt gate aceita
        Exec->>Exec: AgentProposal PendingApproval
    else gate recusa
        Exec->>Host: CompensateAsync
        Host->>Site: DiscardSiteReportCommand
        Exec->>Exec: corrida Failed
    end
```

`RecordSiteReportCommand` (`Result<Guid>`) grava `Seo` ou `Geo` com `crawlRan: false`, `pagesCrawled: 0` e lista de achados vazia. Workspace vazio: `Site.WorkspaceRequired`. Kind inválido ou `RunId` vazio: `Site.ReportInvalid`. Segunda chamada com o mesmo `RunId` devolve o mesmo `reportId` sem segunda linha.

`DiscardSiteReportCommand` (`Result`) marca o relatório `Recorded` daquela corrida como `Discarded`. Corrida sem relatório: `Site.ReportNotFound`.

Os dois schemas não compartilham transação. O relatório é gravado antes do gate. Se o gate recusar, `ExecuteAgentRun` chama `IAgentRunExecutor.CompensateAsync` e o host descarta o relatório. Sem isso, um `SiteReport` `Recorded` ficaria sem proposta. Compensate é melhor esforço: falha de compensate não mascara `Agents.ProposalInvalid`. Flags e kill switch continuam antes do executor, então esses caminhos não gravam relatório.

O stub da 1.3 não chama crawl nem modelo: `providerCalled: false`, uso zero. A reserva pessimista da 6.1 é liberada. Crawl real entra na Fase 2. GEO nesta subfase usa o mesmo stub sem crawl; a coleta GEO continua na Fase 4.

`SiteIntelligence.Application` continua sem `Agents.*`. `Agents.Application` continua sem `SiteIntelligence.*`. Só `WebApi` referencia os dois Application. Sem HTTP novo, sem outbox nova, sem RabbitMQ no handler, sem `varbinary`.

## 6. Coleta limitada (Subfase 2.1)

`ISiteCrawler.CrawlAsync` recebe a URL semente e devolve `Result<SiteCrawlSnapshot>`. A porta fica em `SiteIntelligence.Application`. `HttpSiteCrawler` fica em Infrastructure e usa `HttpClient` tipado com redirect automático desligado. SiteIntelligence não lê o dossiê: o host passa a URI `https` na subfase 2.3. Nesta subfase a corrida `Seo` ainda grava o relatório stub da 1.3.

O coletor busca `/robots.txt`, a home, `/sitemap.xml` e no máximo 25 URLs do sitemap do mesmo host. Não segue `<a href>` do HTML, não autentica e não envia POST. Redirect só no mesmo host, até 5 saltos. `http` só entra como destino de redirect de semente `https`, ou como semente de loopback no teste de integração com `SiteCrawl:AllowLoopback=true`. `www` e apex são hosts distintos. User-agent de todo request: `AdMetricsProSiteAudit`. No máximo 2 requests simultâneos.

`robots.txt` ausente ou 404 libera tudo. Grupo do user-agent prevalece sobre `*`. `Disallow` pula o HTML e gera `Site.RobotsDisallow`. `Content-Type` diferente de `text/html` e `application/xhtml+xml` é ignorado e não conta como página. Corpo acima do teto é truncado. Home 404 ou 500 ainda é resposta do host: snapshot com `Site.HttpError`. Home sem resposta: `Site.UrlUnreachable`.

Com `SiteCrawl:EnforcePublicHosts=true` (padrão), o coletor resolve o DNS e recusa loopback, link-local, rede privada e metadata, salvo `AllowLoopback`. Testes unitários usam `TestHttpMessageHandler` e desligam a checagem para não abrir DNS. O teste de integração sobe `HttpListener` em `127.0.0.1` e não acessa a internet.

### 6.1 Limites numéricos

Defaults em `SiteIntelligenceLimits` e sobrescrevíveis pela seção `SiteCrawl`:

| Opção | Padrão |
| :--- | :--- |
| `MaxHtmlPages` | 25 |
| `MaxSitemapUrls` | 25 |
| `MaxConcurrentRequests` | 2 |
| `RequestTimeoutSeconds` | 10 |
| `MaxBodyBytes` | 1048576 (1 MiB) |
| `MaxRedirects` | 5 |
| `UserAgent` | `AdMetricsProSiteAudit` |
| `AllowLoopback` | `false` |
| `EnforcePublicHosts` | `true` |

### 6.2 Snapshot

| Campo | Conteúdo |
| :--- | :--- |
| `SeedUrl` | URL semente. |
| `Pages` | Páginas HTML: URL final, status, Content-Type, corpo truncado. |
| `RobotsTxt` | Corpo de robots.txt quando HTTP 2xx. |
| `SitemapXml` | Corpo de sitemap.xml quando HTTP 2xx. |
| `Findings` | Achados de coleta (`Site.RobotsDisallow`, `Site.HttpError`, `Site.CrawlLimitExceeded`). |
| `PagesCrawled` | Quantidade de páginas HTML contabilizadas. |
| `LimitReached` | `true` quando o teto interrompeu a amostra. |

Exemplo de snapshot após crawl da home e de uma URL do sitemap:

```json
{
  "seedUrl": "https://cliente.example/",
  "pagesCrawled": 2,
  "limitReached": false,
  "robotsTxt": "User-agent: *\nDisallow:",
  "sitemapXml": "<urlset><url><loc>https://cliente.example/sobre</loc></url></urlset>",
  "pages": [
    {
      "url": "https://cliente.example/",
      "statusCode": 200,
      "contentType": "text/html",
      "isHtml": true,
      "body": "<html><body>oferta</body></html>"
    },
    {
      "url": "https://cliente.example/sobre",
      "statusCode": 200,
      "contentType": "text/html",
      "isHtml": true,
      "body": "<html><body>sobre</body></html>"
    }
  ],
  "findings": []
}
```

O snapshot permanece em memória nesta subfase. Persistência para reuso GEO entra na Fase 4. As regras `Seo.*` (title, canonical, schema) entram na 2.2.

## 7. Fora de escopo desta subfase

- Regras de achado `Seo.*`, PageSpeed, síntese, PDF, rotas HTTP e tela Blazor: subfases 2.2 a 4.
- `BuildSeoReportCommand` e crawl dentro da corrida: subfase 2.3.
- Estrategista digital, vigência e handoff: fases 5 e 6, no módulo Agents.
- Correção do HTML do cliente, injeção de `llms.txt`, crawl autenticado e raspagem de buscador.
