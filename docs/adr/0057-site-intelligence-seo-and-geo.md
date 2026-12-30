# 0057 — Bounded context SiteIntelligence para relatórios de SEO e GEO

## Status

Aceito em 2026-12-25.

## Contexto

O roadmap 01 introduz três agentes de diagnóstico e direção: analista de SEO, analista de GEO (Generative Engine Optimization) e estrategista digital. Dossiê, corrida, proposta e aprovação já pertencem ao bounded context Agents ([ADR 0055](0055-agents-studio-bounded-context.md)). Os relatórios do site precisam de um dono próprio: achados tipados, crawl limitado e síntese opcional. A estratégia aprovada continua em Agents, porque o handoff da plataforma cita proposta desse contexto.

O monólito modular já adota database-per-tenant ([ADR 0002](0002-database-per-tenant-strategy.md)), mediador in-process Wolverine ([ADR 0056](0056-wolverine-in-process-mediator.md)), outbox transacional ([ADR 0052](0052-rabbitmq-integration-events-and-transactional-outbox.md)), object storage ([ADR 0053](0053-minio-object-storage.md)) e frontend estritamente via API ([ADR 0020](0020-zero-direct-db-access-frontend-api-client.md)). SiteIntelligence não lê `AgentsDbContext`, `SocialPublishingDbContext` nem o cofre OAuth.

O número 0056 já registra o mediador Wolverine. Este ADR usa o próximo número livre.

## Decisão

1. **Novo bounded context `SiteIntelligence`** com quatro assemblies: `Domain`, `Contracts`, `Application` e `Infrastructure`, registrados na solution sob a pasta `Modules/SiteIntelligence` e compostos pela `WebApi` (Application + Infrastructure apenas). `WebApp` e `BackofficeApp` **não** referenciam `SiteIntelligence.Infrastructure`. Na subfase 3.4 o `WebApp` referencia `SiteIntelligence.Contracts` para os DTOs da tela e continua sem Application.

2. **Limites de referência:**
   - `Domain`: somente `BuildingBlocks.Domain`; sem EF Core, ASP.NET Core, MassTransit, `RabbitMQ.Client`, AWSSDK ou `*.Infrastructure`.
   - `Contracts`: somente `BuildingBlocks.Domain` e `BuildingBlocks.Application`.
   - `Application`: `Domain`, `Contracts` e `BuildingBlocks.Application`; sem `SiteIntelligence.Infrastructure`, `WebApi`, `Agents.*`, `SocialPublishing.*`, `Integrations.*`, `Analytics.*`, `Tenants.*` ou qualquer `*.Infrastructure`. Dossiê, Brand Voice e status da corrida entram depois, montados na raiz `WebApi`.
   - `Infrastructure`: `Application` e `BuildingBlocks.Infrastructure`. Sem AWSSDK. O PDF usa `IReportPdfStore` / `IObjectStore`; PeachPDF fica só nesta camada.

3. **Composição:** `AddSiteIntelligenceModule(IServiceCollection, IConfiguration)` registra `AddMessaging` no assembly `SiteIntelligence.Application`, o `SiteIntelligenceDbContext`, o `ISiteReportRepository`, o `ISiteReportStore`, o `ISiteIntelligenceUnitOfWork`, o `ISiteIntelligenceSchemaMigrator`, o `ISiteCrawler` (`HttpSiteCrawler`, `HttpClient` tipado, seção `SiteCrawl`), o `IHtmlPageExtractor`, o `ISeoFindingEvaluator`, o `IGeoFindingEvaluator`, o `IPageSpeedClient` (`HttpPageSpeedClient`, seção `PageSpeed`), o `ISeoReportSummarizer` (`HttpSeoReportSummarizer`, seção `SiteAi`, separada de `SocialAi`) e o `ISiteReportPdfGenerator` (`PeachPdfSiteReportPdfGenerator`). Uma única chamada em `Program.cs`. O handler HTTP futuro não publica no broker antes de `CommitAsync`. Depois dos dois `Add*Module`, o host faz `RemoveAll<IAgentRunExecutor>()` e registra `HostAgentRunExecutor`. Na subfase 3.2 o host também substitui `IProposalGateRegistry` para o kind `Seo` usar `SeoProposalGate`. Na subfase 4.2 o kind `Geo` passa a `GeoProposalGate`, e a corrida `Geo` envia `BuildGeoReportCommand`. A corrida `Seo` passa a `BuildSeoReportCommand` na subfase 2.3 e ganha síntese opcional na 3.1. A composição da 4.2 também registra `IGeoReportSummarizer`, `ISiteCrawlSnapshotRepository` e `ISiteCrawlSnapshotStore`.

