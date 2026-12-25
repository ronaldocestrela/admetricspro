# AGENTS.md — Regras de Desenvolvimento & Arquitetura de Referência

> **Aviso para Agentes LLM e Desenvolvedores Autônomos:**  
> Este documento contém diretrizes operacionais, arquiteturais e de engenharia mandatárias. Qualquer desvio das regras aqui estabelecidas será rejeitado na revisão de código.

---

## 1. Visão Geral e Princípios Fundamentais

O sistema é um **SaaS de Gestão Unificada de Tráfego Pago** (Meta Ads, Google Ads, Bing Ads e TikTok Ads), multitenant com isolamento por banco de dados, desenhado sob a abordagem de **Monólito Modular** em **.NET 10**.

### Princípios Inegociáveis
1. **.NET 10 em Toda a Solução:** Backend (ASP.NET Core Web API) e Frontend (Blazor Web App Interativo no modo Server).
2. **Monólito Modular:** Módulos autônomos com limites de contexto bem definidos (Bounded Contexts), sem acoplamento direto de persistência ou referências circulares.
3. **Isolamento de Tenant por Banco de Dados (Database-per-Tenant):** Cada tenant possui sua própria instância de banco SQL Server. Um banco central/catálogo (`MasterDb`) armazena tenants, assinaturas e credenciais de conexão seguras.
4. **Persistência com EF Core & Pattern Repository:** Todo acesso aos dados transacionais é encapsulado em Repositórios e coordenado por `UnitOfWork`. Migrações automáticas são aplicadas na inicialização e no provisionamento de tenants.
5. **Pattern `Result<T>` Estrito:** Proibido o uso de exceções (`throw new Exception`) para controle de fluxo de negócio. Toda operação de comando/consulta deve retornar `Result` ou `Result<T>`.
6. **Comunicação Inter-Módulos:** Comandos, consultas, validação e eventos de domínio que concluem na mesma requisição passam por contratos do kernel (`ICommandBus`, `IEventPublisher`) e pelo mediador in-memory Wolverine ([ADR 0056](docs/adr/0056-wolverine-in-process-mediator.md)). Efeitos que precisam sobreviver ao processo, ser reexecutados ou distribuir-se entre instâncias (e-mail, sync, jobs longos) saem por **outbox transacional** e **RabbitMQ**. A fila não devolve `Result<T>` ao controller e não substitui o `ICommandBus`. Regras de uso na seção 3.5.
7. **Bytes fora do SQL:** Metadados e chaves ficam no banco do tenant; o binário de mídia orgânica, PDF de relatório e logo/favicon vai para object storage (`IObjectStore`, provedor `Local` ou `MinIO`). Proibida nova coluna `varbinary` para arquivo. Regras de uso na seção 3.6.
8. **TDD (Test-Driven Development) Global:** Todo código de produção deve nascer a partir de um teste que falha (Ciclo Red-Green-Refactor). Cobertura unitária e de integração em todos os módulos e componentes de tela críticos.
9. **Documentação Viva Mandatória:**
   - Pasta `/docs` com especificação exaustiva de cada funcionalidade, fluxos, payloads de entrada e estruturas de retorno.
   - Comentários XML `<summary>`, `<param>`, `<returns>` em **todas** as classes, interfaces, métodos e records públicos.
   - Registros de Decisão Arquitetural (ADRs) versionados em `/docs/adr/`.
   - Documentação de APIs viva e interativa via **OpenAPI + Scalar UI** versionada por endpoint.
10. **Frontend Estritamente de Apresentação (Zero Acesso Direto a Banco):**
   - É terminantemente proibido que qualquer projeto frontend (`WebApp`, `BackofficeApp` ou qualquer camada de UI) referencie camadas de infraestrutura/persistência (`Infrastructure`), instancie `DbContext`, execute migrações de banco (`MigrateAsync`) ou despache comandos in-memory que alterem ou consultem bancos de dados diretamente.
   - Todo e qualquer acesso a dados e comandos de negócio deve ser feito obrigatoriamente através da **ASP.NET Core Web API** via clientes HTTP fortemente tipados (`HttpClient`) tratando o padrão `Result<T>`.

