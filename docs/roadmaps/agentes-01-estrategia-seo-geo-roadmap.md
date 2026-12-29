# Roadmap 01 — Estrategista digital, SEO e GEO

Três agentes de diagnóstico e direção. Eles produzem relatório e estratégia. Não alteram o site, não publicam post e não criam campanha.

Pré-requisito: [plataforma](agentes-00-plataforma-roadmap.md) fases 1 a 4 verdes (dossiê, corrida, proposta, aprovação). O handoff da fase 5 é o que libera social e tráfego; a geração dos relatórios pode começar assim que a fase 4 existir.

| Agente | Entrega | Quem aprova |
| :--- | :--- | :--- |
| Analista de SEO | Relatório do site: achados, severidade e o que corrigir | Agência. Não há escrita no site. |
| Analista de GEO | Relatório do que mudar para o site ser citável em respostas de IA | Agência. Mesmo limite. |
| Estrategista digital | Plano de aquisição de leads, orgânico e pago, em horizonte 30/60/90 | Agência. A aprovação torna a estratégia vigente e habilita o handoff. |

**GEO** aqui é Generative Engine Optimization. A Fase 4 inteira assume isso. Se GEO for praça geográfica (cidades, raio, Google Business Profile), substitua a coleta da subfase 4.1 pela lista da seção 8 e mantenha proposta, gate, aprovação e handoff.

Ordem interna: fundação do módulo, SEO determinístico, síntese do relatório SEO, GEO, estrategista, vigência. SEO e GEO não dependem um do outro depois da Fase 1. O estrategista lê os dois quando existirem e também roda só com o dossiê, registrando as lacunas.

## Premissas

1. Bounded context `SiteIntelligence` para os relatórios. A estratégia aprovada é `AgentKind.Strategist` dentro de `Agents`, porque o handoff da plataforma cita proposta de `Agents`. O relatório de SEO/GEO é a saída da corrida e também uma proposta `Seo` ou `Geo`.
2. A coleta de SEO e GEO é determinística. O modelo de linguagem só redige o sumário e o plano de ação em cima dos achados já calculados. Se o modelo falhar, o relatório determinístico ainda fica `PendingApproval`. O sumário sai com `Site.SummaryUnavailable` no campo de aviso, não como falha da corrida.
3. Crawl limitado. Página inicial, `robots.txt`, `sitemap.xml` e no máximo 25 URLs do sitemap do mesmo host. Sem login, sem formulário, sem seguir link para outro registrável host. Tempo e tamanho de página têm teto. `http` só é aceito se o dossiê tiver URL `https` e o teste for de redirecionamento.
4. Não raspar página de resultado de buscador. Core Web Vitals entram só se a chave do PageSpeed/CrUX estiver configurada. Sem chave, a seção “velocidade” fica `NotMeasured` e o restante do relatório segue.
5. O estrategista não inventa número de métrica. Métricas vêm do snapshot que o host monta (Analytics e Social). Dado ausente aparece como lacuna, não como zero.
6. Orçamento do plano de mídia soma 100% do valor mensal do dossiê, ou menos se houver reserva explícita. Nunca acima. Canal fora do dossiê é `Agents.ProposalInvalid`.

### Erros do módulo

| Código | Quando |
| :--- | :--- |
| `Site.UrlUnreachable` | Host não respondeu dentro do teto. A corrida falha e pode ser repetida. |
| `Site.CrawlLimitExceeded` | Reservado ao teto interno; o coletor para no teto e segue, não falha a corrida. |
| `Site.RobotsDisallow` | `robots.txt` proíbe o user-agent do coletor na URL. A URL é pulada e vira achado. |
| `Site.SummaryUnavailable` | Aviso. Achados determinísticos permanecem. |
| `Site.ReportNotFound` | Relatório inexistente no workspace. |
| `Strategy.BudgetMismatch` | Soma dos canais pagos diferente do combinado com o dossiê. |
| `Strategy.ChannelNotInDossier` | Canal recomendado que o dossiê não listou. |
| `Strategy.MissingOffer` | Dossiê sem oferta ou ICP. |
| `Strategy.ForbiddenClaim` | Texto da estratégia contém termo proibido do dossiê ou do Brand Voice. |

---

## 1. Fases

