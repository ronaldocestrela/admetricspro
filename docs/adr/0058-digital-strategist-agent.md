# 0058 — Estrategista digital e proposta agents.strategy.v1

## Status

Aceito em 2026-12-28.

## Contexto

O roadmap 01 pede um estrategista digital que proponha aquisição de leads (orgânico + pago, plano 30/60/90) para a agência aprovar ou recusar. Dossiê, corrida, proposta e aprovação já pertencem ao bounded context Agents ([ADR 0055](0055-agents-studio-bounded-context.md)). Relatórios de SEO e GEO vivem em SiteIntelligence ([ADR 0057](0057-site-intelligence-seo-and-geo.md)). Brand Voice e conexões orgânicas ficam em SocialPublishing; contas e métricas pagas em Tenants/Integrations.

O host completo ainda delegava `AgentKind.Strategist` ao `FakeAgentRunExecutor`. O mediador in-process ([ADR 0056](0056-wolverine-in-process-mediator.md)) e a outbox ([ADR 0052](0052-rabbitmq-integration-events-and-transactional-outbox.md)) já enfileiram a corrida. O número 0058 estava reservado a este roadmap; 0061 e 0062 já registram PDF e snapshot de crawl.

A fase 6 (handoff por papel de canal e `GET /api/v1/agents/strategy/current`) está no [ADR 0063](0063-current-strategy-and-channel-role-handoff.md).

## Decisão

1. **Pacote de entrada no host.** `StrategyInputAssembler` na `WebApi` lê dossiê, Brand Voice, relatórios SEO/GEO, propostas aprovadas, contas pagas, conexões orgânicas e métricas de campanha. Copia DTOs e chama `StrategyDossierBuilder` em `Agents.Application`. O builder não referencia repositório alheio. Sem dossiê: `Agents.DossierNotFound` antes do builder. Oferta ou ICP vazios: `Strategy.MissingOffer`. Métrica ausente é lacuna, nunca zero.

2. **Documento `agents.strategy.v1`.** `DigitalStrategyDocument.Create` devolve `Result`. Seções fixas de posicionamento, oferta, ICP, praça, funil, mix, mensagens, KPIs, plano 30/60/90, hipóteses, lacunas e entrada versionada sem prompt. O executor carimba lacunas, entrada, conexões e termos proibidos a partir do pacote.

3. **Gate no host.** `StrategyProposalGate` substitui `NonEmptyJsonProposalGate` só para `Strategist`. Códigos `Strategy.BudgetMismatch`, `Strategy.ChannelNotInDossier`, `Strategy.MissingOffer` e `Strategy.ForbiddenClaim`. A segunda recusa grava `Agents.ProposalInvalid` e não deixa proposta vigente. A correção única ocorre dentro do executor, porque o handler aplica o gate uma vez.

4. **Adaptador HTTP.** `IDigitalStrategistAgent` na Application; `HttpDigitalStrategistAgent` na Infrastructure. Reusa o host `SiteAi` com `StrategistModel` e `StrategistMaxTokens` (≥ 4000). Chave só no `.env`. Chave vazia: falha estável sem HTTP. 429/5xx/timeout: `ITransientIntegrationFailure`. Flag `agents.strategist`. O enqueue grava outbox na mesma transação; o handler HTTP não chama o modelo nem o broker antes de `CommitAsync`.

5. **UI só por HTTP.** `DigitalStrategyPage` em `/agents/strategy` e `/workspaces/{workspaceId}/agents/strategy`. `WebApp` não referencia Infrastructure nem SDK de modelo. Sem rota HTTP nova nesta fase.

## Consequências

### Positivas

- `Strategist` deixa o payload fake no host completo.
- O gate impede orçamento acima do dossiê, canal fora do briefing, termo proibido e baseline inventado.
- A agência aprova ou recusa a proposta na tela, sem publicar, gerar mídia ou criar campanha.

### Negativas / mitigações

- Sem chave `SiteAi` a corrida falha com `Strategy.ProviderUnavailable`. Mitigação: documentar a chave no `.env.example`.
- Métricas sociais ainda não têm API de janela: o pacote registra a conexão e deixa seguidores/engajamento nulos, com lacuna quando não há conexão.
- Circuitos que só sobem Agents continuam no agente falso; o host completo é quem troca o executor.