---

## 2. Estrutura da Solução e Organização de Pastas

A solução deve conter backend e frontend no mesmo repositório, mantendo separação física estrita de diretórios:

```text
├── docs/
│   ├── adr/                       # Architecture Decision Records (ex: 0001-modular-monolith.md)
│   ├── modules/                   # Especificações de entrada/retorno por módulo funcional
│   │   ├── backoffice.md
│   │   ├── tenants.md
│   │   ├── analytics.md
│   │   ├── automations.md
│   │   ├── messaging.md          # RabbitMQ, outbox e papéis de host
│   │   └── object-storage.md     # MinIO, IObjectStore e buckets
│   └── architecture.md
├── src/
│   ├── Backend/
│   │   ├── BuildingBlocks/        # Kernel compartilhado (Result, Entity base, Interfaces globais)
│   │   │   ├── Domain/
│   │   │   ├── Application/       # Contratos: IIntegrationEvent, IObjectStore (sem SDK de broker ou S3)
│   │   │   ├── Infrastructure/    # EF, outbox/inbox e MinioObjectStore / LocalObjectStore
│   │   │   └── Messaging/         # Transporte RabbitMQ + MassTransit (somente borda)
│   │   ├── Modules/
│   │   │   ├── Master/            # Catálogo central de Tenants, Planos e Super Admin
│   │   │   │   ├── Domain/
│   │   │   │   ├── Application/
│   │   │   │   ├── Infrastructure/
│   │   │   │   └── Presentation/
│   │   │   ├── Tenants/           # Gestão de Squads, Workspaces, White-Label e RBAC
│   │   │   ├── Integrations/      # Adaptadores de APIs (Meta, Google, Bing, TikTok)
│   │   │   ├── Analytics/         # Métricas Cross-Platform, MER, Atribuição
│   │   │   └── Automations/       # Motor de Regras, Pacing, Travas de Overspending
│   │   └── WebApi/                # Host ASP.NET Core .NET 10, OpenAPI + Scalar, Middlewares
│   └── Frontend/
│       └── WebApp/                # Blazor Server .NET 10 (Components, Pages, State, Services)
└── tests/
    ├── UnitTests/
    │   ├── Backend/
    │   └── Frontend/
    ├── IntegrationTests/
    │   ├── MultiTenancy/
    │   └── Repositories/
    └── AcceptanceTests/           # Testes de fluxos e contratos de endpoints

```

---

## 3. Padrões de Código e Regras Arquiteturais

### 3.1 Tratamento de Fluxo com `Result<T>`

Nunca retorne exceções para cenários de regra de negócio (ex: "Saldo insuficiente", "Workspace não encontrado", "Token revogado"). Utilize o padrão `Result`:

```csharp
/// <summary>
/// Executa a criação de uma regra de automação com travas de segurança.
/// </summary>
/// <param name="command">Dados de entrada validados para a regra.</param>
/// <param name="cancellationToken">Token de cancelamento da requisição.</param>
/// <returns>Retorna o identificador da regra criada ou falha de negócio.</returns>
public async Task<Result<Guid>> Handle(CreateRuleCommand command, CancellationToken cancellationToken)
{
    if (command.MaxBudgetLimit <= 0)
        return Result<Guid>.Failure(Error.Validation("Rule.InvalidLimit", "O orçamento limite deve ser positivo."));

    var workspace = await _workspaceRepository.GetByIdAsync(command.WorkspaceId, cancellationToken);
    if (workspace is null)
        return Result<Guid>.Failure(Error.NotFound("Workspace.NotFound", "Workspace não localizado para este Tenant."));

    var rule = AutomationRule.Create(command.Name, command.Condition, command.WorkspaceId);
    await _ruleRepository.AddAsync(rule, cancellationToken);
    await _unitOfWork.CommitAsync(cancellationToken);

    return Result<Guid>.Success(rule.Id);
}

```

### 3.2 Isolamento Multitenant (Database-per-Tenant)

