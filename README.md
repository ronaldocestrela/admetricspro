# AdMetricsPro 🚀

> **SaaS de Gestão Unificada de Tráfego Pago** (Meta Ads, Google Ads, Bing Ads e TikTok Ads), multitenant com isolamento por banco de dados (*Database-per-Tenant*), desenvolvido sob a arquitetura de **Monólito Modular** em **.NET 10**.

---

## 📌 Visão Geral da Solução

O **AdMetricsPro** é uma plataforma corporativa para consolidação, monitoramento, governança e automação de anúncios em múltiplas redes. O sistema é composto por:

- **Backend (Web API):** Construído em ASP.NET Core (.NET 10), expondo endpoints RESTful semânticos, governança do catálogo central (`MasterDb`), provisionamento de tenants, régua de dunning, monitoramento de saúde/rate limits de APIs de mídia e documentação OpenAPI com interface viva **Scalar UI**.
- **Frontend (Blazor Server):** Aplicação interativa em Blazor Server (.NET 10) com renderização reativa em tempo real (SignalR), suporte nativo a personalização **White-Label** (cores primárias, secundárias, logos, favicons e remoção de marca) e console administrativo completo (Backoffice 360°).
- **Isolamento Multitenant Estrito:** Modelo *Database-per-Tenant* em SQL Server, onde cada inquilino possui banco isolado e criptografado para dados transacionais, administrado a partir do catálogo central `MasterDb`.

---

## Landing page pública

A rota `/` usa a composição visual da referência local `sendium-lp`, adaptada ao AdMetricsPro no WebApp Blazor Server. O conteúdo destaca fadiga de criativos, atribuição multicanal, MER, controle de orçamento e gestão de agências. Consulte a [análise, estrutura e condições comerciais da LP](docs/modules/landing-page.md).

## 🛠️ Tecnologias & Arquitetura

