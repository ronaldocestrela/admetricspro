# 0063 — Estratégia vigente e handoff por papel de canal

## Status

Aceito em 2026-12-29.

## Contexto

A plataforma já grava vigência e `AgentHandoff` ao aprovar `Strategist` ([ADR 0055](0055-agents-studio-bounded-context.md)). O estrategista entrega o documento `agents.strategy.v1` ([ADR 0058](0058-digital-strategist-agent.md)). A elegibilidade da subfase 5.1 abria kind pago só pela presença do canal Ads no dossiê. O roadmap 01, fase 6, pede o papel do mix: kind pago somente quando o canal está no dossiê e a estratégia aprovada marca `Paid` ou `Both`. Os roadmaps 02 e 03 precisam ler a vigente como DTO público, sem `payloadJson` opaco e sem referenciar `Agents.Infrastructure`.

A decisão humana continua síncrona. O caller precisa do `Result` na hora. Outbox e RabbitMQ não entram neste comando.

## Decisão

1. **Handoff por papel.** `StrategyHandoffEligibility.Resolve` recebe o dossiê vigente e o `DigitalStrategyDocument` da proposta. `SocialIdeation` entra sempre. `PaidMeta`, `PaidGoogle`, `PaidTikTok` e `PaidBing` entram só com o canal Ads no dossiê e papel `Paid` ou `Both` no mix. `OpenFromApprovedStrategy` interpreta o JSON com `DigitalStrategyDocument.Create`. JSON inválido falha e não abre handoff. Aprovar `Strategist` valida o documento antes de gravar a decisão.

2. **Leitura pública.** `GetCurrentStrategyQuery` em `Agents.Application` lê a `Strategist` `Approved` do workspace, parseia o documento e devolve `CurrentStrategyDto` em `Agents.Contracts`. Sem vigente: `Agents.ProposalNotFound`. A rota é `GET /api/v1/agents/strategy/current?workspaceId=` com `agents.read`. O DTO traz `strategyProposalId`, funil, mix, mensagens, plano 30/60/90 e `input`. Sem prompt, sem `payloadJson` e sem `forbiddenTermsSnapshot`.

3. **Fronteira.** SocialPublishing e o especialista pago, nos roadmaps seguintes, recebem o DTO pelo host via `ICommandBus`. `GET /proposals/current?agentKind=Strategist` permanece para a tela atual. Handoffs já `Current` de aprovações anteriores permanecem até a próxima aprovação.

## Consequências

### Positivas

- Aprovar a estratégia libera só os destinos pagos que o mix autorizou.
- Os outros módulos citam `strategyProposalId` e o plano 30/60/90 a partir de um contrato estável.
- Aprovar continua sem publicar, sem gerar mídia e sem criar campanha.

### Negativas / mitigações

- Estratégias aprovadas com o critério antigo da 5.1 conservam handoffs `Current` até a próxima aprovação. Mitigação: a substituição marca os anteriores como `Stale` e reabre pelo mix novo.
- Payload legado que não é `agents.strategy.v1` impede nova aprovação de `Strategist` e a leitura tipada. Mitigação: o gate da fase 5 já exige esse schema no host completo.
