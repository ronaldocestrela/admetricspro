# Especificação Funcional & Técnica: SiteIntelligence (SEO e GEO)

## 1. Visão geral

O bounded context **SiteIntelligence** é o dono dos relatórios de SEO e de GEO (Generative Engine Optimization). Ele mede o site, persiste achados e entrega o relatório que a corrida da plataforma transforma em proposta `Seo` ou `Geo`. A estratégia aprovada permanece em **Agents**, porque o handoff cita proposta desse contexto. Ideias, posts e mídia continuam em **SocialPublishing**. Campanhas e métricas continuam em **Integrations** e **Analytics**.

Os agentes deste módulo produzem relatório e estratégia de correção. Eles não alteram o site, não publicam post e não criam campanha. A aprovação é da agência.

A subfase 1.1 abre os quatro projetos, a composição `AddSiteIntelligenceModule` e as fronteiras de referência. A subfase 1.2 introduz o agregado `SiteReport`, o achado `SiteFinding` e a persistência no schema `siteintel`. A subfase 1.3 liga a corrida `Seo`/`Geo` da plataforma ao relatório e à proposta: o host coordena os dois módulos, o relatório nasce sem crawl e o gate genérico ainda aceita o JSON com `reportId`. A subfase 2.1 entrega o cliente de crawl limitado. A subfase 2.2 entrega as regras determinísticas `Seo.*` e o avaliador sobre o snapshot. A subfase 2.3 fecha a coleta SEO: `BuildSeoReportCommand` crawleia, avalia e persiste o relatório com achados e seção de velocidade. A subfase 3.1 acrescenta a síntese opcional: o modelo redige sumário e plano de ação sobre os achados já calculados. Falha do modelo grava o relatório determinístico com o aviso `Site.SummaryUnavailable`. A subfase 3.2 troca o gate genérico da proposta `Seo` por `SeoProposalGate` e expõe a leitura HTTP do relatório. A subfase 3.3 gera o PDF a partir de template HTML do módulo, grava no bucket de relatórios e serve o arquivo só pela Web API autenticada. A subfase 3.4 mostra o relatório SEO no Blazor: achados por severidade, velocidade, aviso de síntese, geração da corrida e download do PDF pela API. A subfase 4.1 entrega as regras determinísticas `Geo.*` e o avaliador sobre o snapshot. A subfase 4.2 persiste o snapshot do crawl no object storage, reutiliza o snapshot com menos de 24 horas, monta o relatório GEO com síntese opcional, gera o PDF sem a seção de velocidade e registra `GeoProposalGate`. A subfase 4.3 mostra o relatório GEO na mesma página Blazor de relatórios: achados por severidade, `llms.txt` ausente, crawler de IA bloqueado como `Info`, geração da corrida e download do PDF pela API. O relatório GEO diz o que fazer; não edita o site e não injeta `llms.txt`. A subfase 7.1 compara dois relatórios do mesmo kind e workspace: achado que saiu, que entrou e severidade que mudou. A identidade do achado é o par código e URL. A subfase 7.2 não mora neste módulo: o host agenda corridas `Seo` e `Geo` no máximo uma vez por mês civil UTC. O tick não crawleia.

Stack e limites (detalhados no [ADR 0057](../adr/0057-site-intelligence-seo-and-geo.md)):

- `SiteIntelligence.Domain` referencia somente `BuildingBlocks.Domain`.
- `SiteIntelligence.Contracts` referencia somente `BuildingBlocks.Domain` e `BuildingBlocks.Application`.
- `SiteIntelligence.Application` referencia `SiteIntelligence.Domain`, `SiteIntelligence.Contracts` e `BuildingBlocks.Application`. Não referencia `Agents.*`, `SocialPublishing.*`, `Integrations.*`, `Analytics.*` nem `Tenants.*`: dossiê, Brand Voice e corrida entram depois, montados na raiz `WebApi`.
- `SiteIntelligence.Infrastructure` referencia `SiteIntelligence.Application` e `BuildingBlocks.Infrastructure`.
- `WebApi` referencia Application e Infrastructure e chama `AddSiteIntelligenceModule` uma vez. `WebApp` referencia `SiteIntelligence.Contracts` para os DTOs da tela. `WebApp` e `BackofficeApp` não referenciam `SiteIntelligence.Infrastructure` nem `SiteIntelligence.Application`.

`AddSiteIntelligenceModule` registra o pipeline in-process (`AddMessaging`) do assembly `SiteIntelligence.Application`, o `SiteIntelligenceDbContext`, o `ISiteReportRepository`, o `ISiteReportStore`, o `ISiteIntelligenceUnitOfWork`, o `ISiteIntelligenceSchemaMigrator`, o cliente HTTP `ISiteCrawler` (`HttpSiteCrawler`), o extrator `IHtmlPageExtractor` (`AngleSharpHtmlPageExtractor`), o avaliador `ISeoFindingEvaluator`, o avaliador `IGeoFindingEvaluator`, o cliente `IPageSpeedClient` (`HttpPageSpeedClient`, seção `PageSpeed`), o sintetizador `ISeoReportSummarizer` (`HttpSeoReportSummarizer`, seção `SiteAi`), o sintetizador `IGeoReportSummarizer` (`HttpGeoReportSummarizer`, mesmas opções `SiteAi`), o `ISiteCrawlSnapshotRepository`, o `ISiteCrawlSnapshotStore` (`ObjectStoreSiteCrawlSnapshotStore`) e o gerador `ISiteReportPdfGenerator` (`PeachPdfSiteReportPdfGenerator`). `IReportPdfStore` e `IObjectStore` entram por `AddObjectStorage`. Não registra hosted service. O host inclui o assembly de Application na descoberta Wolverine. O host aplica a migração `siteintel` no provisionamento e no startup, depois de `agents`. Master não referencia repositório de SiteIntelligence. `SiteIntelligence.*` não referencia `Agents.*`.

## 2. Catálogo de erros de negócio

Códigos estáveis do módulo. As fábricas da subfase 1.2 emitem `Site.WorkspaceRequired`, `Site.FindingInvalid` e `Site.ReportInvalid`. A subfase 1.3 também emite `Site.ReportInvalid` para `RunId` vazio ou transição de status inválida, e `Site.ReportNotFound` quando o descarte não encontra o relatório da corrida. O migrador emite `Site.ConnectionStringRequired` e `Site.MigrationFailed`. A subfase 2.1 emite `Site.UrlUnreachable`, `Site.SeedUrlInvalid`, `Site.RobotsDisallow`, `Site.HttpError` e o aviso `Site.CrawlLimitExceeded`. A subfase 2.2 emite `Site.PageSpeedUnavailable` quando o adaptador PageSpeed falha; o avaliador converte essa falha em seção `NotMeasured`. A subfase 3.1 emite o aviso `Site.SummaryUnavailable` quando a síntese falha. A subfase 3.3 emite `Site.PdfRenderFailed` quando o template ou o PeachPDF não produz bytes PDF.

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
| `Site.PageSpeedUnavailable` | PageSpeed sem chave, HTTP de erro ou JSON sem métricas. O avaliador marca a seção de velocidade `NotMeasured` e segue. |
| `Site.SummaryUnavailable` | Aviso. Achados determinísticos permanecem quando a síntese falha, a chave `SiteAi` está vazia, o HTTP falha ou o JSON é inválido. A corrida não falha. |
| `Site.PdfRenderFailed` | Template ou PeachPDF não gerou bytes com cabeçalho `%PDF`. A corrida e o JSON do relatório seguem válidos. |
| `Site.ReportNotFound` | Relatório inexistente no workspace, ou corrida sem relatório no descarte. Relatório `Discarded` ou de outro workspace no `GET` do PDF também devolve este código. |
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

