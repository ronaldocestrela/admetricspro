# 0057 — Bounded context SiteIntelligence para relatórios de SEO e GEO

## Status

Aceito em 2026-12-25.

## Contexto

O roadmap 01 introduz três agentes de diagnóstico e direção: analista de SEO, analista de GEO (Generative Engine Optimization) e estrategista digital. Dossiê, corrida, proposta e aprovação já pertencem ao bounded context Agents ([ADR 0055](0055-agents-studio-bounded-context.md)). Os relatórios do site precisam de um dono próprio: achados tipados, crawl limitado e síntese opcional. A estratégia aprovada continua em Agents, porque o handoff da plataforma cita proposta desse contexto.

O monólito modular já adota database-per-tenant ([ADR 0002](0002-database-per-tenant-strategy.md)), mediador in-process Wolverine ([ADR 0056](0056-wolverine-in-process-mediator.md)), outbox transacional ([ADR 0052](0052-rabbitmq-integration-events-and-transactional-outbox.md)), object storage ([ADR 0053](0053-minio-object-storage.md)) e frontend estritamente via API ([ADR 0020](0020-zero-direct-db-access-frontend-api-client.md)). SiteIntelligence não lê `AgentsDbContext`, `SocialPublishingDbContext` nem o cofre OAuth.

O número 0056 já registra o mediador Wolverine. Este ADR usa o próximo número livre.

## Decisão

1. **Novo bounded context `SiteIntelligence`** com quatro assemblies: `Domain`, `Contracts`, `Application` e `Infrastructure`, registrados na solution sob a pasta `Modules/SiteIntelligence` e compostos pela `WebApi` (Application + Infrastructure apenas). `WebApp` e `BackofficeApp` **não** referenciam `SiteIntelligence.Infrastructure`. Nesta subfase o `WebApp` ainda não referencia Application: não há tela.

2. **Limites de referência:**
   - `Domain`: somente `BuildingBlocks.Domain`; sem EF Core, ASP.NET Core, MassTransit, `RabbitMQ.Client`, AWSSDK ou `*.Infrastructure`.
   - `Contracts`: somente `BuildingBlocks.Domain` e `BuildingBlocks.Application`.
   - `Application`: `Domain`, `Contracts` e `BuildingBlocks.Application`; sem `SiteIntelligence.Infrastructure`, `WebApi`, `Agents.*`, `SocialPublishing.*`, `Integrations.*`, `Analytics.*`, `Tenants.*` ou qualquer `*.Infrastructure`. Dossiê, Brand Voice e status da corrida entram depois, montados na raiz `WebApi`.
   - `Infrastructure`: `Application` e `BuildingBlocks.Infrastructure`. Sem AWSSDK; PDF futuro usa `IReportPdfStore` / `IObjectStore`.

3. **Composição:** `AddSiteIntelligenceModule(IServiceCollection, IConfiguration)` registra `AddMessaging` no assembly `SiteIntelligence.Application`, o `SiteIntelligenceDbContext`, o `ISiteReportRepository`, o `ISiteIntelligenceUnitOfWork` e o `ISiteIntelligenceSchemaMigrator`. Uma única chamada em `Program.cs`. Ainda não há crawler nem cliente de modelo. O handler HTTP futuro não publica no broker antes de `CommitAsync`.

4. **Persistência:** dados do módulo no SQL Server do tenant, schema `siteintel`, tabelas `SiteReports` e `SiteFindings`, histórico exclusivo `siteintel.__EFMigrationsHistory`. O host aplica `MigrateAsync` no provisionamento e no startup, depois de `agents`. Master não referencia repositório de SiteIntelligence. Isolamento por database-per-tenant.

5. **Orquestração com Agents:** SiteIntelligence não referencia Agents. Completar uma corrida `Seo` ou `Geo` será coordenado pelo host: comando de SiteIntelligence e, com `Result` de sucesso, comando de Agents na mesma operação de aplicação. Relatório e proposta não compartilham `DbContext`.

6. **Coleta e modelo (fases seguintes):** crawl determinístico e limitado. O modelo de linguagem só redige sumário e plano de ação sobre achados já calculados. Falha do modelo não derruba o relatório determinístico.

## Consequências

### Positivas

- Relatórios de SEO e GEO ficam isolados de Agents, SocialPublishing, Integrations e Analytics.
- O histórico `siteintel.__EFMigrationsHistory` não colide com `agents`, `social` nem `dbo`.
- Testes de conformidade (`AgentsArchitectureComplianceTests`, `XmlDocumentationComplianceTests`) impedem regressão de fronteiras.
- A estratégia continua em Agents; SiteIntelligence entrega o relatório que a proposta `Seo` ou `Geo` referencia.

### Negativas / mitigações

- Mais um contexto no banco do tenant a partir da subfase 1.2.
  - *Mitigação:* o host aplica `MigrateAsync` no provisionamento e no startup, no mesmo desenho de Agents e SocialPublishing.
- O host precisa montar o dossiê e coordenar relatório com proposta.
  - *Mitigação:* a orquestração fica na raiz de composição; SiteIntelligence não abre o `DbContext` alheio.
