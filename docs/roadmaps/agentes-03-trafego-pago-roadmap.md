# Roadmap 03 — Gerenciadores de tráfego pago

Um agente especialista por rede: Meta Ads, Google Ads, TikTok Ads e Microsoft Advertising. Os quatro compartilham o mesmo contrato de plano e a mesma política de autonomia. O que muda é o adaptador de escrita, e ele só entra quando a rede já tem comando de mutação testado.

Pré-requisito: [plataforma](agentes-00-plataforma-roadmap.md) fases 4, 5 e 6 (aprovação, handoff, kill switch `killswitch.agents.paid-mutations`) e estratégia vigente do [roadmap 01](agentes-01-estrategia-seo-geo-roadmap.md). Criativo aprovado do [roadmap 02](agentes-02-conteudo-social-roadmap.md) é entrada opcional: o plano pode nascer sem criativo novo e usar peças já sincronizadas no Creative Hub.

O copiloto de anomalias (ADR 0036), o pacing (ADR 0034), as regras (ADR 0032), as travas de overspend (ADR 0033) e a fadiga de criativo (ADR 0048) continuam sendo o monitoramento determinístico. O especialista lê esses sinais e propõe ação. Não reimplementa a fórmula.

## Ordem entre redes

A ordem é obrigatória. Meta primeiro porque já tem diário de mutação (ADR 0040) e área de criação na UI. Google, TikTok e Microsoft entram primeiro como proposta e monitoramento. A criação na rede de cada um espera o adaptador de escrita daquela rede, no mesmo padrão do diário da Meta. É proibido um especialista “criar” marcando campanha só no SQL.

| Etapa | Meta | Google | TikTok | Microsoft |
| :--- | :--- | :--- | :--- | :--- |
| Plano proposto | Fase 3 | Fase 6 | Fase 7 | Fase 8 |
| Criar na rede após verba | Fase 4 | Fase 6, só com adaptador | Fase 7, só com adaptador | Fase 8, só com adaptador |
| Monitorar e recomendar | Fase 5 | Fase 6 | Fase 7 | Fase 8 |
| Agir sozinho dentro da política | Fase 9, flag desligada | Fase 9 | Fase 9 | Fase 9 |

## Premissas

1. O modelo devolve um `PaidMediaPlan`. O gate de domínio recusa orçamento, lance e público fora da política. O consumidor, depois da aprovação de verba, chama o comando MediatR de Integrations. O adaptador de IA não referencia SDK da rede.
2. Aprovar a estratégia não aprova verba. Aprovar o plano de mídia é o terceiro portão. Sem ele, nenhum `create` ou `update` de campanha parte do agente.
3. Política padrão `RecommendOnly`. Ações automáticas são um conjunto fechado: pausar campanha ou conjunto, reduzir orçamento diário até o piso. Aumentar orçamento, alargar público, trocar lance para cima e criar campanha ficam de fora do modo automático.
4. Teto do workspace: o orçamento mensal do dossiê, o teto já existente de pacing e overspend, e um teto diário de variação. O mais restrito vence.
5. Conta não conectada: o plano pode citar o canal como pré-requisito (`connected: false`) e o gate recusa qualquer item `ReadyToLaunch` nesse canal.
6. Payload de outbox: `tenantId`, `runId` ou `planId`. Sem token, sem ID externo de conta em claro além do que o comando de Integrations já resolve pelo workspace.
7. Kill switch `killswitch.agents.paid-mutations` barra criação e ação automática. Recomendação ainda pode ser gerada.

### Erros

| Código | Quando |
| :--- | :--- |
| `Paid.StrategyRequired` | Sem estratégia vigente. |
| `Paid.AccountNotConnected` | Item pronto para subir sem conta da rede no workspace. |
| `Paid.BudgetAboveCap` | Soma acima do dossiê, do pacing ou da política. |
| `Paid.ActionNotAllowed` | Ação fora do conjunto permitido no modo atual. |
| `Paid.PlanNotApproved` | Escrita na rede sem verba aprovada. |
| `Paid.MutationUnavailable` | A rede ainda não tem adaptador de escrita. A proposta permanece. |
| `Paid.PolicyDenied` | Automação pediu aumento de verba, público maior ou campanha nova. |