A seção de velocidade persiste em `SpeedStatus` (`Measured` ou `NotMeasured`), `SpeedReason` (`None`, `MissingApiKey` ou `ProviderFailed`) e, quando medida, `LcpMilliseconds`, `InpMilliseconds` e `Cls`. Relatório stub ou crawl sem chave PageSpeed nasce `NotMeasured` / `MissingApiKey`.

A síntese persiste em `Summary` (nulo quando indisponível), `Actions` (`FindingCode`, `Effort`, `Impact` em `Low`/`Medium`/`High`), `Warnings` (códigos estáveis) e `SynthesisLanguageTokens`. A síntese não cria achado novo: ação com código ausente da lista de achados é descartada.

O PDF persiste só em `PdfObjectKey`. Relatório novo nasce com chave nula. `AssignPdfObjectKey` exige chave não vazia até 512 caracteres. Os bytes ficam no bucket `admetricspro-reports`.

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

Estes JSON descrevem o modelo persistido. A leitura HTTP entra na subfase 3.2.

JSON da proposta que a corrida `Seo` ou `Geo` materializa:

```json
{"schema":"siteintel.report.v1","reportId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","kind":"Seo"}
```

O gate `SeoProposalGate` entra na subfase 3.2. O gate `GeoProposalGate` entra na subfase 4.2 e exige `kind` `Geo`.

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
| `SpeedStatus` | `nvarchar(16)` | não |
| `SpeedReason` | `nvarchar(32)` | não |
| `LcpMilliseconds` | `float` | sim |
| `InpMilliseconds` | `float` | sim |
| `Cls` | `float` | sim |
| `PdfObjectKey` | `nvarchar(512)` | sim |

Índice não único em `(WorkspaceId, Kind)`. Índice único filtrado `IX_SiteReports_RunId` em `RunId` quando não nulo. A migração `AddSiteReportRunLink` acrescenta `RunId` e `Status` (padrão `Recorded`) no histórico `siteintel.__EFMigrationsHistory`. A migração `AddSiteReportSpeedSection` acrescenta a seção de velocidade (padrão `NotMeasured` / `MissingApiKey`). A migração `AddSiteReportPdfObjectKey` acrescenta `PdfObjectKey`. Sem coluna `varbinary`.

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

### `siteintel.SiteCrawlSnapshots`

Metadados do snapshot. O JSON das páginas, `robots.txt`, `sitemap.xml`, `llms.txt` e achados de coleta fica no bucket `admetricspro-reports`. Sem HTML no SQL e sem coluna `varbinary`. Decisão: [ADR 0062](../adr/0062-site-crawl-snapshot-object-storage.md).

| Coluna | Tipo | Nulo |
| :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | não |
| `WorkspaceId` | `uniqueidentifier` | não |
| `SeedUrl` | `nvarchar(2048)` | não |
| `CapturedAtUtc` | `datetime2` | não |
| `PagesCrawled` | `int` | não |
| `ObjectKey` | `nvarchar(512)` | não |
| `SourceKind` | `nvarchar(16)` | não |
| `SourceRunId` | `uniqueidentifier` | não |

Índice não único em `(WorkspaceId, CapturedAtUtc)`. A migração `AddSiteCrawlSnapshots` cria a tabela. Chave do objeto: `{tenantId:N}/{workspaceId:N}/crawl/{snapshotId:N}.json`. Put do JSON ocorre antes da linha SQL. Falha de put devolve `Storage.WriteFailed` e não grava metadado.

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
    Exec->>Gate: EvaluateAsync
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

O stub da 1.3 não chama crawl nem modelo: `providerCalled: false`, uso zero. A reserva pessimista da 6.1 é liberada. A partir da 2.3 a corrida `Seo` deixa esse stub. A partir da 4.2 a corrida `Geo` também deixa o stub e envia `BuildGeoReportCommand`.

`SiteIntelligence.Application` continua sem `Agents.*`. `Agents.Application` continua sem `SiteIntelligence.*`. Só `WebApi` referencia os dois Application. Sem HTTP novo, sem outbox nova, sem RabbitMQ no handler, sem `varbinary`.

## 6. Coleta limitada (Subfase 2.1)

`ISiteCrawler.CrawlAsync` recebe a URL semente e devolve `Result<SiteCrawlSnapshot>`. A porta fica em `SiteIntelligence.Application`. `HttpSiteCrawler` fica em Infrastructure e usa `HttpClient` tipado com redirect automático desligado. SiteIntelligence não lê o dossiê: o host passa a URI `https` na subfase 2.3.

