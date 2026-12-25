# Especificação Funcional & Técnica: SiteIntelligence (SEO e GEO)

## 1. Visão geral

O bounded context **SiteIntelligence** é o dono dos relatórios de SEO e de GEO (Generative Engine Optimization). Ele mede o site, persiste achados e entrega o relatório que a corrida da plataforma transforma em proposta `Seo` ou `Geo`. A estratégia aprovada permanece em **Agents**, porque o handoff cita proposta desse contexto. Ideias, posts e mídia continuam em **SocialPublishing**. Campanhas e métricas continuam em **Integrations** e **Analytics**.

Os agentes deste módulo produzem relatório e estratégia de correção. Eles não alteram o site, não publicam post e não criam campanha. A aprovação é da agência.

A subfase 1.1 abre os quatro projetos, a composição `AddSiteIntelligenceModule` e as fronteiras de referência. Schema `siteintel`, achado, relatório, crawl, síntese, PDF e tela entram nas subfases seguintes.

Stack e limites (detalhados no [ADR 0057](../adr/0057-site-intelligence-seo-and-geo.md)):

- `SiteIntelligence.Domain` referencia somente `BuildingBlocks.Domain`.
- `SiteIntelligence.Contracts` referencia somente `BuildingBlocks.Domain` e `BuildingBlocks.Application`.
- `SiteIntelligence.Application` referencia `SiteIntelligence.Domain`, `SiteIntelligence.Contracts` e `BuildingBlocks.Application`. Não referencia `Agents.*`, `SocialPublishing.*`, `Integrations.*`, `Analytics.*` nem `Tenants.*`: dossiê, Brand Voice e corrida entram depois, montados na raiz `WebApi`.
- `SiteIntelligence.Infrastructure` referencia `SiteIntelligence.Application` e `BuildingBlocks.Infrastructure`.
- `WebApi` referencia Application e Infrastructure e chama `AddSiteIntelligenceModule` uma vez. `WebApp` e `BackofficeApp` não referenciam `SiteIntelligence.Infrastructure`. Nesta subfase o `WebApp` ainda não referencia Application.

`AddSiteIntelligenceModule` registra o pipeline in-process (`AddMessaging`) do assembly `SiteIntelligence.Application`. Não registra DbContext, repositório, hosted service, crawler nem cliente de modelo. O host inclui o assembly de Application na descoberta Wolverine. Persistência no schema `siteintel` com histórico `siteintel.__EFMigrationsHistory` fica reservada à subfase 1.2.

## 2. Catálogo de erros de negócio

Códigos estáveis previstos pelo roadmap 01. Nenhum handler desta subfase os emite ainda.

| Código | Quando |
| :--- | :--- |
| `Site.UrlUnreachable` | Host não respondeu dentro do teto. A corrida falha e pode ser repetida. |
| `Site.CrawlLimitExceeded` | Reservado ao teto interno; o coletor para no teto e segue, sem falhar a corrida. |
| `Site.RobotsDisallow` | `robots.txt` proíbe o user-agent do coletor na URL. A URL é pulada e vira achado. |
| `Site.SummaryUnavailable` | Aviso. Achados determinísticos permanecem quando a síntese falha. |
| `Site.ReportNotFound` | Relatório inexistente no workspace. |

Os códigos `Strategy.BudgetMismatch`, `Strategy.ChannelNotInDossier`, `Strategy.MissingOffer` e `Strategy.ForbiddenClaim` pertencem ao estrategista em **Agents**, não a este módulo.

## 3. Fora de escopo desta subfase

- Agregados `SiteFinding` e `SiteReport`, persistência e isolamento por tenant: subfase 1.2.
- Ligação da corrida `Seo`/`Geo` com relatório e proposta: subfase 1.3.
- Crawl, regras de achado, PageSpeed, síntese, PDF, rotas HTTP e tela Blazor: fases 2 a 4.
- Estrategista digital, vigência e handoff: fases 5 e 6, no módulo Agents.
- Correção do HTML do cliente, injeção de `llms.txt`, crawl autenticado e raspagem de buscador.