* **Identificação do Tenant:** O `TenantId` deve ser resolvido no pipeline HTTP via header `X-Tenant-Id`, subdomínio (CNAME) ou claim do token JWT.
* **Resolução de Conexão Dinâmica:** O serviço `ITenantConnectionResolver` busca a Connection String correspondente no banco `MasterDb` (com cache seguro).
* **Provedor de DbContext por Tenant:** O `TenantDbContext` deve ser resolvido por escopo com a string de conexão do tenant contextual.
* **Migrações Automáticas:**
* O `MasterDbContext` aplica migrações no startup via `masterContext.Database.MigrateAsync()`.
* Ao provisionar um novo Tenant, o serviço `ITenantProvisioningService` cria o banco dedicado no SQL Server e dispara `tenantContext.Database.MigrateAsync()` automaticamente antes de liberar o acesso.



### 3.3 Comunicação Entre Módulos

* Módulos **não devem** compartilhar instâncias de `DbContext`.
* Módulos **não devem** referenciar repositórios de outros módulos.
* Se o módulo de **Automations** precisar pausar uma campanha que pertence ao módulo de **Integrations** na mesma requisição, ele emite um comando/evento via `ICommandBus` / `IEventPublisher` com tipos definidos no Kernel compartilhado ou no contrato exportado pelo módulo.
* Efeito que precisa sobreviver ao processo (pós-commit, retry, outra instância) não usa `IEventPublisher.PublishAsync` depois do `CommitAsync`. Grava outbox na mesma transação e deixa o dispatcher publicar no RabbitMQ (seção 3.5).

### 3.4 Padrão Repository e Unit of Work

* Cada agregado de domínio possui sua interface de repositório explícita (ex.: `IWorkspaceRepository`, `ICampaignMetricRepository`).
* Métodos devem suportar `CancellationToken` obrigatoriamente.
* Operações de escrita devem ser consolidadas através do `IUnitOfWork.CommitAsync()`.

### 3.5 Mensageria durável (RabbitMQ)

Decisão: [ADR 0052](docs/adr/0052-rabbitmq-integration-events-and-transactional-outbox.md). Contrato e topologia: [docs/modules/messaging.md](docs/modules/messaging.md). O broker **não** revoga o mediador in-process Wolverine ([ADR 0056](docs/adr/0056-wolverine-in-process-mediator.md)) nem a agenda `PublicationJob` ([ADR 0046](docs/adr/0046-organic-publication-outbox-and-dispatch-worker.md)).

**Quando usar cada canal**

| Situação | Canal |
| :--- | :--- |
| CRUD, login, RBAC, consulta, validação de formulário | `ICommandBus` (Wolverine in-process); o caller precisa do `Result<T>` na hora |
| Evento de domínio que só altera estado já aberto na mesma transação | `IEventPublisher`, antes ou durante o `CommitAsync` |
| E-mail transacional, sync por conta, ingestão pós-commit, geração de plano/imagem/PDF, lote com chamada de rede | Outbox SQL → RabbitMQ |
| Publicação orgânica no horário | `PublicationJob` continua a agenda; a fila só executa job **já devido** |
| Migração de schema no startup | Hosted service; não é mensagem de negócio |

**Como publicar**

* Na **mesma transação** do agregado, grave uma linha de outbox (`ICatalogIntegrationOutboxWriter` no `MasterDb` para catálogo; outbox do tenant para operação). O dispatcher (`OutboxDispatchWorker`) publica **depois** do commit.
* É **proibido** chamar o broker, MassTransit ou `IIntegrationEventPublisher` dentro do handler HTTP antes de `CommitAsync`.
* Envelope mínimo (`IntegrationEventEnvelope`): `eventId`, `messageType` versionado (ex.: `integrations.campaign-metrics-synced.v1`), `correlationId`, `occurredOnUtc` e payload JSON objeto. Escopo operacional exige `tenantId`; sem ele o consumidor manda para dead-letter e **não** abre `DbContext`.
* **Proibido** no payload: token OAuth, connection string, senha SMTP, corpo de e-mail renderizado. O consumidor relê segredos no cofre do tenant ou nas opções do host.
* Trabalho iniciado pelo usuário devolve `Result` com id de job (`Accepted`) e status por `GET`. A mensagem carrega só `tenantId` e `jobId`; parâmetros ficam no SQL.

**Como consumir**