- **Linguagem & Runtime:** C# 14 / [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- **Host Web API:** ASP.NET Core 10 Web API
- **Frontend SPA:** Blazor Web App (Interactive Server Mode)
- **Persistência:** Entity Framework Core 10 com SQL Server
- **Documentação de API:** OpenAPI nativo do .NET 10 + [Scalar UI](https://scalar.com) em `/scalar/v1`
- **Padrão de Resposta:** `Result<T>` e erros tipados (sem lançamento de exceções de negócio)
- **Comunicação Inter-Módulos:** Mediador in-process Wolverine atrás de `ICommandBus` / `IEventPublisher`; efeito durável em RabbitMQ + outbox SQL
- **Testes Automatizados:** xUnit, FluentAssertions, bUnit (componentes Blazor) e [Testcontainers](https://testcontainers.com) (SQL Server para testes de integração)

---

## 📋 Pré-requisitos

Para rodar o projeto localmente, certifique-se de ter instalado em sua máquina:

1. **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)** (versão `10.0.100` ou superior)
   ```bash
   dotnet --version
   ```
2. **[Docker Desktop](https://www.docker.com/)** ou Docker Engine com Docker Compose (para subir a instância local do SQL Server e rodar testes com Testcontainers)
3. **Git** para controle de versão

---

## 🚀 Como Rodar Localmente (Passo a Passo)

### 1. Clonar o Repositório

```bash
git clone https://github.com/ronaldocestrela/admetricspro.git
cd admetricspro
```

### 2. Configurar o Arquivo `.env` (Segredos e Variáveis Locais)

O projeto utiliza um arquivo `.env` para centralizar credenciais sensíveis (senhas do SQL Server, connection strings, chaves simétricas JWT de impersonação e parâmetros operacionais), garantindo que nenhum segredo seja comitado no controle de versão.

Crie seu arquivo `.env` local a partir do modelo pré-configurado:

```bash
cp .env.example .env
```

> 🔒 **Segurança Garantida:** O arquivo `.env` está explicitamente ignorado no [.gitignore](file:///home/rony/LPR/AdMetricsPro/.gitignore). O arquivo de exemplo [.env.example](file:///home/rony/LPR/AdMetricsPro/.env.example) contém descrições detalhadas de cada variável.

### 3. Subir o Banco de Dados SQL Server via Docker

Com o `.env` criado, o `docker-compose.yml` lerá automaticamente as variáveis de ambiente parametrizadas (`MSSQL_SA_PASSWORD` e `MSSQL_PORT`):

```bash
docker compose up -d
```

> **Credenciais padrão do container (parametrizadas no `.env`):**
> - **Host:** `localhost,1433`
> - **Usuário:** `sa`
> - **Senha:** `YourStrong@Passw0rd!`
> - **Volume persistente:** `sqlserver-data`

---

### 4. Resolução Automática de Configurações via `.env`

Tanto o **Backend (WebApi)** quanto o **Frontend (WebApp)** e os testes leem o arquivo `.env` automaticamente no startup, resolvendo:
- `ConnectionStrings__MasterDb`: Cadeia de conexão do banco de dados `MasterCatalog`.
- `DatabaseMigrations__ApplyMasterMigrationsOnStartup`: Quando `true`, executa migrações no startup da WebApi.
- `SuperAdmin__Email`, `SuperAdmin__Password`, `SuperAdmin__FullName`, `SuperAdmin__Role`: Credenciais semeadas no startup para o usuário SuperAdmin do Backoffice.
- `ImpersonationJwt__SecretKey`: Chave criptográfica simétrica HMAC-SHA256 para tokens de Shadow Mode.
- `Api__BaseUrl`: URL da API consumida pelo Blazor Server (`https://localhost:7001` ou `http://localhost:5000`).

Os arquivos de configuração padrão já estão preparados para o ambiente de desenvolvimento local:

#### Backend (`src/Backend/WebApi/appsettings.Development.json` ou `appsettings.json`)
```json
{
  "ConnectionStrings": {
    "MasterDb": "Server=localhost,1433;Database=MasterCatalog;User Id=sa;Password=YourStrong@Passw0rd!;TrustServerCertificate=True;"
  },
  "DatabaseMigrations": {
    "ApplyMasterMigrationsOnStartup": true
  }
}
```

> 💡 **Dica:** Ativar `"ApplyMasterMigrationsOnStartup": true` faz com que o WebApi aplique automaticamente todas as migrações do catálogo `MasterCatalog` na inicialização e semeie o usuário `SuperAdmin` a partir do `.env`!

#### Frontend (`src/Frontend/WebApp/appsettings.Development.json` ou `appsettings.json`)
```json
{
  "ConnectionStrings": {
    "MasterDb": "Server=localhost,1433;Database=MasterCatalog;User Id=sa;Password=YourStrong@Passw0rd!;TrustServerCertificate=True;"
  },
  "Api": {
    "BaseUrl": "https://localhost:7001"
  }
}
```

---

### 4. Executar o Backend (WebApi)

Antes de executar a API localmente, confirme que o Docker Desktop/Engine está ativo e que o banco está saudável:

```bash
docker compose up -d --wait sqlserver
docker compose ps sqlserver
```

No WSL 2, habilite a integração da distribuição nas configurações do Docker Desktop. Se as migrações falharem com `TCP Provider, error: 35` ao acessar `localhost,1433`, verifique primeiro se o Docker está iniciado e o contêiner `admetricspro-sqlserver` está saudável. O comando `dotnet build` valida a compilação; a conexão e as migrações precisam ser verificadas executando a API. Após o teste, encerre a API com `Ctrl+C` (ou `docker compose stop webapi`, caso esteja em contêiner).

Abra um terminal e execute o projeto da API:

```bash
dotnet run --project src/Backend/WebApi/WebApi.csproj
```

Em Development o Wolverine compila os handlers em runtime (`WolverineFx.RuntimeCompilation`). A imagem de Production usa código pré-gerado (`TypeLoadMode.Static`). Antes do `dotnet publish -c Release`, grave os handlers:

```bash
ASPNETCORE_ENVIRONMENT=Testing DatabaseMigrations__ApplyMasterMigrationsOnStartup=false \
  dotnet run --project src/Backend/WebApi/WebApi.csproj -- codegen write
```

O comando escreve `src/Backend/WebApi/Internal/Generated`. Sem esses arquivos, o startup em Production falha com `MissingPreBuiltTypesException`. O [Dockerfile](src/Backend/WebApi/Dockerfile) executa o mesmo passo antes do publish.

Por padrão, a API será iniciada e estará acessível em:
- **HTTP:** `http://localhost:5000`
- **HTTPS:** `https://localhost:7001`

#### Endpoints Principais & Documentação Interativa:
- **Interface Scalar UI (Documentação Viva):** [`https://localhost:7001/scalar/v1`](https://localhost:7001/scalar/v1) ou [`http://localhost:5000/scalar/v1`](http://localhost:5000/scalar/v1)
- **Contrato OpenAPI v1 (JSON):** `http://localhost:5000/openapi/v1.json`
- **Health Check Operacional:** `GET http://localhost:5000/api/v1/health`

---

### 5. Executar o Backoffice Dedicado (Blazor Server - BackofficeApp)

O Backoffice é uma **aplicação administrativa separada e protegida**, com autenticação via ASP.NET Core Identity e papéis de acesso (`SuperAdmin` e `SupportTechnician`).

Em outro terminal, inicie a aplicação de Backoffice:

```bash
dotnet run --project src/Frontend/BackofficeApp/BackofficeApp.csproj
```

O Backoffice estará disponível em:
- **HTTP:** `http://localhost:5002`
- **HTTPS:** `https://localhost:7002`

#### Credenciais Padrão (.env):
- **E-mail:** `admin@admetricspro.local` (ou configurado em `SuperAdmin__Email`)
- **Senha:** `SuperAdmin@2026!` (ou configurada em `SuperAdmin__Password`)

#### Rotas Principais do Backoffice (Todas Protegidas por Autenticação):
- **Login Executivo:** `/login`
- **Dashboard Operacional:** `/` e `/dashboard` (`RequireBackofficeAccess`)
- **Diretório 360° de Inquilinos:** `/tenants` (`SuperAdmin`)
- **Gestão de Planos & Cotas:** `/plans` (`SuperAdmin`)
- **Monitor de Saúde & Rate Limits:** `/api-health` (`SuperAdmin,SupportTechnician`)
- **Feature Flags & Kill Switches:** `/feature-flags` (`SuperAdmin`)

---

### 6. Executar o Portal do Cliente / Tenant (Blazor WebApp)

Em outro terminal, inicie a aplicação Blazor do cliente/inquilino:

```bash
dotnet run --project src/Frontend/WebApp/WebApp.csproj
```

O portal estará disponível em:
- **HTTP:** `http://localhost:5130`
- **HTTPS:** `https://localhost:7285`

#### Rotas Principais do Portal:
- **Dashboard Unificado de Performance:** `/`

---

## 🧪 Executando os Testes Automatizados (TDD)

O projeto segue rigorosamente a metodologia TDD e conta com **100% de testes verdes**.

### Executar Toda a Suíte de Testes (430+ testes)

> ⚠️ **Atenção:** Certifique-se de que o Docker está em execução, pois a suíte de testes de integração utiliza o **Testcontainers** para subir uma instância efêmera e isolada do SQL Server automaticamente.

```bash
dotnet test
```

### Executar Testes por Categoria

- **Testes Unitários do Backend:**
  ```bash
  dotnet test tests/UnitTests/Backend/UnitTests.Backend.csproj
  ```
- **Testes Unitários do Frontend (bUnit):**
  ```bash
  dotnet test tests/UnitTests/Frontend/UnitTests.Frontend.csproj
  ```
- **Testes de Integração com Banco Real (Testcontainers MSSQL):**
  ```bash
  dotnet test tests/IntegrationTests/IntegrationTests.csproj
  ```
- **Testes de Aceitação da WebApi (`WebApplicationFactory`):**
  ```bash
  dotnet test tests/AcceptanceTests/AcceptanceTests.csproj
  ```

---

## 📂 Estrutura do Repositório

```text
.
├── docker-compose.yml              # Setup rápido do SQL Server local
├── AGENTS.md                       # Regras arquiteturais mandatárias e convenções de código
├── docs/                           # Documentação viva e especificações do sistema
│   ├── adr/                        # Architecture Decision Records (ADRs em formato Nygard)
│   ├── modules/                    # Especificação funcional detalhada de cada subsistema
│   └── roadmaps/                   # Planos de conformidade e entregas
├── src/
│   ├── Backend/
│   │   ├── BuildingBlocks/         # Kernel compartilhado (Result, Entity base, Interfaces globais)
│   │   ├── Modules/
│   │   │   └── Master/             # Catálogo central: Inquilinos, Planos, Dunning, Flags, Audit
│   │   └── WebApi/                 # Host ASP.NET Core 10, OpenAPI, Scalar UI, Controllers
│   └── Frontend/
│       ├── WebApp/                 # Blazor Server 10 (Portal do Tenant, White-Label)
│       └── BackofficeApp/          # Blazor Server 10 (Backoffice Dedicado, Identity, SuperAdmin)
└── tests/
    ├── UnitTests/                  # Testes unitários (Backend e Frontend via bUnit)
    ├── IntegrationTests/           # Testes de persistência com Testcontainers MSSQL
    └── AcceptanceTests/            # Testes de ponta a ponta com WebApplicationFactory
```

---

## 📜 Convenções de Código & Diretrizes

Antes de contribuir ou submeter alterações, consulte o arquivo [AGENTS.md](file:///home/rony/LPR/AdMetricsPro/AGENTS.md):
1. **Padronização `Result<T>`:** É expressamente proibido lançar exceções para fluxos de negócio ou validações. Toda operação retorna `Result` ou `Result<T>`.
2. **Documentação XML Mandatória:** Todo método, classe, interface, record e DTO público deve conter documentação XML completa (`<summary>`, `<param>`, `<returns>`).
3. **Isolamento de Tenants:** O `MasterDbContext` lida exclusivamente com o catálogo central; cada tenant opera isolado com seu respectivo `TenantDbContext`.
4. **TDD:** Escreva sempre o teste com falha (Red) antes de introduzir qualquer código de produção (Green & Refactor).

---

## 📄 Licença

Este projeto é de propriedade privada e confidencial. Todos os direitos reservados.