| Fase | Objetivo | Entregável |
| :--- | :--- | :--- |
| **1. Fundação SiteIntelligence** | Módulo de relatório, sem crawl. | Schema `siteintel`, ADR, status HTTP. |
| **2. Coleta SEO** | Medir o site com regras fixas. | Coletor, achados tipados, fixture HTML. |
| **3. Relatório SEO** | Entregar o relatório aprovável. | Proposta `Seo`, síntese opcional, PDF no bucket de relatórios. |
| **4. Relatório GEO** | Medir citabilidade para respostas de IA. | Proposta `Geo`. |
| **5. Estrategista** | Gerar o plano de leads em cima do dossiê e dos relatórios. | Proposta `Strategist` e gate. |
| **6. Vigência** | Aprovar a estratégia e abrir o handoff. | Estratégia vigente consumível pelos roadmaps 02 e 03. |
| **7. Diff e recorrência** | Comparar versões e reagendar. | Diff de achados e corrida mensal. |

---

## 2. Fase 1 — Fundação de SiteIntelligence

### Subfase 1.1 — Projetos

* **1.1.1 (TDD - Red):** Compliance no mesmo estilo da plataforma: Domain sem EF, AspNetCore, MassTransit, RabbitMQ e AWSSDK. Application sem Infrastructure e sem DbContext dos outros módulos. WebApp sem Infrastructure deste módulo. Handlers retornam `Result`. XML docs obrigatórios.
* **1.1.2 (TDD - Green):** `SiteIntelligence.Domain`, `.Contracts`, `.Application`, `.Infrastructure`. `AddSiteIntelligenceModule` em `Program.cs`.
* **1.1.3 (Docs):** `docs/modules/site-intelligence.md`. ADR `0057-site-intelligence-seo-and-geo.md` (0056 já registra o mediador Wolverine).

### Subfase 1.2 — Achado e relatório

* **1.2.1 (TDD - Red):** `SiteFindingTests`. Cada achado tem código estável, severidade (`Critical`, `High`, `Medium`, `Low`, `Info`), URL opcional, evidência curta e recomendação curta. Severidade desconhecida ou código vazio falha na fábrica. Relatório sem achado é válido (site limpo) e exige `pagesCrawled >= 1` quando o crawl rodou.
* **1.2.2 (TDD - Green):** `SiteFinding`, `SiteReport`, `SiteReportKind` (`Seo`, `Geo`).
* **1.2.3 (TDD - Red / Green):** Persistência em `siteintel.SiteReports` e `siteintel.SiteFindings`. Isolamento por tenant. Histórico de migração próprio. Repositório com `CancellationToken`.
* **1.2.4 (Docs):** Modelo e tabelas na spec.

### Subfase 1.3 — Ligação com a corrida da plataforma

* **1.3.1 (TDD - Red):** Completar uma corrida `Seo` grava `SiteReport` e uma `AgentProposal` cujo documento referencia `reportId`. Os dois commits são um só do ponto de vista do caso de uso: se a proposta falha o gate, o relatório não fica órfão sem status. Implementação: o host chama o comando de SiteIntelligence e, com `Result` de sucesso, o comando de Agents grava a proposta na mesma operação de aplicação coordenada pelo handler de `ExecuteAgentRun` no WebApi. SiteIntelligence não referencia Agents.Infrastructure.
* **1.3.2 (TDD - Green):** `ISiteReportStore` na Application de SiteIntelligence. O consumidor de `agents.run.requested.v1` despacha por `AgentKind`.
* **1.3.3 (Docs):** Sequência corrida → relatório → proposta na spec dos dois módulos.

---

## 3. Fase 2 — Coleta SEO determinística

Objetivo: dado um HTML fixture e uma URL, produzir achados. Sem rede nos testes unitários. Um teste de integração usa servidor HTTP local, não a internet.

### Subfase 2.1 — Cliente de crawl

* **2.1.1 (TDD - Red):** `SiteCrawlerTests` com `TestHttpMessageHandler`:
  * segue só o mesmo host;
  * para em 25 páginas;
  * respeita timeout e tamanho máximo de corpo;
  * não baixa tipo que não seja HTML (`Content-Type` diferente é ignorado);
  * `robots.txt` com `Disallow` gera `Site.RobotsDisallow` naquela URL e não baixa o HTML;
  * status 404 e 500 viram achados, não exceção;
  * host sem resposta vira `Site.UrlUnreachable` e a corrida falha.