* O consumidor restaura `ITenantContextAccessor` (evento operacional) e **traduz** a mensagem no comando já existente via `ICommandBus`. Não reimplementa regra de negócio.
* Ack conforme `IntegrationResultDisposition`: sucesso, `Validation`, `NotFound`, `Conflict`, `Unauthorized`, `Forbidden` e `Failure` sem marcador transitório → acknowledge (inbox). `ITransientIntegrationFailure` (429, SMTP temporário) → reagenda a **mesma** linha de outbox (`Pending` + `NextAttemptAtUtc`). Exceção inesperada → retry curto de transporte e depois dead-letter. `EventId` já na inbox → ack idempotente.
* Consumidor **não** lança exceção para forçar retry de falha de negócio já coberta por `Result`.

**Onde o código mora**

* Contratos (`IIntegrationEvent`, envelope, outbox/inbox, política de ack) em `BuildingBlocks.Application` / `BuildingBlocks.Domain` / `BuildingBlocks.Infrastructure` — **sem** pacote de broker.
* Transporte RabbitMQ + MassTransit somente em `BuildingBlocks.Messaging`, referenciado por `WebApi` e testes. Consumidores em `WebApi/Messaging`.
* `Domain`, `Application` de módulos, `WebApp` e `BackofficeApp` **não** referenciam MassTransit, `RabbitMQ.Client`, `MediatR` nem `WolverineFx`.
* `WolverineFx` fica no host `WebApi` e no adaptador `ICommandBus` em `BuildingBlocks.Infrastructure`. O pipeline de validação, RBAC e auditoria devolve `Result` no adaptador; o middleware nativo do Wolverine não substitui esse contrato.

**Operação**

* `Messaging__Enabled=false` (padrão): nenhum handler publica; health `rabbitmq` ausente; fluxos legados in-process permanecem.
* `Messaging__HostRole`: `All` (padrão, instância única), `Api` (HTTP, sem broker nem laços), `Scheduler` (publica e varre com lease `outbox-dispatch` no `MasterDb`), `Consumer` (N réplicas). Schedulers competem pelo mesmo lease; não duplique laços sem ele.
* Agendamento fica no SQL (`NextAttemptAtUtc`). Não usar `rabbitmq_delayed_message_exchange`.
* Kill switch `killswitch.messaging.dispatch` é avaliado pelo dispatcher antes de publicar. Flags de negócio (ex.: `killswitch.social-publishing.dispatch`) continuam **dentro** do comando do consumidor.
* Topologia: vhost `admetricspro`, filas quorum, exchange topic `admetricspro.integration`, dead-letter `admetricspro.dead-letter`, routing key `{contexto}.{evento}.v{n}`.
* Dev: portas `5672` e `15672` só em `127.0.0.1`. Produção: imagem `rabbitmq:4` **sem** management e **sem** porta publicada no host. Credenciais em `RabbitMQ__*` / `.env` (nunca no repositório).
* Testes de integração sobem o broker com `RabbitMqFixture` (`Testcontainers.RabbitMq`). Testes unitários não abrem socket AMQP.

### 3.6 Armazenamento de objetos (MinIO)

Decisão: [ADR 0053](docs/adr/0053-minio-object-storage.md). Contrato, chaves e erros: [docs/modules/object-storage.md](docs/modules/object-storage.md).

**O que entra no storage**

| Origem | Bucket | Chave | O que permanece no SQL |
| :--- | :--- | :--- | :--- |
| Mídia orgânica (JPEG, PNG, MP4) | `admetricspro-organic` | `organic-media/staging\|durable/{tenant:N}/{workspace:N}/{asset:N}` | `OrganicMediaAssets` (sem coluna de bytes) |
| PDF de `GeneratedReport` | `admetricspro-reports` | `{tenant:N}/{workspace:N}/{report:N}.pdf` | `PdfObjectKey` e `RenderModelJson` |
| Logo claro, escuro e favicon enviados no formulário | `admetricspro-branding` | `{tenant:N}/light`, `dark` ou `favicon` | chave, MIME e URL pública da API |