4. **Persistência:** dados do módulo no SQL Server do tenant, schema `siteintel`, tabelas `SiteReports` e `SiteFindings`, histórico exclusivo `siteintel.__EFMigrationsHistory`. A subfase 2.3 acrescenta em `SiteReports` a seção de velocidade (`SpeedStatus`, `SpeedReason`, `LcpMilliseconds`, `InpMilliseconds`, `Cls`). A subfase 3.1 acrescenta `Summary`, `WarningsJson`, `SynthesisLanguageTokens` e a tabela `SiteReportActions`. A subfase 3.3 acrescenta `PdfObjectKey` (`nvarchar(512)`, nulo). A subfase 4.2 acrescenta `SiteCrawlSnapshots` (metadados; JSON no bucket de relatórios, [ADR 0062](0062-site-crawl-snapshot-object-storage.md)). Sem coluna `varbinary`. O host aplica `MigrateAsync` no provisionamento e no startup, depois de `agents`. Master não referencia repositório de SiteIntelligence. Isolamento por database-per-tenant.

5. **Orquestração com Agents (subfase 1.3):** SiteIntelligence não referencia Agents. `Agents.Application` não referencia SiteIntelligence. O consumidor de `agents.run.requested.v1` continua traduzindo `tenantId` + `runId` para `ExecuteAgentRunCommand`; o despacho por `AgentKind` ocorre no executor do host. Na 1.3, `Seo` e `Geo` enviavam `RecordSiteReportCommand` via `ICommandBus`, gravavam `SiteReport` com `RunId` e `Status` `Recorded`, e devolviam JSON `siteintel.report.v1` com `reportId`. O gate da plataforma materializa a proposta. Relatório e proposta não compartilham `DbContext`: o relatório commita no schema `siteintel` antes do gate. Se o gate recusar, `ExecuteAgentRun` chama `CompensateAsync` e o host envia `DiscardSiteReportCommand` (`Discarded`). Retry de corrida `Running` reusa o relatório do mesmo `RunId`. `Strategist`, social e pagos permanecem no agente falso. O stub da 1.3 não chama crawl nem modelo.

6. **Coleta e modelo:** a subfase 2.1 introduz crawl determinístico e limitado. `ISiteCrawler` vive na Application; o HTTP e a recusa de host privado vivem na Infrastructure. Os parsers puros de `robots.txt` e `sitemap.xml` passaram para a Application na 2.2, para as regras lerem o snapshot sem referenciar Infrastructure. Application continua sem `Agents.*` e sem `HttpClient` concreto. Tetos: 25 páginas HTML, 25 URLs de sitemap do mesmo host, 2 requests simultâneos, timeout 10 s, corpo 1 MiB, user-agent `AdMetricsProSiteAudit`. Home sem resposta falha com `Site.UrlUnreachable`. O modelo de linguagem, nas fases seguintes, só redige sumário e plano de ação sobre achados já calculados. Falha do modelo não derruba o relatório determinístico.

7. **Regras SEO (subfase 2.2):** cada grupo de achado é classe pura na Application. O HTML é extraído atrás de `IHtmlPageExtractor`; AngleSharp fica só na Infrastructure (pacote ≥ 1.5.0). PageSpeed é porta opcional: sem chave a seção fica `NotMeasured`. A página de oferta é a URL semente. O nome do workspace entra pelo contexto, não por leitura de Tenants.

8. **Comando SEO (subfase 2.3):** `BuildSeoReportCommand` orquestra crawler, avaliador e persistência, e devolve `Result<SiteReport>`. O host lê o dossiê vigente por `IClientDossierRepository` (o consumidor não tem JWT para `GetClientDossierQuery`) e o nome do workspace por `GetWorkspaceByIdQuery`, depois envia o comando com `SeedUrl` e `WorkspaceName`. Sem dossiê: `Agents.DossierNotFound`, sem crawl. A seção de velocidade persiste no relatório. A partir da 4.2 o handler também tenta persistir o snapshot; falha de put não falha a corrida SEO.

9. **Síntese SEO (subfase 3.1):** `ISeoReportSummarizer` vive na Application e recebe só achados e metadados do dossiê (oferta, país, cidade). O adaptador HTTP fica na Infrastructure, com opções `SiteAi` e chave em `.env`. A síntese não cria achado novo. Falha do modelo, chave vazia ou JSON inválido grava o relatório determinístico com aviso `Site.SummaryUnavailable` e não falha a corrida. O host passa `Offer` e `Market` no comando e liquida `LanguageTokens` a partir do relatório. Sem PDF, HTTP de relatório ou tela nesta subfase.

10. **Proposta e leitura SEO (subfase 3.2):** `IProposalGate` passa a `EvaluateAsync` com `CancellationToken`. O host registra `SeoProposalGate` só para `AgentKind.Seo`; Agents.Application não referencia SiteIntelligence. O gate exige `reportId` existente, kind `Seo` e indexação medida (`crawlRan` e `pagesCrawled >= 1`, ou achado de indexação). Relatório válido permanece `Recorded` e a proposta nasce `PendingApproval`. Recusa descarta o relatório. A leitura `GET /api/v1/site-reports/{id}?workspaceId=` e `GET /api/v1/site-reports?workspaceId=&kind=` exige `agents.read` e devolve achados, sumário e avisos. Sem PDF nem tela nesta subfase.

