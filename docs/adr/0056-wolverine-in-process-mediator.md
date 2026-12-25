# 0056 — Mediador in-process com Wolverine

## Status

Aceito em 2026-12-23. Substitui o [ADR 0009](0009-in-memory-messaging-and-validation-pipeline.md). Não revoga o [ADR 0052](0052-rabbitmq-integration-events-and-transactional-outbox.md) nem o [ADR 0046](0046-organic-publication-outbox-and-dispatch-worker.md).

## Contexto

O monólito modular despacha comandos, consultas, validação e eventos de domínio na mesma requisição por um mediador in-memory. O ADR 0009 adotou o MediatR para esse papel. A partir da versão 13, o MediatR passou a licença dual (RPL-1.5 ou comercial). O AdMetricsPro é um SaaS proprietário: a RPL-1.5 é incompatível com o produto fechado, e a licença comercial cria dependência de fornecedor para o caminho de toda requisição HTTP.

O pipeline atual devolve `Result` / `Result<T>` em validação, RBAC e auditoria de impersonação. Qualquer substituto precisa preservar esse contrato. A fila RabbitMQ com MassTransit e o outbox SQL continuam responsáveis pelo efeito durável.

## Decisão

1. **Wolverine 7.x (MIT) como motor in-process**, atrás dos contratos do kernel:
   - `ICommandBus` despacha `ICommand`, `ICommand<T>` e `IQuery<T>` e devolve `Result` / `Result<T>`.
   - `IEventPublisher` publica notificações e `DomainEventNotification<T>` no processo.
   - Handlers continuam com `Handle(..., CancellationToken)` retornando `Task<Result>` ou `Task<Result<T>>`. O Wolverine descobre esses métodos por convenção.
2. **Pipeline de `Result` no adaptador `ICommandBus`**, não no middleware nativo do Wolverine. `UseFluentValidation()` e `HandlerContinuation.Stop` não devolvem `Result` ao caller. Validação FluentValidation, `TenantAuthorizationBehavior` e `AuditImpersonationBehavior` executam antes/depois do handler e devolvem `Result.Failure` sem exceção de negócio.
3. **Fronteira de pacote:** `WolverineFx` fica no host `WebApi` e no adaptador em `BuildingBlocks.Infrastructure`. `BuildingBlocks.Application`, Domain, Application dos módulos, `WebApp` e `BackofficeApp` não referenciam `WolverineFx`.
4. **Wolverine não substitui a fila.** Sem `WolverineFx.Http`, sem `WolverineFx.RabbitMQ`, sem persistência SQL do Wolverine, sem transações EF do Wolverine e sem `DurabilityMode.MediatorOnly` (esse modo desliga `PublishAsync`, necessário aos eventos de domínio in-process).
5. **Produção Wolverine 7** exige código pré-gerado (`codegen write`) na imagem. Development e testes podem compilar em runtime.

## Consequências

### Positivas

- Mediador in-process com licença MIT, sem teto de faturamento.
- `Result<T>`, RBAC e validação permanecem no kernel, independentes do motor.
- MassTransit, outbox e consumidores RabbitMQ continuam traduzindo envelope em comando.

### Negativas / Mitigações

- O host passa a gerar código Wolverine no build de produção. Mitigado por `codegen write` no Dockerfile e no README.
- Handlers deixam de implementar interfaces MediatR. Mitigado por testes de compliance em `ICommandHandler` / `IQueryHandler` e descoberta por `Handle`.