O coletor busca `/robots.txt`, `/llms.txt`, a home, `/sitemap.xml` e no máximo 25 URLs do sitemap do mesmo host. `/llms.txt` não conta como página HTML. 404 ou corpo ausente deixa `LlmsTxt` nulo e não gera `Site.HttpError`. Se `robots.txt` proíbe `/llms.txt` para `AdMetricsProSiteAudit`, o arquivo não é baixado. Não segue `<a href>` do HTML, não autentica e não envia POST. Redirect só no mesmo host, até 5 saltos. `http` só entra como destino de redirect de semente `https`, ou como semente de loopback no teste de integração com `SiteCrawl:AllowLoopback=true`. `www` e apex são hosts distintos. User-agent de todo request: `AdMetricsProSiteAudit`. No máximo 2 requests simultâneos.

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
| `Pages` | Páginas HTML: URL final, status, Content-Type, corpo truncado e `X-Robots-Tag` quando o header veio na resposta. |
| `RobotsTxt` | Corpo de robots.txt quando HTTP 2xx. |
| `SitemapXml` | Corpo de sitemap.xml quando HTTP 2xx. |
| `LlmsTxt` | Corpo de llms.txt quando HTTP 2xx. Nulo quando ausente, 404 ou bloqueado. |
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
  "llmsTxt": "# Clinica Aurora\n> Consultoria.",
  "pages": [
    {
      "url": "https://cliente.example/",
      "statusCode": 200,
      "contentType": "text/html",
      "isHtml": true,
      "xRobotsTag": null,
      "body": "<html><body>oferta</body></html>"
    },
    {
      "url": "https://cliente.example/sobre",
      "statusCode": 200,
      "contentType": "text/html",
      "isHtml": true,
      "xRobotsTag": null,
      "body": "<html><body>sobre</body></html>"
    }
  ],
  "findings": []
}
```

O snapshot permanece em memória nesta subfase. Persistência para reuso GEO entra na Fase 4.

## 7. Regras de achado SEO (Subfase 2.2)

`ISeoFindingEvaluator.EvaluateAsync` recebe o snapshot da 2.1 e um `SeoRuleContext`. Extrai cada página HTML com `IHtmlPageExtractor`, aplica as regras puras e, se houver chave PageSpeed, mede a home. Devolve `Result<SeoEvaluationResult>` com os achados de coleta já presentes no snapshot mais os achados `Seo.*`, e a seção `Speed`.

A página de oferta é a URL semente: o dossiê só declara `SiteUrl`. O nome do workspace é opcional; sem ele a regra de JSON-LD `Organization`/`LocalBusiness` não dispara. O host injeta `Workspace.Name` na 2.3. SiteIntelligence continua sem ler Agents nem Tenants.

O parser HTML (`AngleSharpHtmlPageExtractor`) fica só na Infrastructure. Os parsers puros de `robots.txt` e `sitemap.xml` vivem na Application para as regras lerem o snapshot sem referenciar Infrastructure. Evidência cita o observado e respeita o teto de 500 caracteres. HTML bruto não entra no achado.

Páginas com status fora de 2xx ou Content-Type que não é HTML não passam pelas regras de title, h1, canonical, schema e mídia. Link interno quebrado só é acusado quando o status 4xx/5xx daquele href já foi coletado (página do snapshot ou `Site.HttpError`). Href fora da amostra não gera fetch novo.

### 7.1 Contexto e tetos

| Campo / teto | Padrão |
| :--- | :--- |
| `OfferPageUrl` | URL semente |
| `WorkspaceName` | nulo |
| `MinVisibleTextChars` | 300 |
| Title | 60 caracteres |
| Meta description | 160 caracteres |
| LCP pobre | acima de 4000 ms |
| INP pobre | acima de 500 ms |
| CLS pobre | acima de 0,25 |

### 7.2 Catálogo `Seo.*`

| Código | Severidade | Quando |
| :--- | :--- | :--- |
| `Seo.OfferNoIndex` | High | `noindex` em meta robots, googlebot ou `X-Robots-Tag` na página de oferta. |
| `Seo.CanonicalMissing` | Medium | Página HTML 2xx sem `link rel=canonical`. |
| `Seo.CanonicalOffHost` | High | Canonical aponta para outro host. |
| `Seo.RobotsBlocksRoot` | Critical | `robots.txt` bloqueia `/` para `*` ou para `AdMetricsProSiteAudit`. |
| `Seo.TitleMissing` | High | Title ausente. |
| `Seo.TitleDuplicate` | Medium | O mesmo title aparece em duas ou mais páginas da amostra. |
| `Seo.TitleTooLong` | Low | Title acima de 60 caracteres. |
| `Seo.MetaDescriptionMissing` | Medium | Meta description ausente. |
| `Seo.MetaDescriptionDuplicate` | Medium | A mesma description aparece em duas ou mais páginas. |
| `Seo.MetaDescriptionTooLong` | Low | Description acima de 160 caracteres. |
| `Seo.H1Missing` | High | Página sem h1. |
| `Seo.H1Multiple` | Medium | Mais de um h1. |
| `Seo.ImageAltMissing` | Medium | `<img>` sem atributo `alt`. `alt=""` conta como presente. |
| `Seo.InternalLinkBroken` | High | Href do mesmo host cujo status coletado é 4xx/5xx. |
| `Seo.OfferTextTooShort` | High | Página de oferta com menos caracteres visíveis que o mínimo. |
| `Seo.JsonLdMissingOnHome` | Medium | Home sem JSON-LD. |
| `Seo.OrganizationNameMismatch` | Medium | `Organization` ou `LocalBusiness` com `name` diferente do workspace, quando o nome foi informado. |
| `Seo.FaqWithoutSchema` | Medium | FAQ visível (texto “FAQ” / “perguntas frequentes” ou bloco com id/class `faq`) sem `@type` `FAQPage`. |
| `Seo.SitemapMissing` | Medium | `SitemapXml` nulo no snapshot. |
| `Seo.SitemapOffHost` | Medium | `<loc>` de outro host. A URL estrangeira não é baixada. |
| `Seo.SitemapUrlHttpError` | High | URL do sitemap na amostra com 4xx/5xx coletado. |
| `Seo.LcpPoor` | High | LCP acima de 4 s. |
| `Seo.InpPoor` | High | INP acima de 500 ms. |
| `Seo.ClsPoor` | High | CLS acima de 0,25. |

### 7.3 Velocidade

Seção `PageSpeed`. Sem `PageSpeed:ApiKey`, `Speed.Status` é `NotMeasured` com motivo `MissingApiKey` e o cliente não abre rede. Com chave, o adaptador chama PageSpeed Insights v5 (`strategy=mobile`, `category=performance`) e mapeia `LARGEST_CONTENTFUL_PAINT_MS`, `INTERACTION_TO_NEXT_PAINT` e `CUMULATIVE_LAYOUT_SHIFT_SCORE`. Percentil de CLS acima de 1 é tratado como centésimos (30 → 0,30). Falha do provedor marca `NotMeasured` / `ProviderFailed` e não falha a avaliação. A chave não entra em evidência, log nem payload.

### 7.4 JSON de exemplo

```json
{
  "findings": [
    {
      "code": "Seo.TitleMissing",
      "severity": "High",
      "url": "https://cliente.example/",
      "evidence": "A página não declara a tag title.",
      "recommendation": "Incluir um title único com até 60 caracteres."
    }
  ],
  "speed": {
    "status": "NotMeasured",
    "reason": "MissingApiKey",
    "metrics": null
  }
}
```

A corrida `Seo` chama este avaliador a partir da 2.3, via `BuildSeoReportCommand`.

## 7.5 Regras de achado GEO (Subfase 4.1)

GEO aqui é Generative Engine Optimization. `IGeoFindingEvaluator.EvaluateAsync` recebe o snapshot (já com `LlmsTxt`) e um `GeoRuleContext`. Extrai cada página HTML com `IHtmlPageExtractor`, aplica as regras puras e devolve `Result<GeoEvaluationResult>` com os achados de coleta mais os achados `Geo.*`. FAQ visível sem schema reutiliza `Seo.FaqWithoutSchema`; o GEO não duplica esse código.

A página de oferta é a URL semente. A marca de referência é `Workspace.Name`, o mesmo sinal de `Seo.OrganizationNameMismatch`. Sem nome de workspace, `Geo.BrandInconsistent` não dispara. O objetivo de geração de leads é o dossiê vigente com `Offer` preenchida: sem `Offer` no contexto, `Geo.FaqMissing` e `Geo.OfferDefinitionMissing` não disparam. SiteIntelligence continua sem ler Agents nem Tenants.

O relatório recomenda correções. Não edita o HTML do cliente, não abre PR e não injeta `llms.txt`. A corrida `Geo` chama este avaliador a partir da 4.2, via `BuildGeoReportCommand`.

### 7.5.1 Contexto e heurísticas

| Campo / heurística | Padrão |
| :--- | :--- |
| `OfferPageUrl` | URL semente |
| `WorkspaceName` | nulo |
| `Offer` | nulo |
| Recorte da oferta | primeiros 500 caracteres visíveis |
| Tokens da oferta | palavras com 4+ letras, comparação sem acento |
| Artigo | `<article>`, JSON-LD `Article`/`BlogPosting`/`NewsArticle`, ou caminho `/blog`, `/artigo`, `/noticias` |
| Contato | caminho com `contato`, `contact`, `fale-conosco` ou `contact-us` |
| Fonte de estatística | `fonte`, `source`, `segundo`, `IBGE` ou `pesquisa` no mesmo bloco |

Marca no `llms.txt`: primeiro heading `#` ou primeira linha não vazia. Grafia da marca na home: `title`, primeiro `h1` e `name` do JSON-LD; dois valores são compatíveis quando iguais ou um contém o outro após normalizar caixa e acento. NAP só é comparado quando home e contato entraram na amostra.

