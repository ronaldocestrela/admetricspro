# 0067 — Autonomia do agente de mídia paga

## Status

Aceito em 2027-01-02.

## Contexto

O roadmap 03 pede um contrato de plano, aprovação de verba e política de autonomia antes de qualquer escrita na Meta, no Google, no TikTok ou na Microsoft. O ADR 0060 já registra a geração de vídeo orgânico. A aprovação humana já existe em `DecideAgentProposalCommand`. A estratégia vigente e o handoff pago já existem. O dossiê ainda não tinha allowlist curta de hosts de destino. `Agents.Application` não abre repositório de SocialPublishing, Analytics, Integrations ou Automations.

## Decisão

1. **Plano no payload.** O documento `agents.paid-plan.v1` vive no `PayloadJson` da `AgentProposal`, no mesmo padrão de `agents.strategy.v1`. Não há tabela de plano.

2. **Verba é a proposta paga aprovada.** Aprovar o kind pago valida o plano contra o dossiê vigente, a estratégia vigente, a moeda injetada (conta conectada; fallback `BRL`) e o teto mais restrito. O servidor carimba `approvedBudget`. `GetCurrentApprovedProposalQuery` continua sendo a leitura. JSON fake não vira verba. Aprovar não cria campanha.

3. **Portas no host.** Criativo, conta conectada, moeda e teto extra entram por `IPaidCreativeResolver` e `IPaidPlanWorkspaceContext`. O host resolve. Sem registro, o módulo falha fechado: criativo recusado e conta desconectada.

4. **Allowlist no dossiê.** `ClientDossier` guarda até cinco hosts extras. Ausência no PUT equivale a lista vazia.

5. **Política por workspace.** `PaidAutonomyPolicy` nasce `RecommendOnly`. `PauseAndBudgetDown` autoriza pausar e reduzir orçamento até o piso (padrão 50%, nunca zero). Aumentar verba, lance, público ou criar campanha devolve `Paid.PolicyDenied`. `PUT`/`GET /api/v1/agents/paid-policy/{workspaceId}`. Escrita exige `agents.paid.policy.write`. MediaManager decide proposta e não altera a política.

6. **Sem rede nesta fase.** O gate de corrida paga no host permanece o genérico até a fase 3. Kill switch `killswitch.agents.paid-mutations` continua recusando escrita em Integrations.

## Consequências

### Positivas

- Aprovar estratégia e aprovar verba ficam distintos e auditáveis.
- A política impede que quem só decide proposta alargue a autonomia.
- O domínio testa teto, praça, URL e criativo sem HTTP de anúncio.

### Negativas / mitigações

- O formulário atual do dossiê não envia a allowlist; um PUT sem o campo grava lista vazia. Mitigação: a UI da allowlist entra depois; ausência documentada como lista vazia.
- Moeda e conexão dependem do host. Mitigação: fallback `BRL` e conta desconectada recusam `ReadyToLaunch`.
- Produção Wolverine exige regenerar o código gerado depois do construtor novo de `DecideAgentProposalCommandHandler`. Mitigação: `codegen write` no build de produção.