11. **PDF do relatório SEO (subfase 3.3):** o HTML sai de template do módulo; PeachPDF converte in-process só na Infrastructure ([ADR 0061](0061-site-report-html-pdf.md)). `IReportPdfStore` vive no kernel. Put no bucket `admetricspro-reports` ocorre antes de gravar `PdfObjectKey`. Falha de PDF não falha a corrida nem a proposta. `GET /api/v1/site-reports/{id}/pdf?workspaceId=` exige `agents.read`. Sem tela nesta subfase.

12. **Tela do relatório SEO (subfase 3.4):** o Blazor lê o relatório só pela Web API. `WebApp` referencia `SiteIntelligence.Contracts` e registra `ISiteReportsClient`. A geração dispara `POST /api/v1/agents/runs` e acompanha o `runId`. O PDF desce pelo `GET` autenticado. `SiteIntelligence.Infrastructure` permanece fora do frontend. Aprovar a proposta continua no estúdio de Agents.

13. **Regras GEO (subfase 4.1):** cada grupo de achado é classe pura na Application, no mesmo desenho das regras SEO. O crawl passa a buscar `/llms.txt` e a gravar o corpo em `SiteCrawlSnapshot.LlmsTxt`, sem contar como página HTML. `IGeoFindingEvaluator` extrai o HTML e aplica `LlmsTxtGeoRule`, `AiCrawlerGeoRule`, `CitabilityGeoRule`, `EntityGeoRule` e `FaqGeoRule`. A marca de referência é o nome do workspace. FAQ visível sem schema reusa `Seo.FaqWithoutSchema`. Crawler de IA bloqueado é `Info` e a recomendação pede decisão consciente. O relatório diz o que fazer e não edita o site. Sem persistência de snapshot, comando `BuildGeoReportCommand`, gate, PDF ou tela nesta subfase.

14. **Relatório e proposta GEO (subfase 4.2):** `BuildGeoReportCommand` reutiliza o último snapshot do workspace com menos de 24 horas e a mesma semente; senão crawleia e persiste o snapshot. Avalia com `IGeoFindingEvaluator` e sintetiza com `IGeoReportSummarizer` (mesmo JSON e opções `SiteAi` da 3.1). Falha do modelo grava `Site.SummaryUnavailable` e não falha a corrida. GEO não mede PageSpeed. O host tenta o PDF (sem seção Velocidade) e registra `GeoProposalGate`: relatório `Geo` com `crawlRan` e `pagesCrawled >= 1`. Reuso liquida `SiteCrawls: 0`; crawl real liquida `1`. Sem tela Blazor nesta subfase.

15. **Tela do relatório GEO (subfase 4.3):** a mesma página Blazor de relatórios (`SiteReportPage`) ganha o kind GEO. Rotas `/site-reports/geo` e `/workspaces/{workspaceId}/site-reports/geo`. A leitura usa `kind=Geo`. A geração dispara `POST /api/v1/agents/runs` com `AgentKind.Geo` e `inputHash` `geo-v{versão}`. `Geo.LlmsTxtMissing` aparece como achado `Medium`. `Geo.AiCrawlerBlocked` aparece como `Info` e não vira erro da tela. A seção de velocidade fica de fora. O PDF desce pelo `GET` autenticado. Aprovar a proposta continua no estúdio de Agents.

16. **Diff de achados (subfase 7.1):** `SiteReportDiff.Compare` classifica achado que saiu, que entrou e severidade que mudou. A chave é `(Code, Url)`. `GET /api/v1/site-reports/{id}/diff?against=&workspaceId=` exige `agents.read`. Kinds diferentes devolvem `Site.ReportInvalid`. A tela lista o histórico já exposto pela API e pede o diff ao escolher um relatório anterior. Sem crawl, sem PDF e sem escrita no site.

## Consequências

### Positivas

- Relatórios de SEO e GEO ficam isolados de Agents, SocialPublishing, Integrations e Analytics.
- O histórico `siteintel.__EFMigrationsHistory` não colide com `agents`, `social` nem `dbo`.
- Testes de conformidade (`AgentsArchitectureComplianceTests`, `XmlDocumentationComplianceTests`) impedem regressão de fronteiras.
- A estratégia continua em Agents; SiteIntelligence entrega o relatório que a proposta `Seo` ou `Geo` referencia.

### Negativas / mitigações

- Mais um contexto no banco do tenant a partir da subfase 1.2.
  - *Mitigação:* o host aplica `MigrateAsync` no provisionamento e no startup, no mesmo desenho de Agents e SocialPublishing.
- O host precisa montar o dossiê e coordenar relatório com proposta. Os dois schemas não compartilham transação.
  - *Mitigação:* a orquestração fica na raiz de composição; SiteIntelligence não abre o `DbContext` alheio. Relatório `Recorded` órfão é evitado pelo compensate (`Discarded`) quando o gate recusa.