* **2.1.2 (TDD - Green):** `ISiteCrawler` na Application, `HttpSiteCrawler` na Infrastructure. User-agent identificável `AdMetricsProSiteAudit`. Sem paralelismo acima de 2 requests.
* **2.1.3 (Docs):** Limites numéricos na spec.

### Subfase 2.2 — Regras de achado

Cada regra é uma classe pura com teste próprio. A evidência cita o que foi visto, sem despejar o HTML inteiro.

* **2.2.1 (TDD - Red / Green):** Indexação. `noindex` em página que o dossiê trata como página de oferta; ausência de `canonical`; `canonical` para outro host; `robots.txt` bloqueando `/`.
* **2.2.2 (TDD - Red / Green):** Metadados. `<title>` ausente, duplicado entre as páginas coletadas, ou acima de 60 caracteres. Meta description ausente, duplicada ou acima de 160. Mais de um `h1`. Página sem `h1`.
* **2.2.3 (TDD - Red / Green):** Conteúdo e mídia. Imagem sem `alt`. Link interno quebrado (status coletado 4xx/5xx). Página de oferta sem texto mínimo (teto configurável, padrão 300 caracteres visíveis).
* **2.2.4 (TDD - Red / Green):** Dados estruturados. JSON-LD ausente na home. `Organization` ou `LocalBusiness` sem `name` alinhado ao nome do workspace quando o dossiê trouxer o nome. FAQ visível sem `FAQPage`.
* **2.2.5 (TDD - Red / Green):** Sitemap. Ausente, com URL de outro host, ou com URL que devolveu 404 na amostra.
* **2.2.6 (TDD - Red / Green):** Velocidade opcional. Adaptador PageSpeed atrás de porta. Sem chave: seção `NotMeasured`. Com chave falsa no teste: LCP/INP/CLS mapeados para severidade por limiar publicado na spec (LCP > 4s `High`, INP > 500ms `High`, CLS > 0,25 `High`). Falha do provedor vira aviso `NotMeasured`, não derruba o relatório.
* **2.2.7 (Docs):** Catálogo de códigos `Seo.*` com severidade padrão e recomendação.

### Subfase 2.3 — Comando

* **2.3.1 (TDD - Red):** `BuildSeoReportCommandTests` monta o relatório a partir do crawl fixture e recusa workspace sem dossiê (`Agents.DossierNotFound` propagado pelo host).
* **2.3.2 (TDD - Green):** Handler orquestra crawler e regras. `Result<SiteReport>`.
* **2.3.3 (Docs):** Exemplo de relatório só com achados, antes da síntese.

---

## 4. Fase 3 — Relatório SEO aprovável

### Subfase 3.1 — Síntese

* **3.1.1 (TDD - Red):** `ISeoReportSummarizer` recebe só achados e metadados do dossiê (oferta, praça). Não recebe HTML bruto nem segredo. Resposta JSON com `summary` e `actions[]` (`findingCode`, `effort`, `impact`). Código de achado que não está na lista é descartado. Falha do modelo devolve o relatório determinístico com aviso `Site.SummaryUnavailable`.
* **3.1.2 (TDD - Green):** Porta na Application, adaptador HTTP na Infrastructure, opções `SiteAi` separadas das opções de cópia social. Segredo em `.env`. Flag `agents.seo`.
* **3.1.3 (Docs):** Formato do JSON de síntese. Deixar escrito que a síntese não cria achado novo.

### Subfase 3.2 — Proposta e leitura

* **3.2.1 (TDD - Red / Green):** Gate `SeoProposalGate` exige `reportId` existente e pelo menos a seção de indexação preenchida (`measured` ou lista de achados). Relatório válido fica `PendingApproval`.
* **3.2.2 (TDD - Red / Green):** `GET /api/v1/site-reports/{id}` e `GET /api/v1/site-reports?workspaceId&kind=Seo`. Permissão `agents.read`.
* **3.2.3 (Docs):** JSON de retorno `Result` com achados, sumário e avisos.

### Subfase 3.3 — PDF

Entregue em 2026-12-28. Spec: [site-intelligence.md](../modules/site-intelligence.md). Decisão: [ADR 0061](../adr/0061-site-report-html-pdf.md).