---

## 1. Fases

| Fase | Objetivo | Entregável |
| :--- | :--- | :--- |
| **1. Contrato e política** | Plano, verba e autonomia, sem chamar rede. | Agregados e gates em `Agents`. |
| **2. Escrita Meta confiável** | Auditar e fechar o comando de criação Meta que o agente vai chamar. | Adaptador idempotente e diário. |
| **3. Especialista Meta propõe** | Estrutura de campanha a partir da estratégia. | Proposta `PaidMeta`. |
| **4. Especialista Meta cria** | Subir só o que teve verba aprovada. | Consumidor chama o comando da Fase 2. |
| **5. Monitor Meta** | Recomendar em cima dos sinais que já existem. | Corrida de monitoramento e fila de ações. |
| **6. Google** | Propor e monitorar; criar quando houver adaptador. | `PaidGoogle`. |
| **7. TikTok** | O mesmo recorte. | `PaidTikTok`. |
| **8. Microsoft Advertising** | O mesmo recorte. | `PaidBing`. |
| **9. Ação automática** | Executar só pausa e redução, flag desligada. | Política `PauseAndBudgetDown`. |

---

## 2. Fase 1 — Contrato de plano e política de autonomia

Tudo nesta fase é domínio e API. Nenhuma chamada à Meta, ao Google, ao TikTok ou à Microsoft.

### Subfase 1.1 — Plano

* **1.1.1 (TDD - Red):** `PaidMediaPlanTests` cobre um plano com `strategyProposalId`, rede, objetivo de campanha do enum fechado (`Leads`), itens de campanha, conjuntos e anúncios. Orçamento diário vezes dias do mês acima do teto mensal do dossiê → `Paid.BudgetAboveCap`. Moeda diferente da moeda do workspace → validação. Nome de campanha vazio → validação.
* **1.1.2 (TDD - Red):** Público com raio ou praça fora da praça do dossiê falha. Lista de interesses tem teto de itens. URL de destino tem de ser `https` e, quando o dossiê tem site, o host tem de coincidir, salvo um allowlist curto gravado no dossiê.
* **1.1.3 (TDD - Red):** Criativo referencia ou um `OrganicPost` aprovado com mídia, ou um ativo já presente no Creative Hub (id citado). Referência inexistente falha no gate quando o host não resolve o id. O teste passa um resolvedor falso.
* **1.1.4 (TDD - Green):** Tipos no domínio de `Agents`: `PaidMediaPlan`, `PaidCampaignDraft`, `PaidAdSetDraft`, `PaidAdDraft`, `PaidAutonomyMode` (`RecommendOnly`, `PauseAndBudgetDown`). Fábricas com `Result`.
* **1.1.5 (Docs):** JSON do plano na spec de `agents.md`. Seção “o plano não está no ar”.

### Subfase 1.2 — Aprovação de verba

* **1.2.1 (TDD - Red):** Aprovar proposta `PaidMeta` (e os outros kinds pagos) grava a verba aprovada: valor, moeda, intervalo e ids dos itens `ReadyToLaunch`. Item marcado `RecommendationOnly` pode existir no plano e não entra na verba. Alterar o plano depois da aprovação supersede e cancela a verba anterior.
* **1.2.2 (TDD - Green):** Reusa `DecideAgentProposalCommand`. Handoff de “verba” é a própria proposta paga `Approved`, consultável por `GetCurrentApprovedProposalQuery`.
* **1.2.3 (Docs):** Diferença entre aprovar estratégia e aprovar verba.

### Subfase 1.3 — Política

* **1.3.1 (TDD - Red):** `PaidAutonomyPolicyTests`. No modo `RecommendOnly`, qualquer ação de escrita devolve `Paid.ActionNotAllowed`. No modo `PauseAndBudgetDown`, pausar e reduzir orçamento até o piso passam; aumentar orçamento, aumentar lance, ampliar idade/geo/interesse e criar campanha devolvem `Paid.PolicyDenied`. Piso padrão: 50% do orçamento diário aprovado, configurável por workspace, nunca zero.
* **1.3.2 (TDD - Green):** `PaidAutonomyPolicy` por workspace, default `RecommendOnly`. `PUT /api/v1/agents/paid-policy/{workspaceId}` com permissão `agents.paid.policy.write`. Quem tem só `agents.proposal.decide` não altera a política.
* **1.3.3 (Docs):** Tabela de ações permitidas por modo. ADR `0060-paid-media-agent-autonomy.md`.