Crawler de IA bloqueado é `Info`. A recomendação pede decisão consciente sobre aquele bot. O texto não manda liberar todos.

### 7.5.2 Catálogo `Geo.*`

| Código | Severidade | Quando |
| :--- | :--- | :--- |
| `Geo.LlmsTxtMissing` | Medium | `LlmsTxt` nulo, 404 ou corpo vazio. |
| `Geo.BrandInconsistent` | Medium | `llms.txt` presente e nome de marca diferente do workspace, quando o nome foi informado. |
| `Geo.AiCrawlerBlocked` | Info | `robots.txt` bloqueia `GPTBot`, `Google-Extended`, `PerplexityBot` ou `ClaudeBot` em `/`. Um achado por bot. |
| `Geo.OfferDefinitionMissing` | High | Menos da metade dos tokens significativos da `Offer` aparece nos primeiros 500 caracteres visíveis da página de oferta. |
| `Geo.AuthorMissing` | Medium | Página de oferta sem autor, byline ou `Organization`/`LocalBusiness` identificável. |
| `Geo.ArticleDateMissing` | Medium | Página com cara de artigo sem data visível nem `datePublished`. |
| `Geo.UnsourcedStatistic` | Low | Percentual no bloco visível da oferta sem menção de fonte no mesmo bloco. |
| `Geo.BrandSpellingDivergent` | Medium | Grafias incompatíveis da marca entre `title`, primeiro `h1` e JSON-LD, quando pelo menos dois valores existem. |
| `Geo.NapInconsistent` | Medium | Home e contato na amostra com nome, telefone ou endereço divergentes. |
| `Geo.FaqMissing` | Medium | Página de oferta sem FAQ visível e contexto com `Offer`. |

FAQ visível sem `FAQPage` continua `Seo.FaqWithoutSchema` (`Medium`).

### 7.5.3 JSON de exemplo

```json
{
  "findings": [
    {
      "code": "Geo.LlmsTxtMissing",
      "severity": "Medium",
      "url": "https://cliente.example/",
      "evidence": "O arquivo llms.txt não foi encontrado na raiz do site.",
      "recommendation": "Publicar llms.txt na raiz descrevendo a marca e a oferta, sem alterar o restante do site por conta própria."
    },
    {
      "code": "Geo.AiCrawlerBlocked",
      "severity": "Info",
      "url": "https://cliente.example/",
      "evidence": "O robots.txt bloqueia o crawler de IA GPTBot na raiz.",
      "recommendation": "Decidir conscientemente se este crawler de IA deve acessar o site."
    }
  ]
}
```

## 8. Comando do relatório SEO (Subfase 2.3)

`BuildSeoReportCommand` (`Result<SiteReport>`) recebe `WorkspaceId`, `RunId`, `SeedUrl`, `WorkspaceName`, `Offer`, `MarketCountry` e `MarketCity` já montados pelo host. SiteIntelligence continua sem ler Agents nem Tenants. O handler valida o contrato, relê o relatório do mesmo `RunId` se já existir, crawleia, avalia, tenta a síntese e grava `crawlRan: true` com os achados, a seção de velocidade e o sumário ou o aviso.

```mermaid
sequenceDiagram
    participant Exec as ExecuteAgentRun
    participant Host as HostAgentRunExecutor
    participant Dossier as IClientDossierRepository
    participant Build as BuildSeoReport
    participant Crawl as ISiteCrawler
    participant Eval as ISeoFindingEvaluator
    participant Sum as ISeoReportSummarizer
    participant Store as ISiteReportStore
    participant Gate as IProposalGate

    Exec->>Host: ExecuteAsync(run Seo)
    Host->>Dossier: revisão vigente
    alt sem dossiê
        Host-->>Exec: Agents.DossierNotFound
    else dossiê vigente
        Host->>Build: SeedUrl, Offer e praça
        Build->>Crawl: CrawlAsync
        alt Site.UrlUnreachable
            Build-->>Host: falha, sem relatório
        else snapshot
            Build->>Eval: EvaluateAsync
            Build->>Sum: achados, oferta e praça
            alt síntese ok
                Sum-->>Build: summary e actions
            else Site.SummaryUnavailable
                Note over Build: achados permanecem
            end
            Build->>Store: grava SiteReport
            Build-->>Host: SiteReport
            Host-->>Exec: JSON com reportId
        end
    end
    Exec->>Gate: EvaluateAsync
```

O host lê `IClientDossierRepository` em vez de `GetClientDossierQuery`, porque essa consulta exige `AgentsRead` e o consumidor de `agents.run.requested.v1` restaura só o tenant. Sem revisão vigente: `Agents.DossierNotFound`, crawl não dispara, `providerCalled: false`. O nome do workspace vem de `GetWorkspaceByIdQuery`; falha ou ausência deixa `WorkspaceName` nulo e a regra de JSON-LD não dispara.

Workspace vazio: `Site.WorkspaceRequired`. `RunId` vazio: `Site.ReportInvalid`. URL semente ausente, relativa ou que não seja `https`: `Site.SeedUrlInvalid`. Host sem resposta: `Site.UrlUnreachable`, sem gravar relatório. Crawl sem página HTML: `Site.ReportInvalid`. Segunda chamada com o mesmo `RunId` devolve o relatório já persistido, não crawleia de novo e não chama o modelo de novo.

Sucesso ou crawl tentado: `providerCalled: true`, `SiteCrawls: 1`. `LanguageTokens` é o uso da síntese (0 se o modelo não rodou). Falha da síntese não falha a corrida. Compensate continua `DiscardSiteReportCommand`. Depois do crawl bem-sucedido, o handler tenta persistir o snapshot. Falha de put do snapshot não falha a corrida SEO; o GEO posterior crawleia de novo.

JSON do relatório determinístico, só com achados, quando a síntese ainda não rodou:



```json
{
  "id": "9b2c1d70-4e5f-4a61-8c3d-2e1f0a9b8c7d",
  "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "kind": "Seo",
  "pagesCrawled": 3,
  "crawlRan": true,
  "speed": {
    "status": "NotMeasured",
    "reason": "MissingApiKey",
    "metrics": null
  },
  "findings": [
    {
      "code": "Seo.TitleMissing",
      "severity": "High",
      "url": "https://cliente.example/",
      "evidence": "A página não declara a tag title.",
      "recommendation": "Incluir um title único com até 60 caracteres."
    }
  ]
}
```

Site limpo devolve `findings: []`.

## 9. Síntese do relatório SEO (Subfase 3.1)

A coleta continua determinística. O modelo de linguagem só redige o sumário e o plano de ação em cima dos achados já calculados. A síntese **não cria achado novo**.

`ISeoReportSummarizer` recebe só:

- achados (`code`, `severity`, `url`, `evidence`, `recommendation`);
- oferta do dossiê;
- país e cidade da praça.

Não recebe HTML bruto, chave, connection string nem prompt persistido. O host monta oferta e praça a partir do dossiê vigente.

JSON que o modelo deve devolver:

```json
{
  "summary": "A home perde indexação por title ausente; a oferta precisa de texto visível.",
  "actions": [
    { "findingCode": "Seo.TitleMissing", "effort": "Low", "impact": "High" }
  ]
}
```

Filtro na Application, depois do parse:

- `findingCode` ausente da lista de achados: a ação é descartada.
- `effort` ou `impact` fora de `Low`, `Medium` e `High`: a ação é descartada.
- no máximo uma ação por código presente.
- `summary` vazio ou acima de 2000 caracteres: trata como falha do modelo.

Falha do modelo, chave `SiteAi` vazia, HTTP de erro, timeout ou JSON inválido: o relatório determinístico permanece `Recorded`, `summary` fica nulo, `actions` fica vazio e `warnings` contém `Site.SummaryUnavailable`. A corrida não falha.

Tokens: se o provedor devolve `usage.total_tokens`, o relatório grava esse valor limitado a 8000. Sem chamada ao modelo, tokens 0.

Opções `SiteAi` (`BaseUrl`, `Model`, `ApiKey`, `Temperature` padrão 0.2, `MaxTokens`, `TimeoutSeconds`) são independentes de `SocialAi`. A chave vive em `.env` (`SiteAi__ApiKey`). Sem chave, o adaptador não chama a rede.

A flag `agents.seo` já impede a corrida `Seo` quando desligada. Esta subfase não cria flag extra.

JSON do relatório com síntese:

```json
{
  "id": "9b2c1d70-4e5f-4a61-8c3d-2e1f0a9b8c7d",
  "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "kind": "Seo",
  "pagesCrawled": 3,
  "crawlRan": true,
  "summary": "A home perde indexação por title ausente.",
  "warnings": [],
  "actions": [
    { "findingCode": "Seo.TitleMissing", "effort": "Low", "impact": "High" }
  ],
  "findings": [
    {
      "code": "Seo.TitleMissing",
      "severity": "High",
      "url": "https://cliente.example/",
      "evidence": "A página não declara a tag title.",
      "recommendation": "Incluir um title único com até 60 caracteres."
    }
  ]
}
```

JSON quando a síntese falha:

```json
{
  "summary": null,
  "warnings": ["Site.SummaryUnavailable"],
  "actions": [],
  "findings": [
    { "code": "Seo.TitleMissing", "severity": "High" }
  ]
}
```

A proposta da corrida continua `{"schema":"siteintel.report.v1","reportId":"...","kind":"Seo"}`. O gate e a leitura HTTP entram na subfase 3.2.

## 10. Proposta SEO e leitura HTTP (Subfase 3.2)

`IProposalGate.EvaluateAsync` é a porta. O host registra `SeoProposalGate` só para `AgentKind.Seo`. `Agents.Application` continua sem referenciar SiteIntelligence. O gate lê `ISiteReportRepository` no banco do tenant.

O JSON candidato precisa ser objeto com `schema` `siteintel.report.v1`, `kind` `Seo` e `reportId` GUID. O relatório precisa existir, ser `Seo`, não estar `Discarded` e ter a seção de indexação preenchida:

- `measured`: `crawlRan = true` e `pagesCrawled >= 1`, inclusive site limpo com `findings: []`;
- ou lista de achados de indexação (`Seo.OfferNoIndex`, `Seo.CanonicalMissing`, `Seo.CanonicalOffHost`, `Seo.RobotsBlocksRoot`).

Stub com `crawlRan: false`, relatório GEO, `reportId` inexistente ou schema inválido devolve `Agents.ProposalInvalid`. A corrida falha e o host descarta o relatório. Síntese ausente (`Site.SummaryUnavailable`) não recusa o gate. Relatório válido permanece `Recorded`. A proposta nasce `PendingApproval`.

Leitura, com JWT Tenant e `agents.read` no workspace:

| Rota | Sucesso | Falhas |
| :--- | :--- | :--- |
| `GET /api/v1/site-reports/{id}?workspaceId=` | 200 com o relatório | 400 `Site.WorkspaceRequired`; 401; 403; 404 `Site.ReportNotFound` |
| `GET /api/v1/site-reports?workspaceId=&kind=Seo` | 200 com a lista, mais recente primeiro | 400 `Site.WorkspaceRequired` ou `Site.ReportInvalid`; 401; 403 |
| `GET /api/v1/site-reports?workspaceId=&kind=Geo` | 200 com a lista GEO, inclusive `Geo.LlmsTxtMissing` | 400 `Site.WorkspaceRequired` ou `Site.ReportInvalid`; 401; 403 |
| `GET /api/v1/site-reports/{id}/diff?against=&workspaceId=` | 200 com `entered`, `exited` e `severityChanged` | 400 `Site.WorkspaceRequired` ou `Site.ReportInvalid`; 401; 403; 404 `Site.ReportNotFound` |

Relatório de outro workspace ou `Discarded` devolve `Site.ReportNotFound`. A lista omite `Discarded`. `kind` exige o nome do enum, sem ignorar maiúsculas. O JSON inclui `pdfAvailable`. O download do PDF entra na subfase 3.3.