* **3.3.1 (TDD - Red):** A geração do PDF usa `IReportPdfStore` / `IObjectStore`. Falha de put devolve `Storage.WriteFailed` e a proposta continua disponível em JSON. A coluna de bytes não existe.
* **3.3.2 (TDD - Green):** Chave `{tenant}/{workspace}/{report}.pdf` no bucket de relatórios. Put antes de gravar `PdfObjectKey`. HTML do PDF sai de template do módulo, sem SDK S3 fora de `BuildingBlocks.Infrastructure`.
* **3.3.3 (TDD - Red / Green):** `GET` autenticado do PDF pela Web API. O browser não recebe endpoint do storage.
* **3.3.4 (Docs):** Chave e erros `Storage.*` na spec.

### Subfase 3.4 — Tela

Entregue em 2026-12-28. Spec: [site-intelligence.md](../modules/site-intelligence.md).

* **3.4.1 (TDD - Red / Green):** bUnit lista achados por severidade, mostra `NotMeasured` em velocidade e o aviso de síntese indisponível. Ação “gerar relatório” chama `POST` de corrida e acompanha `runId`.
* **3.4.2 (Docs):** Fluxo na spec.

---

## 5. Fase 4 — Analista de GEO

Objetivo: em cima do mesmo crawl (reutilizado, não um segundo download se o relatório SEO do mesmo dia já tiver o snapshot de páginas), avaliar se o site é citável por motores de resposta.

### Subfase 4.1 — Regras

Entregue em 2026-12-28. Spec: [site-intelligence.md](../modules/site-intelligence.md). Decisão: [ADR 0057](../adr/0057-site-intelligence-seo-and-geo.md).

* **4.1.1 (TDD - Red / Green):** `llms.txt` na raiz. Ausente → `Geo.LlmsTxtMissing` severidade `Medium`. Presente e com nome de marca divergente do dossiê → `Geo.BrandInconsistent`.
* **4.1.2 (TDD - Red / Green):** Política de crawlers de IA em `robots.txt` (`GPTBot`, `Google-Extended`, `PerplexityBot`, `ClaudeBot`). Cada um bloqueado vira achado `Info` com a recomendação de decidir conscientemente. O relatório não recomenda “liberar todos” como ação automática.
* **4.1.3 (TDD - Red / Green):** Citabilidade da página de oferta: definição da oferta nos primeiros 500 caracteres visíveis, autor ou organização identificável, data visível em conteúdo que parece artigo, estatística sem fonte atribuída (heurística: número percentual sem menção de fonte no mesmo bloco). Cada uma tem código `Geo.*` e teste com HTML fixture.
* **4.1.4 (TDD - Red / Green):** Entidades. Nome da marca com grafia divergente entre `title`, JSON-LD e `h1`. NAP (nome, endereço, telefone) inconsistente entre home e página de contato quando as duas entraram na amostra.
* **4.1.5 (TDD - Red / Green):** Perguntas. Página sem bloco de perguntas frequentes quando o dossiê declara geração de leads como objetivo → `Geo.FaqMissing`, `Medium`. FAQ visível sem schema já é achado SEO; o GEO referencia o mesmo código em vez de duplicar.
* **4.1.6 (Docs):** Catálogo `Geo.*` e a frase de produto: o relatório diz o que fazer; não edita o site.

### Subfase 4.2 — Relatório e proposta

Entregue em 2026-12-28. Spec: [site-intelligence.md](../modules/site-intelligence.md). Decisões: [ADR 0057](../adr/0057-site-intelligence-seo-and-geo.md) e [ADR 0062](../adr/0062-site-crawl-snapshot-object-storage.md).

* **4.2.1 (TDD - Red / Green):** `BuildGeoReportCommand` reutiliza o snapshot de páginas do último crawl SEO do workspace se tiver menos de 24 horas. Sem snapshot, dispara o crawler. Síntese opcional pelo mesmo padrão da Fase 3, com porta `IGeoReportSummarizer`. Falha do modelo não derruba os achados.
* **4.2.2 (TDD - Red / Green):** Gate `GeoProposalGate`, flag `agents.geo`, PDF no mesmo bucket, rotas `kind=Geo`.
* **4.2.3 (Docs):** JSON de exemplo.

### Subfase 4.3 — Tela

Entregue em 2026-12-28. Spec: [site-intelligence.md](../modules/site-intelligence.md). Decisão: [ADR 0057](../adr/0057-site-intelligence-seo-and-geo.md).

* **4.3.1 (TDD - Red / Green):** A mesma página de relatórios ganha o kind GEO. bUnit cobre achado de `llms.txt` ausente e crawler de IA bloqueado como `Info`, não como erro da tela.
* **4.3.2 (Docs):** Spec da UI.