---

## 3. Fase 2 — Endurecer a escrita Meta antes do agente

Objetivo: existir um comando de aplicação que cria campanha, conjunto e anúncio de lead de forma idempotente, com o diário do ADR 0040. O diagnóstico em `docs/modules/meta-marketing-api.md` diz que a execução externa ainda precisa ser auditada. Esta fase fecha essa auditoria para o subconjunto que o agente usa. O agente não entra aqui.

Escopo do subconjunto: campanha de geração de leads, um conjunto, um anúncio, orçamento diário, praça, idade, interesses, criativo com imagem já hospedada ou id de criativo existente. Fora do subconjunto o comando devolve `Paid.MutationUnavailable` mesmo na Meta.

### Subfase 2.1 — Contrato de aplicação

* **2.1.1 (TDD - Red):** `ApplyMetaLeadCampaignCommandTests` com adaptador HTTP falso:
  * plano aprovado e conta conectada cria os três níveis e grava ids externos no diário;
  * repetir o mesmo `planItemId` não cria duplicata;
  * verba ausente → `Paid.PlanNotApproved` e zero chamadas HTTP;
  * kill switch ligado → `Agents.PaidMutationsKilled` e zero chamadas;
  * erro 429 vira falha transitória e não marca o item como criado;
  * erro de validação da rede vira `Result.Failure` com código estável já mapeado pelo conector, sem exceção de regra.
* **2.1.2 (TDD - Green):** Comando no módulo Integrations, reusando o diário idempotente. Agents não é referenciado por Integrations. O DTO de entrada é um contrato em `Integrations.Contracts` ou em `BuildingBlocks` se já houver precedente de comando cruzado; o host monta o DTO a partir do plano aprovado.
* **2.1.3 (Docs):** Atualizar `docs/modules/meta-marketing-api.md` com o subconjunto suportado e o que continua de fora (Advantage+ completo, catálogo, app install, campanha de alcance).

### Subfase 2.2 — Leitura de volta

* **2.2.1 (TDD - Red):** Depois do sucesso, a sincronização de hierarquia já existente enxerga a campanha. O teste usa o fixture do sync, não a rede.
* **2.2.2 (TDD - Green):** O item do plano guarda `externalCampaignId` quando o sync confirmar. Até confirmar, o status do item é `Submitted`, não `Live`.
* **2.2.3 (Docs):** Estados do item: `Draft`, `ReadyToLaunch`, `Submitted`, `Live`, `Failed`, `RecommendationOnly`.

---

## 4. Fase 3 — Especialista Meta propõe

Objetivo: a corrida `PaidMeta` gera um plano pendente. Nada é criado na conta.

### Subfase 3.1 — Pacote de entrada

* **3.1.1 (TDD - Red):** `PaidPlanContextBuilderTests` inclui estratégia vigente, dossiê, contas Meta conectadas (só ids internos e nome, sem token), campanhas ativas resumidas (nome, objetivo, orçamento, CPA 28 dias), anomalias abertas do copiloto, criativos aprovados citáveis. Sem estratégia → `Paid.StrategyRequired`. Sem conta, o builder ainda devolve contexto com `connected: false`.
* **3.1.2 (TDD - Green):** Builder na Application de Agents, DTOs recebidos do host.
* **3.1.3 (Docs):** Campos do contexto e a lista do que é proibido incluir (token, connection string).

### Subfase 3.2 — Agente e gate

