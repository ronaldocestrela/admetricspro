# 0054 — Agente especialista de planejamento editorial

## Status

Aceito em 2026-11-30.

## Contexto

O módulo **SocialPublishing** já materializa cronogramas via `EditorialCalendarPlanner` (determinístico) e `GenerateSlotCopyCommand` (IA por slot). A distribuição de pilares, redes e formatos segue pesos do Brand Voice, mas não considera histórico de posts nem justificativa estratégica para o cliente.

Requisitos:

1. Agente de linguagem propõe grade de slots (`EditorialPlanProposal`) e justificativa em texto.
2. O domínio valida a proposta em `EditorialPlanProposalGate` com as mesmas regras de quotas de pilares e espaçamento de `Sale` do planner.
3. Falha do agente, proposta inválida ou flag desligada **não** bloqueia o cronograma: cai no planner determinístico.
4. Configuração e rollout por tenant via feature flag `social.planning.agent` no Master (ADR 0015).
5. Application não referencia Master; política de flag resolvida no host WebApi.

## Decisão

1. **`IEditorialPlanningAgent`** na Application; adaptador **`HttpEditorialPlanningAgent`** na Infrastructure (mesma stack `SocialAi` da cópia).
2. **`EditorialPlanProposalGate`** no domínio converte propostas aceitas em `EditorialSlot`.
3. **`GenerateEditorialPlanCommandHandler`** orquestra dossier → agente (se flag) → gate → materialização existente.
4. **`EditorialPlanGeneration`** persiste `PlanningSource` e `PlanningRationale` no replay idempotente.
5. **`GeneratedPlanDto`** expõe origem e justificativa ao Blazor.

## Consequências

### Positivas

- Planejamento estratégico opcional sem remover o caminho determinístico testável.
- Proposta inválida não gera posts fora das regras de marca.

### Negativas / Mitigações

- Dependência de JSON do modelo — mitigado por prompt estrito, testes com `TestHttpMessageHandler` e fallback automático.
- Custo de tokens extra por geração de plano — mitigado por feature flag desligada por padrão e rollout por tenant.