---

## 6. Fase 5 — Estrategista digital

Entregue em 2026-12-28. Spec: [agents.md](../modules/agents.md). Decisão: [ADR 0058](../adr/0058-digital-strategist-agent.md).

Objetivo: uma proposta de aquisição de leads que a agência consegue aprovar ou recusar. Orgânico e pago nascem no mesmo documento, com papéis diferentes.

### Subfase 5.1 — Pacote de entrada

* **5.1.1 (TDD - Red):** `StrategyDossierBuilderTests` monta o pacote com: dossiê vigente, Brand Voice quando existir (consulta via host; ausência vira lacuna `brandVoice`, não falha), último relatório SEO e GEO aprovados ou, se nenhum foi aprovado, o último relatório gerado marcado como não aprovado, snapshot de métricas dos últimos 28 dias quando o workspace tiver conta conectada. Métrica inventada não aparece. Lista vazia de campanhas permanece vazia.
* **5.1.2 (TDD - Green):** O builder fica na Application de Agents e recebe DTOs. Não referencia repositórios de Analytics ou Social.
* **5.1.3 (Docs):** Formato do pacote de entrada, com os campos que podem vir nulos.

### Subfase 5.2 — Contrato da estratégia

O documento tem seções fixas. O gate recusa o que estiver fora.

* **5.2.1 (TDD - Red):** `StrategyProposalGateTests` aceita um documento com:
  * posicionamento e oferta (texto, teto de caracteres);
  * ICP e praça iguais ou mais estreitos que o dossiê;
  * funil em três etapas (`Attract`, `Capture`, `Convert`) com uma ação principal cada;
  * mix de canais: para cada canal do dossiê, papel (`Organic`, `Paid` ou `Both`) e, se houver verba, percentual;
  * soma dos percentuais de mídia paga igual a 100, ou igual à parcela que sobra depois de uma reserva nomeada; soma acima de 100 ou canal extra → `Strategy.BudgetMismatch` / `Strategy.ChannelNotInDossier`;
  * mensagens por etapa, sem termo proibido → `Strategy.ForbiddenClaim`;
  * KPIs com nome, baseline (nulo se não houver métrica) e meta; meta de CPA menor que zero é inválida;
  * plano `30`, `60`, `90` com itens acionáveis e dono (`Agency` ou `Client`);
  * hipóteses de teste, cada uma com canal e critério de parada.
* **5.2.2 (TDD - Red):** Documento sem oferta, ou que prometa canal não conectado como “já ativo”, falha. Canal não conectado pode aparecer só como pré-requisito, com `connected: false`.
* **5.2.3 (TDD - Green):** `DigitalStrategyDocument` no domínio de Agents, fábrica `Result`, gate registrado para `AgentKind.Strategist`.
* **5.2.4 (Docs):** JSON completo de uma estratégia válida na spec. ADR `0058-digital-strategy-agent.md`.

### Subfase 5.3 — Adaptador

* **5.3.1 (TDD - Red):** `IDigitalStrategistAgent` devolve JSON no contrato. JSON inválido, seção faltando ou termo proibido: o handler tenta uma correção (devolve o erro de gate ao modelo uma vez). Segunda falha completa a corrida com `Agents.ProposalInvalid` e não grava proposta vigente.
* **5.3.2 (TDD - Green):** Adaptador HTTP, temperatura baixa, `response_format` JSON. Flag `agents.strategist`. Opções podem reutilizar o host de `SiteAi` com modelo próprio, sem misturar a chave no código. Prompt montado só com o pacote da subfase 5.1.
* **5.3.3 (Docs):** Erros e a política de uma retentativa.

### Subfase 5.4 — Tela de leitura da estratégia

* **5.4.1 (TDD - Red / Green):** bUnit renderiza mix de canais, lacunas (SEO ainda não aprovado, sem Brand Voice, sem métrica) e plano 30/60/90. Botões aprovar e recusar chamam a API da plataforma.
* **5.4.2 (Docs):** Spec da tela.

---

## 7. Fase 6 — Estratégia vigente e handoff

Entregue em 2026-12-29. Spec: [agents.md](../modules/agents.md). Decisão: [ADR 0063](../adr/0063-current-strategy-and-channel-role-handoff.md).

### Subfase 6.1 — Aprovação