* **3.2.1 (TDD - Red):** `IPaidMediaStrategist` por rede, implementação Meta. O JSON passa por `PaidMediaPlan` + regras da política. Orçamento acima do teto, host de URL estranho ou campanha `ReadyToLaunch` sem conta → proposta não gravada, corrida `Failed` com o código do gate. Uma retentativa de correção, igual ao estrategista.
* **3.2.2 (TDD - Green):** Adaptador HTTP, flag `agents.paid.meta`. Prompt com o contexto da 3.1 e com o subconjunto suportado escrito em texto fixo, para o modelo não propor Advantage+ nem objetivo fora de leads.
* **3.2.3 (TDD - Red / Green):** `POST /api/v1/agents/paid-plans:generate` com `network=MetaAds` enfileira a corrida. `GET` do plano. Permissão `agents.paid.propose`.
* **3.2.4 (Docs):** JSON de proposta Meta válida e de proposta recusada.

### Subfase 3.3 — Tela de proposta

* **3.3.1 (TDD - Red / Green):** bUnit mostra estrutura, orçamento contra o teto, itens `RecommendationOnly` separados dos `ReadyToLaunch`, e os botões aprovar verba e recusar. Aprovar chama a API da plataforma. Nenhum botão “subir agora” antes da aprovação.
* **3.3.2 (Docs):** Fluxo na spec.

---

## 5. Fase 4 — Especialista Meta cria depois da verba

### Subfase 4.1 — Disparo

* **4.1.1 (TDD - Red):** `LaunchApprovedPaidPlanCommand` só com proposta paga `Approved`. Enfileira outbox `agents.paid-launch.requested.v1` com `tenantId` e `planId`. Não chama a Meta no handler HTTP.
* **4.1.2 (TDD - Green):** Consumidor no WebApi traduz para `ApplyMetaLeadCampaignCommand`. Ack de negócio conforme a disposição já existente. `Paid.MutationUnavailable` em item fora do subconjunto: o item vai para `Failed`, os itens suportados seguem, o resultado parcial volta no `Result` do job.
* **4.1.3 (Docs):** Rota `POST /api/v1/agents/paid-plans/{id}:launch`, permissão `agents.paid.launch`, distinta de `agents.proposal.decide`. Quem aprova a verba não precisa ser quem lança; as duas permissões podem estar no mesmo papel, e o teste de RBAC cobre a separação.

### Subfase 4.2 — Confirmação

* **4.2.1 (TDD - Red / Green):** A UI acompanha o job até `Succeeded` ou `Failed` e mostra `Submitted` versus `Live` por item.
* **4.2.2 (Docs):** Estados parciais.

---

## 6. Fase 5 — Monitoramento Meta

Objetivo: uma corrida periódica lê sinais já calculados e abre recomendações. Não altera campanha.

### Subfase 5.1 — Sinais

* **5.1.1 (TDD - Red):** `PaidMonitoringSnapshotBuilderTests` agrega, via DTOs do host: CPA contra a meta da estratégia, pacing do mês, overspend, anomalia de overlap do copiloto, fadiga de criativo, campanha `Live` originada por plano do agente e campanha que já existia. Sinal ausente fica nulo, não zera.
* **5.1.2 (TDD - Green):** Builder sem repositório de Analytics dentro de Agents.

### Subfase 5.2 — Recomendações

* **5.2.1 (TDD - Red):** O agente de monitoramento devolve ações tipadas: `Pause`, `DecreaseBudget`, `RefreshCreative`, `ReviewOverlap`, `Hold`. `DecreaseBudget` acima do piso é recusado pelo gate. Ação de aumento é recusada. Cada ação cita o sinal (código e ids) que a justifica. Ação sem sinal falha o gate.
* **5.2.2 (TDD - Green):** Proposta de kind `PaidMeta` com `documentType=Monitoring`, separada do plano de criação para não superseder a verba vigente. Flag mesma `agents.paid.meta`. Agenda: no máximo uma corrida por dia por workspace, pelo mesmo mecanismo de lease da plataforma. Desligada a flag, o copiloto diário atual segue intacto.
* **5.2.3 (Docs):** Ações e a frase de que `Hold` é uma recomendação válida.

### Subfase 5.3 — Fila

* **5.3.1 (TDD - Red / Green):** `GET /api/v1/agents/paid-recommendations?workspaceId&network=MetaAds`. Aceitar uma recomendação de pausa ou redução no modo `RecommendOnly` não executa: cria uma decisão pendente de lançamento, que a Fase 9 é que poderá automatizar. Na Fase 5, executar continua sendo o comando já existente de remediação do copiloto ou o comando de mutação, disparado por um botão explícito com permissão `agents.paid.launch`.
* **5.3.2 (TDD - Red / Green):** bUnit da fila com ação recusada pelo gate não aparece como botão ativo.
* **5.3.3 (Docs):** Fluxo “recomendar agora, executar só com clique”.