JSON de retorno `Result` de um relatório com síntese indisponível:

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "id": "9b2c1d70-4e5f-4a61-8c3d-2e1f0a9b8c7d",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "kind": "Seo",
    "status": "Recorded",
    "runId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "pagesCrawled": 3,
    "crawlRan": true,
    "createdAtUtc": "2026-12-28T00:00:00Z",
    "summary": null,
    "warnings": ["Site.SummaryUnavailable"],
    "actions": [],
    "findings": [
      {
        "id": "1a2b3c4d-5e6f-4789-8abc-def012345678",
        "code": "Seo.TitleMissing",
        "severity": "High",
        "url": "https://cliente.example/",
        "evidence": "A home não declara a tag title.",
        "recommendation": "Incluir um title único com até 60 caracteres."
      }
    ],
    "speed": {
      "status": "NotMeasured",
      "reason": "MissingApiKey",
      "lcpMilliseconds": null,
      "inpMilliseconds": null,
      "cls": null
    },
    "pdfAvailable": false
  }
}
```

O DTO não inclui HTML, prompt nem segredo. `pdfAvailable` é verdadeiro quando `PdfObjectKey` está preenchida. A tela da subfase 3.4 lê este JSON.

## 11. PDF do relatório SEO (Subfase 3.3)

Decisão: [ADR 0061](../adr/0061-site-report-html-pdf.md). Storage: [object-storage.md](object-storage.md).

`BuildSeoReportCommand` continua gravando o relatório determinístico sem chave. Em seguida o host envia `GenerateSiteReportPdfCommand`. O comando carrega o relatório não descartado; se a chave já existe, devolve sucesso idempotente. Senão monta o HTML do template do módulo, converte com PeachPDF, faz put em `{tenantId:N}/{workspaceId:N}/{reportId:N}.pdf` e só então grava `PdfObjectKey`.

Put falho devolve `Storage.WriteFailed`. `PdfObjectKey` permanece nulo. `GET` JSON e a proposta `PendingApproval` seguem válidos. A corrida `Seo` não falha por causa do PDF. Commit SQL falho depois do put apaga o objeto. Replay do mesmo `RunId` tenta de novo a geração se a chave ainda estiver nula. `DiscardSiteReport` apaga o objeto quando a chave existe.

O template inclui capa, velocidade (`NotMeasured` explícito), sumário ou o aviso `Site.SummaryUnavailable`, ações e achados por severidade. Evidência e recomendação são escapadas. Sem script, sem URL de storage e sem HTML do site auditado. Relatório `Geo` omite a seção Velocidade.

Download, com JWT Tenant e `agents.read` no workspace:

| Rota | Sucesso | Falhas |
| :--- | :--- | :--- |
| `GET /api/v1/site-reports/{id}/pdf?workspaceId=` | 200 `application/pdf` | 400 `Site.WorkspaceRequired`, `Storage.WriteFailed` ou `Site.PdfRenderFailed`; 401; 403; 404 `Site.ReportNotFound` ou `Storage.ObjectNotFound` |

Sem chave, a consulta tenta gerar uma vez. Relatório de outro workspace ou `Discarded` devolve `Site.ReportNotFound`. O browser não recebe endpoint do storage nem URL pré-assinada.

## 12. UI — relatório SEO (Subfase 3.4)

A agência lê o relatório SEO no Blazor. A página `SiteReportPage` fala só com `IAgentsClient` e `ISiteReportsClient` (`WebApp.Services.SiteIntelligence`), que chamam a Web API. Não há `DbContext`, `ICommandBus` de persistência, SDK de modelo, PeachPDF nem storage no frontend. Aprovar ou recusar a proposta continua no estúdio da plataforma. O kind GEO usa a mesma página (seção 16).

| Rota | Quando |
| :--- | :--- |
| `/workspaces/{workspaceId}/site-reports/seo` | Abre o relatório daquele workspace e torna o workspace ativo na sessão. |
| `/site-reports/seo` | Atalho da barra lateral («Relatório SEO», seção Inteligência & Otimização). Usa o workspace já selecionado. |

Sem workspace selecionado, a página pede a seleção na barra lateral e não consulta a API.

### Fluxo

1. Lê o dossiê vigente, a lista `GET /api/v1/site-reports?workspaceId=&kind=Seo` e as propostas pendentes.
2. Sem dossiê (`Agents.DossierNotFound`), mostra o estado vazio e o atalho para `/workspaces/{workspaceId}/agents/dossier`. O botão **Gerar relatório** fica desligado.
3. Com relatório, mostra sumário quando houver, a seção de velocidade, o PDF quando `pdfAvailable` e os achados agrupados por severidade (`Critical`, `High`, `Medium`, `Low`, `Info`), com código, evidência e recomendação.
4. Lista vazia de achados é site limpo, não erro. Lista vazia de relatórios convida a gerar o primeiro.
5. **Gerar relatório** envia `POST /api/v1/agents/runs` com `agentKind` `Seo` e `inputHash` `seo-v{versão}` (o hífen evita o separador `:`). A página monta `AgentRunStatusPanel` e acompanha o `runId` a cada 2 segundos.
6. `Succeeded`: lista de novo os relatórios `Seo`, escolhe o item com o mesmo `runId` e lê `GET /api/v1/site-reports/{id}?workspaceId=`. `AgentRunDto` não traz `reportId`.
7. `Failed`: mostra `failureCode` (por exemplo `Site.UrlUnreachable`) e libera nova tentativa.
8. **Baixar PDF** chama `GET /api/v1/site-reports/{id}/pdf?workspaceId=`. O browser não recebe endpoint do storage nem URL pré-assinada.
9. Proposta `Seo` pendente aponta para o estúdio. Aprovar não altera o site.
10. Com dois ou mais relatórios, o seletor **Comparar com relatório anterior** chama `GET /api/v1/site-reports/{id}/diff?against=&workspaceId=` e mostra os três grupos.

```mermaid
sequenceDiagram
    participant Page as SiteReportPage
    participant Agents as IAgentsClient
    participant Reports as ISiteReportsClient
    participant Api as WebApi

    Page->>Agents: GetClientDossierAsync
    Page->>Reports: ListSiteReportsAsync kind Seo
    Page->>Agents: EnqueueAgentRunAsync Seo
    Agents->>Api: POST /api/v1/agents/runs
    Api-->>Page: runId
    loop a cada 2s
        Page->>Agents: GetAgentRunAsync
    end
    Page->>Reports: ListSiteReportsAsync
    Page->>Reports: GetSiteReportAsync
    opt pdfAvailable
        Page->>Reports: DownloadSiteReportPdfAsync
        Reports->>Api: GET /api/v1/site-reports/id/pdf
    end