* **6.1.1 (TDD - Red):** Aprovar a proposta `Strategist` grava a vigência e os handoffs da plataforma para `SocialIdeation` e para cada kind pago cujo canal está no dossiê com papel `Paid` ou `Both`. Recusar não cria handoff. Substituir a vigente marca a anterior e os handoffs como `Stale`.
* **6.1.2 (TDD - Green):** Reusa `DecideAgentProposalCommand`. Teste de integração do consumidor não é necessário: a decisão é síncrona, o caller precisa do `Result` na hora.
* **6.1.3 (Docs):** Efeito da aprovação escrito na spec: libera planejamento; não gera post nem campanha.

### Subfase 6.2 — Leitura para os outros módulos

* **6.2.1 (TDD - Red / Green):** `GetCurrentStrategyQuery` em Agents.Application, exposta em `GET /api/v1/agents/strategy/current?workspaceId=`. Sem vigente: `Agents.ProposalNotFound`. O social e o tráfego, nos roadmaps seguintes, recebem esse DTO pelo host, não por referência de projeto Infrastructure.
* **6.2.2 (Docs):** DTO público em `Agents.Contracts`.

---

## 8. Fase 7 — Diff e recorrência

### Subfase 7.1 — Comparar relatórios

* **7.1.1 (TDD - Red):** `SiteReportDiffTests` entre dois relatórios do mesmo kind e workspace: achado que saiu, achado que entrou, severidade que mudou. Comparar kinds diferentes falha com validação.
* **7.1.2 (TDD - Green):** `GET /api/v1/site-reports/{id}/diff?against={id}`.
* **7.1.3 (Docs):** JSON do diff.

### Subfase 7.2 — Agenda mensal

* **7.2.1 (TDD - Red):** Um workspace com dossiê e flag ligada enfileira corrida SEO e GEO no máximo uma vez por mês civil. Workspace sem flag não enfileira. A agenda grava outbox; não chama o crawler dentro do tick.
* **7.2.2 (TDD - Green):** Hosted service no mesmo desenho dos workers já existentes, com lease se houver mais de uma instância (reusar o mecanismo de lease do dispatcher). A estratégia não é reagendada sozinha: a UI oferece “atualizar estratégia” e isso exige corrida explícita.
* **7.2.3 (Docs):** Frequência e o que não é automático.

Entregue em 2026-12-29. Spec: [site-intelligence.md](../modules/site-intelligence.md) e [agents.md](../modules/agents.md). Decisões: [ADR 0057](../adr/0057-site-intelligence-seo-and-geo.md) e [ADR 0064](../adr/0064-monthly-site-audit-schedule.md).

---

## 9. Variante: GEO como praça geográfica

Usar esta seção no lugar da Fase 4 somente se o produto confirmar que GEO é praça, não citabilidade em IA.

* **9.1** Coleta: praças declaradas no dossiê, presença de NAP, página local por cidade, horários e área de atendimento no JSON-LD, e consistência entre a praça do dossiê e a geo das campanhas já sincronizadas (leitura via host).
* **9.2** Achados `Geo.CityPageMissing`, `Geo.NapIncomplete`, `Geo.CampaignGeoMismatch`.
* **9.3** O estrategista passa a obrigar a seção de praça a citar só cidades do dossiê. O restante das fases 5 a 7 permanece.

---

## 10. Fora de escopo

* Corrigir o HTML do cliente, abrir PR no site ou injetar `llms.txt` por conta própria.
* Prometer posição no buscador ou citação garantida em um modelo de IA.
* Gerar o calendário de posts ou a estrutura de campanha. Isso é saída dos roadmaps 02 e 03, que leem a estratégia vigente.
* Crawl autenticado, loja com milhares de SKUs, ou auditoria de backlinks comprada de terceiro. Fica para um incremento posterior com porta própria.

## 11. Critério de aceite

* [ ] Crawl de fixture cobre indexação, metadados, sitemap, schema e robots, sem rede externa na suíte unitária.
* [ ] Falha da síntese ainda entrega o relatório determinístico.
* [ ] PDF no object storage, sem coluna de bytes.
* [ ] Estratégia com orçamento que não fecha é recusada pelo gate.
* [x] Aprovar a estratégia cria handoff e não cria post nem campanha.
* [ ] Specs `site-intelligence.md` e atualização de `agents.md`, mais ADRs 0057 e 0058.