---

## 7. Fase 6 — Google Ads

Mesma forma da Meta, com o subconjunto escrito antes do adaptador.

### Subfase 6.1 — Propor e monitorar

* **6.1.1 (TDD - Red / Green):** Kind `PaidGoogle`, flag `agents.paid.google`. Contexto com campanhas de pesquisa já sincronizadas, termos e a anomalia de canibalização do copiloto. Gate recusa rede de display e vídeo neste incremento: só pesquisa, objetivo leads. Plano `ReadyToLaunch` com conta Google ausente → `Paid.AccountNotConnected`.
* **6.1.2 (TDD - Red / Green):** Monitoramento reusa snapshot e fila, filtrados por `GoogleAds`. Recomendações iniciais: `Hold`, `Pause`, `DecreaseBudget`, `AddNegative` (negativar termo). `AddNegative` não é automática na Fase 9; entra como recomendação com clique, chamando o comando de remediação já existente quando ele cobrir Bing/Google. Se o comando atual for só de uma rede, o teste documenta `Paid.MutationUnavailable` até o comando aceitar Google.
* **6.1.3 (Docs):** Subconjunto Google na spec.

### Subfase 6.2 — Criar

* **6.2.1 (TDD - Red):** `ApplyGoogleSearchLeadCampaignCommand` segue o teste da Fase 2: idempotente, sem verba não chama HTTP, kill switch não chama HTTP. Enquanto o adaptador não existir, `LaunchApprovedPaidPlan` para item Google devolve `Paid.MutationUnavailable` e não marca `Submitted`.
* **6.2.2 (TDD - Green):** Implementar o adaptador só quando o teste vermelho da escrita estiver definido com a versão vigente da API. Até lá a fase entrega proposta e monitoramento.
* **6.2.3 (Docs):** Estado “proposta sem escrita” explícito na spec, para a UI não mostrar “subir” como sucesso.

---

## 8. Fase 7 — TikTok Ads

* **7.1.1 (TDD - Red / Green):** Kind `PaidTikTok`, flag `agents.paid.tiktok`. Subconjunto: campanha de leads com um grupo de anúncios e um anúncio, orçamento diário, praça do dossiê, criativo em vídeo já aprovado (`TikTokVideo` com mídia). Plano com criativo de imagem estática para TikTok falha o gate.
* **7.1.2 (TDD - Red / Green):** Monitoramento: CPA, pacing, fadiga. Sem overlap de público da Meta copiado para cá.
* **7.1.3 (TDD - Red):** Escrita com o mesmo contrato da Fase 2, ou `Paid.MutationUnavailable` se o adaptador ainda não existir. A UI esconde o lançamento quando o status do conector for “sem escrita”.
* **7.1.4 (Docs):** Subconjunto e dependência do vídeo do roadmap 02.

---

## 9. Fase 8 — Microsoft Advertising

* **8.1.1 (TDD - Red / Green):** Kind `PaidBing`, flag `agents.paid.bing`. Subconjunto: pesquisa, espelhando o recorte do Google (campanha, grupo, anúncio, orçamento diário, termo). O monitoramento inclui a disparidade de CPA contra Google quando o copiloto já tiver emitido a anomalia de canibalização.
* **8.1.2 (TDD - Red):** Escrita idempotente ou `Paid.MutationUnavailable`. Recomendação `AddNegative` no canal mais caro só vira chamada HTTP quando o comando de remediação cobrir Microsoft.
* **8.1.3 (Docs):** Subconjunto na spec. Nome de produto na UI: Microsoft Advertising. O kind interno pode permanecer `PaidBing`, alinhado ao enum de plataforma já usado no código.

---

## 10. Fase 9 — Ações automáticas dentro da política

Objetivo: com a flag `agents.paid.auto-apply` ligada e a política do workspace em `PauseAndBudgetDown`, o consumidor aplica pausa e redução sem um clique novo. A flag nasce desligada. Criar campanha continua no `:launch` humano.