```

### Estados

| Estado | O que a tela faz |
| :--- | :--- |
| Sem workspace | Pede a seleção e não consulta a API. |
| Dossiê ausente | Alerta, link para o formulário e botão gerar desligado. |
| Sem relatório | Convite para gerar o primeiro. |
| `NotMeasured` | A seção de velocidade mostra `NotMeasured` e o motivo (`MissingApiKey` ou `ProviderFailed`). |
| `Site.SummaryUnavailable` | Aviso visível. Os achados determinísticos permanecem. |
| Site limpo | Texto de nenhum achado. Não trata como erro. |
| Carga, enqueue, corrida ou PDF com falha | Alerta com o código estável e a descrição, inclusive `Agents.AgentDisabled`, `Agents.QuotaExceeded`, `Agents.RunInProgress`, `Site.UrlUnreachable`, `Site.ReportNotFound`, `Storage.WriteFailed`, `Site.PdfRenderFailed` e `Auth.Forbidden`. |

### Permissões por ação

A tela não replica a matriz de papéis. Os botões ficam visíveis; a API devolve `Auth.Forbidden` quando falta permissão. Flags `agents.studio` ou `agents.seo` desligadas devolvem `Agents.AgentDisabled` no enqueue.

| Ação | Permissão |
| :--- | :--- |
| Abrir a tela, ler relatório, comparar achados e baixar PDF | `agents.read` |
| Gerar relatório | `agents.runs.write` |
| Aprovar ou recusar a proposta | `agents.proposal.decide` (somente no estúdio) |

### Erros de borda do cliente HTTP

`Site.InvalidResponse`, `Site.NetworkError` e `Site.WorkspaceRequired` quando o workspace é vazio. Identificador de relatório vazio devolve `Site.ReportNotFound` sem chamar a API.

## 13. Snapshot do crawl (Subfase 4.2)

`ISiteCrawlSnapshotStore` grava o JSON no bucket de relatórios e os metadados em `siteintel.SiteCrawlSnapshots`. A porta vive na Application. A implementação `ObjectStoreSiteCrawlSnapshotStore` vive na Infrastructure e chama `IObjectStore`. Sem `AWSSDK` no módulo.

`BuildSeoReportCommand` persiste o snapshot depois do crawl bem-sucedido. Falha de put não falha a corrida SEO.

Reuso GEO: último snapshot do workspace com `CapturedAtUtc` há menos de 24 horas (`TimeProvider`) e `SeedUrl` igual à semente atual. Snapshot ausente, expirado, URL diferente, objeto sumido ou JSON inválido dispara `ISiteCrawler`. GEO que crawleia também persiste o snapshot.

## 14. Relatório e proposta GEO (Subfase 4.2)

`BuildGeoReportCommand` (`Result<BuildGeoReportResult>`) recebe `WorkspaceId`, `RunId`, `SeedUrl`, `WorkspaceName`, `Offer`, `MarketCountry` e `MarketCity` já montados pelo host. O resultado traz o relatório e o flag `CrawlPerformed`. Reuso liquida `SiteCrawls: 0`. Crawl real liquida `SiteCrawls: 1`.

```mermaid
sequenceDiagram
    participant Host as HostAgentRunExecutor
    participant Build as BuildGeoReport
    participant Snap as ISiteCrawlSnapshotStore
    participant Crawl as ISiteCrawler
    participant Eval as IGeoFindingEvaluator
    participant Sum as IGeoReportSummarizer
    participant Store as ISiteReportStore
    participant Pdf as GenerateSiteReportPdf
    participant Gate as GeoProposalGate

    Host->>Build: SeedUrl Offer WorkspaceName
    Build->>Snap: ultimo snapshot do workspace
    alt snapshot menor que 24h e mesma semente
        Snap-->>Build: SiteCrawlSnapshot
    else sem snapshot reutilizavel
        Build->>Crawl: CrawlAsync
        Build->>Snap: persiste JSON
    end
    Build->>Eval: regras Geo
    Build->>Sum: achados e dossie
    Build->>Store: SiteReport Geo
    Host->>Pdf: melhor esforco
    Host->>Gate: siteintel.report.v1
```

Sem dossiê no host: `Agents.DossierNotFound`, sem crawl. `Site.UrlUnreachable` falha a corrida e não grava relatório. Mesmo `RunId` é idempotente e devolve `CrawlPerformed: false`. GEO não mede PageSpeed: a seção permanece `NotMeasured`.

`IGeoReportSummarizer` recebe só achados e metadados do dossiê. O JSON do modelo é o mesmo da 3.1. O sanitizer descarta código inventado. Falha do modelo, chave vazia ou JSON inválido grava o relatório determinístico com `Site.SummaryUnavailable`.

`GeoProposalGate` exige `schema` `siteintel.report.v1`, `kind` `Geo`, relatório existente, kind `Geo`, não `Discarded`, `crawlRan` e `pagesCrawled >= 1`. Site limpo passa. Síntese ausente passa. Stub com `crawlRan: false`, relatório SEO ou schema inválido devolve `Agents.ProposalInvalid`. A flag `agents.geo` desligada devolve `Agents.AgentDisabled` no enqueue.

JSON do relatório GEO com `llms.txt` ausente:

```json
{
  "id": "9b2c1d70-4e5f-4a61-8c3d-2e1f0a9b8c7d",
  "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "kind": "Geo",
  "pagesCrawled": 1,
  "crawlRan": true,
  "summary": null,
  "warnings": ["Site.SummaryUnavailable"],
  "actions": [],
  "findings": [
    {
      "code": "Geo.LlmsTxtMissing",
      "severity": "Medium",
      "url": "https://cliente.example/",
      "evidence": "O arquivo llms.txt não foi encontrado na raiz do site.",
      "recommendation": "Publicar llms.txt na raiz descrevendo a marca e a oferta."
    }
  ],
  "speed": {
    "status": "NotMeasured",
    "reason": "MissingApiKey",
    "metrics": null
  }
}
```

JSON da proposta:

```json
{"schema":"siteintel.report.v1","reportId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","kind":"Geo"}
```

O PDF GEO usa o mesmo bucket e a mesma chave `{tenantId:N}/{workspaceId:N}/{reportId:N}.pdf`. Falha de PDF não falha a corrida. As rotas `GET` já aceitam `kind=Geo`.

## 15. Fora de escopo desta subfase

- Estrategista digital, vigência e handoff já entregues nas fases 5 e 6, no módulo Agents ([agents.md](agents.md), ADR 0063).
- Correção do HTML do cliente, injeção de `llms.txt`, crawl autenticado e raspagem de buscador.
- Diff de sumário, PDF, velocidade ou estratégia. A subfase 7.1 compara só achados.
- Agenda mensal: o host enfileira `Seo` e `Geo`; este módulo não registra hosted service.

## 16. UI — relatório GEO (Subfase 4.3)

A mesma página `SiteReportPage` ganha o kind GEO. GEO aqui é Generative Engine Optimization. A tela lista achados, gera a corrida e baixa o PDF. Não edita o site e não injeta `llms.txt`. Aprovar ou recusar a proposta `Geo` continua no estúdio.

| Rota | Quando |
| :--- | :--- |
| `/workspaces/{workspaceId}/site-reports/geo` | Abre o relatório GEO daquele workspace e torna o workspace ativo na sessão. |
| `/site-reports/geo` | Atalho da barra lateral («Relatório GEO», seção Inteligência & Otimização). Usa o workspace já selecionado. |

O seletor SEO | GEO na página navega entre as rotas irmãs. Sem workspace selecionado, a página pede a seleção e não consulta a API.

### Fluxo

1. Lê o dossiê vigente, a lista `GET /api/v1/site-reports?workspaceId=&kind=Geo` e as propostas pendentes.
2. Sem dossiê (`Agents.DossierNotFound`), mostra o estado vazio e o atalho para o formulário. **Gerar relatório** fica desligado.
3. Com relatório, mostra sumário quando houver, o PDF quando `pdfAvailable` e os achados agrupados por severidade. A seção de velocidade não aparece: GEO não mede PageSpeed.
4. `Geo.LlmsTxtMissing` aparece no grupo `Medium`, com código, evidência e recomendação.
5. `Geo.AiCrawlerBlocked` aparece no grupo `Info`. Não vira alerta de erro da tela.
6. Lista vazia de achados é site limpo. Lista vazia de relatórios convida a gerar o primeiro GEO.
7. **Gerar relatório** envia `POST /api/v1/agents/runs` com `agentKind` `Geo` e `inputHash` `geo-v{versão}`. A página acompanha o `runId` com `AgentRunStatusPanel`.
8. `Succeeded`: lista de novo os relatórios `Geo`, escolhe o item com o mesmo `runId` e lê o detalhe. `Failed`: mostra `failureCode` e libera nova tentativa.
9. **Baixar PDF** chama o `GET` autenticado. O browser não recebe endpoint do storage.
10. Proposta `Geo` pendente aponta para o estúdio.
11. Com dois ou mais relatórios GEO, o mesmo seletor compara achados com `GET /api/v1/site-reports/{id}/diff`.

```mermaid
sequenceDiagram
    participant Page as SiteReportPage
    participant Agents as IAgentsClient
    participant Reports as ISiteReportsClient
    participant Api as WebApi

    Page->>Agents: GetClientDossierAsync
    Page->>Reports: ListSiteReportsAsync kind Geo
    Page->>Agents: EnqueueAgentRunAsync Geo
    Agents->>Api: POST /api/v1/agents/runs
    Api-->>Page: runId
    loop a cada 2s
        Page->>Agents: GetAgentRunAsync
    end
    Page->>Reports: ListSiteReportsAsync
    Page->>Reports: GetSiteReportAsync
    opt pdfAvailable
        Page->>Reports: DownloadSiteReportPdfAsync
        Reports->>Api: GET /api/v1/site-reports/id/pdf
    end