* **Fora do MinIO:** `wwwroot`, CDN de anúncios, upload transitório para a Graph API, corpo de e-mail, tokens, connection strings. URL HTTPS colada pela agência continua válida.
* **Um cluster, três buckets por finalidade.** Proibido bucket por tenant. Toda chave inclui o tenant (`{tenantId:N}`).
* Metadado no SQL, bytes no objeto. **Proibida** nova coluna `varbinary` para arquivo. `RenderModelJson` permanece no SQL para recompor o PDF se o objeto sumir. A coluna legada `PdfContent` só sai na migração posterior à cópia verificada.

**Como ler e gravar**

* Módulos chamam `IObjectStore` (`BuildingBlocks.Application.Storage`): `PutAsync`, `OpenReadAsync`, `DeleteAsync`, `DeletePrefixAsync`, `ExistsAsync`, `GetContentLengthAsync`. Retorno `Result` / `Result<Stream>`. **Nenhum** tipo `Amazon.*` nas assinaturas.
* Valide a chave com `ObjectKey.Create(key, tenantId)` antes de IO. Chave com `\`, `..`, segmento vazio ou tenant diferente falha com `Storage.KeyInvalid`.
* Social Publishing continua em `IOrganicMediaStore` (monta tier e chave e delega a `IObjectStore` no bucket orgânico). Relatórios usam `IReportPdfStore`. Analytics e Tenants **não** chamam `IOrganicMediaStore`.
* Put de PDF ocorre **antes** do commit SQL; falha de put devolve `Storage.WriteFailed` e não deixa linha órfã.
* Falhas de storage usam códigos estáveis (`Storage.ObjectNotFound`, `Storage.WriteFailed`, `Storage.ReadFailed`, `Storage.DeleteFailed`, `Storage.KeyInvalid`). A descrição exposta ao cliente **não** inclui exceção do SDK, nome de bucket nem endpoint.

**Cliente, rede e frontend**

* Implementação `MinioObjectStore` / `LocalObjectStore` e `IAmazonS3` somente em `BuildingBlocks.Infrastructure`. Cliente **`AWSSDK.S3`** com `ForcePathStyle` e `ServiceURL`. Rejeitado o pacote NuGet `Minio`.
* `Domain`, `Application` de módulos, `WebApp` e `BackofficeApp` **não** referenciam `AWSSDK.S3` nem `AWSSDK.Core`.
* `ObjectStorage__Provider`: `Local` (padrão; disco em `ObjectStorage__LocalRoot`, nenhum socket S3) ou `MinIO`. Rollback = voltar a variável enquanto o volume local e `PdfContent` ainda existirem.
* Com `MinIO`, health check nomeado `minio` em `GET /health`. Dev: API `127.0.0.1:9000` e console `127.0.0.1:9001`. Produção: imagem `pgsty/silo`, **nenhuma** porta publicada no host. Credenciais em `ObjectStorage__AccessKey` / `ObjectStorage__SecretKey` (nunca `minioadmin` em produção).
* O browser **nunca** recebe access key, secret, URL pré-assinada de upload nem endpoint do MinIO. Upload continua `multipart/form-data` na Web API. Presigned PUT do browser está fora da v1.
* URL que Instagram, Facebook e TikTok buscam aponta para a **API** (`GET /api/v1/public/media/{token}`), com HMAC de vida curta (`ObjectStorage__PublishUrlSigningKey`, TTL padrão 120 min, teto 1440). Sem `ObjectStorage__PublicBaseUrl`, a publicação falha com `Social.MediaPublicBaseUrlMissing`. Prévia autenticada no Blazor não usa esse token.
* `ObjectStorage__MigrateLocalRoot` e `ObjectStorage__MigrateReportPdfs` são `true` só num processo one-shot (`Messaging__HostRole=Api`). Nunca nas réplicas que servem HTTP.

**Testes**

* Unitários usam `InMemoryObjectStore` (sem rede). A única suíte que sobe container é `MinioObjectStoreIntegrationTests` com `MinioFixture`.

---

## 4. Frontend em Blazor Server (.NET 10)

1. **Modo Interativo Server:** Toda a interface administrativa (painel do cliente e backoffice) opera em modo Blazor Server com conexões SignalR estáveis.
2. **Consumo de Dados Exclusivo via Web API:** O frontend consome todas as funcionalidades e dados da aplicação exclusivamente via clientes HTTP fortemente tipados (`HttpClient`) apontando para as rotas versionadas da Web API (`/api/v1/...`), tratando envelopes `Result<T>`. É expressamente proibida a injeção de `DbContext`, repositórios ou execução de migrações nos projetos de frontend. Também é proibido cliente AMQP/RabbitMQ, MassTransit, Wolverine, MediatR, `IAmazonS3` ou URL pré-assinada de upload no `WebApp` e no `BackofficeApp`. Trabalho longo consulta status por `GET` na API; arquivo (logo, mídia, PDF) sobe e desce pela API.
3. **Isolamento de Marca (White-Label):**
* O layout raiz deve renderizar dinamicamente o tema (cores primárias, secundárias, favicon e logo) a partir do estado do Tenant carregado na sessão.
* Resolução de rotas respeitando domínios CNAME personalizados cadastrados no Tenant.


4. **Componentização e TDD:**
* Componentes visuais atômicos devem residir em `/Shared/Components/`.
* Testes de componentes devem ser escritos utilizando **bUnit** com ciclo Red-Green-Refactor.



---

## 5. Documentação Viva & Padrão OpenAPI + Scalar

1. **Tag `<summary>` Universal:** Toda classe, interface, record, DTO, método e propriedade pública deve conter comentário de documentação XML legível.
2. **Pasta `/docs/modules`:** Para cada funcionalidade desenvolvida, adicione ou atualize o arquivo `.md` correspondente contendo:
* Descrição do caso de uso e regras de validação.
* Exemplo JSON do payload de entrada.
* Exemplo JSON da estrutura de retorno (comunicação do padrão `Result`).
* Casos de borda e erros de negócio mapeados.


3. **ADRs em `/docs/adr`:** Qualquer nova adição arquitetural (ex: introdução de fila de background jobs, estratégia de cache distribuído) deve ter seu arquivo `.md` registrado no formato Nygard (Título, Contexto, Decisão, Consequências).
4. **Configuração OpenAPI & Scalar:**
* A API deve configurar o gerador OpenAPI nativo do .NET 10.
* Expor o endpoint do Scalar interativo em `/scalar/v1` em ambientes de desenvolvimento e homologação.
* Todos os endpoints devem declarar atributos `[EndpointSummary]`, `[ProducesResponseType]` com códigos de status HTTP semânticos (200, 400, 404, 422).



---

## 6. Fluxo de Trabalho do Agente LLM (TDD Obrigatório)

Antes de gerar qualquer linha de código de implementação, siga estritamente o pipeline:

```text
[1. Escrever Teste com Falha (Red)]
       │
       ▼