### Subfase 9.1 — Elegibilidade

* **9.1.1 (TDD - Red):** Uma recomendação `Pause` ou `DecreaseBudget` aprovada pelo gate só é enfileirada para auto-apply se: flag ligada, política do workspace permite, kill switch desligado, a campanha foi criada por um plano do agente ou está numa allowlist explícita do workspace, e a mesma ação não foi aplicada nas últimas 24 horas (idempotência por `campaignId + action + dia`).
* **9.1.2 (TDD - Red):** `RefreshCreative`, `ReviewOverlap`, `AddNegative` e qualquer aumento não entram na fila mesmo com a flag ligada (`Paid.PolicyDenied`).
* **9.1.3 (TDD - Green):** Outbox `agents.paid-action.requested.v1` na mesma transação da recomendação elegível. Consumidor chama o comando de mutação já existente da rede. Rede sem comando: item `Failed` com `Paid.MutationUnavailable`, sem retry infinito (ack de negócio).
* **9.1.4 (Docs):** Pré-condições da flag. Deixar claro o padrão de fábrica: desligada.

### Subfase 9.2 — Trilha

* **9.2.1 (TDD - Red / Green):** Cada auto-apply grava auditoria do tenant com campanha, ação, valor anterior, valor novo e `runId`. A UI mostra “aplicado automaticamente” distinto de “aplicado por clique”.
* **9.2.2 (Docs):** Campos do log.

### Subfase 9.3 — Desligamento

* **9.3.1 (TDD - Red):** Ligar o kill switch no meio da fila impede o consumidor de chamar a rede. A recomendação fica `Failed` com `Agents.PaidMutationsKilled` e pode ser reenfileirada manualmente depois.
* **9.3.2 (Docs):** Operação do kill switch no runbook do módulo de messaging, em um parágrafo.

---

## 11. Fora de escopo

* Campanhas de alcance, tráfego, catálogo, app e Advantage+ completo.
* Alterar pixel, CAPI, billing ou usuários da conta de anúncio.
* Lance automático que aumenta CPA alvo sem aprovação.
* Um único modelo “generalista” escrevendo nas quatro redes com o mesmo prompt. Cada kind tem contexto, subconjunto e flag próprios. O gate e a política é que são compartilhados.
* Substituir o motor de regras do módulo Automations. O agente propõe; a regra determinística continua podendo pausar por conta própria quando a agência já configurou a regra.

## 12. Critério de aceite

* [ ] Plano acima do teto não é aprovável.
* [ ] Sem verba aprovada, o teste prova zero chamadas HTTP à rede.
* [ ] Meta cria lead campaign idempotente no subconjunto e só marca `Live` depois do sync.
* [ ] Google, TikTok e Microsoft podem ficar em “proposta e monitoramento” com `Paid.MutationUnavailable` na escrita, e a UI não trata isso como sucesso.
* [ ] Modo automático recusa aumento de verba e nasce desligado.
* [ ] Kill switch coberto por teste nas quatro redes que tiverem adaptador.
* [ ] ADR 0060 e a spec de agentes atualizados com o contrato de plano, a política e o subconjunto de cada rede.

## 13. Sequência sugerida para vários agentes de implementação

Agentes de código podem trabalhar em paralelo só a partir dos cortes abaixo.

| Corte | Pode avançar junto | Não avançar ainda |
| :--- | :--- | :--- |
| Plataforma fases 1–4 | SEO coleta (roadmap 01 fases 1–2) e contrato de plano (fase 1 deste arquivo, só domínio) | Estrategista, social, escrita em rede |
| Plataforma fase 5 e estratégia vigente | Social fases 1–3 e especialista Meta propondo (fase 3) | Imagem nova, vídeo, `:launch` |
| Pacote de conteúdo aprovado | Imagens fase 4 e, em seguida, vídeo fase 5 | Publicação de Story |
| Fase 2 Meta verde e verba aprovada | `:launch` Meta | Auto-apply |
| Adaptador de escrita da rede | `:launch` daquela rede | Auto-apply da rede sem a fase 9 |

O auto-apply é o último merge de todas as redes.