```

### Estados

| Estado | O que a tela faz |
| :--- | :--- |
| Sem workspace | Pede a seleção e não consulta a API. |
| Dossiê ausente | Alerta, link para o formulário e botão gerar desligado. |
| Sem relatório | Convite para gerar o primeiro GEO. |
| `Geo.LlmsTxtMissing` | Achado `Medium` visível no grupo de severidade. |
| `Geo.AiCrawlerBlocked` | Achado `Info` visível. Não trata como erro da tela. |
| `Site.SummaryUnavailable` | Aviso visível. Os achados determinísticos permanecem. |
| Site limpo | Texto de nenhum achado. Não trata como erro. |
| Carga, enqueue, corrida ou PDF com falha | Alerta com o código estável e a descrição, inclusive `Agents.AgentDisabled`, `Agents.QuotaExceeded`, `Agents.RunInProgress`, `Site.UrlUnreachable`, `Site.ReportNotFound` e `Auth.Forbidden`. |

### Permissões por ação

A tela não replica a matriz de papéis. Os botões ficam visíveis; a API devolve `Auth.Forbidden` quando falta permissão. Flags `agents.studio` ou `agents.geo` desligadas devolvem `Agents.AgentDisabled` no enqueue.

| Ação | Permissão |
| :--- | :--- |
| Abrir a tela, ler relatório, comparar achados e baixar PDF | `agents.read` |
| Gerar relatório | `agents.runs.write` |
| Aprovar ou recusar a proposta | `agents.proposal.decide` (somente no estúdio) |

## 17. Diff de achados (roadmap 01, subfase 7.1)

`SiteReportDiff.Compare` confronta dois relatórios do mesmo workspace e kind. A chave do achado é `(Code, Url)`; URL nula identifica achado do site. O GUID do achado não entra. Pares repetidos casam pela ordem de aparição. Mudança só de evidência ou recomendação, com a mesma severidade, não entra nas três listas.

`GET /api/v1/site-reports/{id}/diff?against={againstId}&workspaceId=` exige JWT Tenant e `agents.read`. `{id}` é o relatório atual; `against` é a referência. Relatório `Discarded`, inexistente ou de outro workspace: `Site.ReportNotFound`. `against` vazio ou kinds diferentes: `Site.ReportInvalid`. Comparar o relatório consigo mesmo devolve as três listas vazias. A consulta não crawleia, não gera PDF e não altera o site.

JSON de exemplo:

```json
{
  "isSuccess": true,
  "isFailure": false,
  "error": { "code": "", "description": "", "type": 0 },
  "value": {
    "reportId": "9b2c1d70-4e5f-4a61-8c3d-2e1f0a9b8c7d",
    "againstReportId": "1a2b3c4d-5e6f-4789-8abc-def012345678",
    "workspaceId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "kind": "Seo",
    "entered": [
      {
        "id": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
        "code": "Seo.MetaDescriptionMissing",
        "severity": "Medium",
        "url": "https://cliente.example/",
        "evidence": "A home não declara meta description.",
        "recommendation": "Incluir meta description com até 160 caracteres."
      }
    ],
    "exited": [
      {
        "id": "bbbbbbbb-cccc-dddd-eeee-ffffffffffff",
        "code": "Seo.TitleMissing",
        "severity": "High",
        "url": "https://cliente.example/",
        "evidence": "A home não declara a tag title.",
        "recommendation": "Incluir um title único com até 60 caracteres."
      }
    ],
    "severityChanged": [
      {
        "id": "cccccccc-dddd-eeee-ffff-000000000000",
        "code": "Seo.H1Missing",
        "url": "https://cliente.example/oferta",
        "previousSeverity": "Low",
        "currentSeverity": "High",
        "evidence": "A página de oferta não declara h1.",
        "recommendation": "Incluir um h1 único."
      }
    ]
  }
}
```

| Código | HTTP | Quando |
| :--- | :---: | :--- |
| `Auth.Unauthorized` | 401 | JWT ausente ou inválido |
| `Auth.Forbidden` | 403 | Sem `agents.read` ou fora da carteira |
| `Site.WorkspaceRequired` | 400 | `workspaceId` vazio |
| `Site.ReportInvalid` | 400 | `against` vazio ou kinds diferentes |
| `Site.ReportNotFound` | 404 | Relatório inexistente, `Discarded`, de outro workspace, ou `{id}` vazio |

## 18. Recorrência mensal (roadmap 01, subfase 7.2)

A comparação desta spec é consulta. A recorrência vive em Agents e no host: `SiteAuditScheduleWorker` enfileira `Seo` e `Geo` com hash `seo-m{yyyyMM}` / `geo-m{yyyyMM}` quando há dossiê vigente e as flags `agents.studio` + `agents.seo` / `agents.geo`. No máximo uma corrida `Succeeded` por kind, workspace e mês civil UTC. `Failed` pode nascer tentativa nova no tick seguinte. O tick não chama `BuildSeoReportCommand` nem `BuildGeoReportCommand`. A estratégia não é reagendada sozinha. Detalhe em [agents.md](agents.md) e [ADR 0064](../adr/0064-monthly-site-audit-schedule.md).