[2. Implementar Contrato Mínimo e Executar Teste]
       │
       ▼
[3. Teste Passa (Green)]
       │
       ▼
[4. Refatorar Mantendo o Teste Verde (Refactor)]
       │
       ▼
[5. Escrever XML Docs (<summary>) & Atualizar /docs]

```

### Critérios de Aceite para Cada Tarefa Executada por IA

* [ ] O teste unitário/integração correspondente foi criado antes da implementação.
* [ ] A implementação não lança exceções para falhas de validação ou de negócio (usa `Result<T>`).
* [ ] Todas as novas entidades e métodos possuem tags XML `<summary>`.
* [ ] A rota foi versionada e descrita para o OpenAPI/Scalar.
* [ ] A operação respeita o contexto do Tenant atual (`TenantDbContext`).
* [ ] Efeito durável foi gravado na outbox na mesma transação; o handler HTTP não publica no RabbitMQ antes do `CommitAsync`. Payload sem segredo. Consumidor reusa o comando via `ICommandBus` e a política de ack.
* [ ] Binário novo passou por `IObjectStore` (ou porta do módulo sobre ela), com chave validada por `ObjectKey` e erro `Storage.*` estável. Sem `varbinary` novo, sem SDK S3 fora de `BuildingBlocks.Infrastructure` e sem MinIO exposto ao browser.
* [ ] Os documentos em `/docs` e eventuais ADRs foram devidamente atualizados.