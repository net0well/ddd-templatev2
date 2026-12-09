# Estrutura da solução

Uma solução (`IntegrationHub.slnx`), dois executáveis (`Api` e `Jobs`) e um projeto por sistema externo (na v1, só o
Salesforce).

## 1. Árvore

```
IntegrationHubV3/
├─ .editorconfig · .gitignore · NuGet.config
├─ global.json
├─ Directory.Build.props
├─ Directory.Packages.props
├─ BannedSymbols.txt
├─ IntegrationHub.slnx
├─ README.md
├─ docs/
├─ src/
│  ├─ IntegrationHub.AppHost/          (Realms/ do Keycloak e WireMock/ com as respostas simuladas do Salesforce)
│  ├─ IntegrationHub.Api/
│  ├─ IntegrationHub.Jobs/
│  ├─ IntegrationHub.Application/
│  ├─ IntegrationHub.SharedKernel/     (base do domínio, sem pacote nem referência)
│  ├─ IntegrationHub.Domain/
│  ├─ IntegrationHub.Persistence/
│  ├─ IntegrationHub.Infrastructure/
│  └─ Connectors/
│     └─ IntegrationHub.Connectors.Salesforce/
└─ tests/
   ├─ IntegrationHub.SharedKernel.Tests/
   ├─ IntegrationHub.Domain.Tests/
   ├─ IntegrationHub.Application.Tests/
   ├─ IntegrationHub.Connectors.Tests/
   ├─ IntegrationHub.IntegrationTests/
   └─ IntegrationHub.ArchitectureTests/
```

As pastas de dentro de cada projeto estão em [CONVENCOES-CODIGO.md](CONVENCOES-CODIGO.md). Na raiz de cada projeto só
ficam o `DependencyInjection.cs` (todo projeto que registra algo tem um) e, nos executáveis, o `Program.cs`; o resto vai
para pastas ([ADR-0036](adr/0036-sharedkernel-e-organizacao-de-pastas.md)).

O projeto `IntegrationHub.Web` (página `/rest`, tela do Swagger e painel do Hangfire) entra numa funcionalidade própria
([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md)).

## 2. Projetos

| Projeto | Papel | Pacotes principais |
|---|---|---|
| `SharedKernel` | Base do domínio: `Entity`, `IBusinessRule`, `DomainException`, `BusinessRuleViolationException` | Nenhum |
| `Domain` | Núcleo: cópias locais, execução de sincronismo, lote, regras e interfaces dos repositórios | Nenhum (referencia só o `SharedKernel`) |
| `Application` | Casos de uso (Commands, Queries), ports, DTOs, interfaces de ciclo de vida | `WolverineFx` (`IMessageBus`, `[NonTransactional]`), `FluentValidation`, `Scrutor` |
| `Persistence` | Banco: `DbContext`, `SchemaHelper`, mapeamentos, repositórios, queries, migrations | EF Core, Npgsql, `EFCore.NamingConventions`, `WolverineFx.EntityFrameworkCore` |
| `Infrastructure` | Mensageria, agendamento e arquivos: Wolverine + RabbitMQ, armazenamento do Hangfire, gerador de CSV | `WolverineFx.RabbitMQ`, `WolverineFx.Postgresql`, `WolverineFx.FluentValidation`, `Hangfire.NetCore`, `Hangfire.PostgreSql`, `CsvHelper` |
| `Connectors.Salesforce` | Adapters do Salesforce: token, SOQL, Bulk API 2.0 e CSV | `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.Caching.Hybrid`, `CsvHelper` |
| `Api` | Executável HTTP | ASP.NET Core, JwtBearer, `Asp.Versioning.Mvc.ApiExplorer`, `Swashbuckle.AspNetCore`, `WolverineFx.RuntimeCompilation`, `Polly.Core` (`ExecutionRejectedException`), OpenTelemetry, health checks; `Microsoft.EntityFrameworkCore.Design` só para o `dotnet ef` (`PrivateAssets`) |
| `Jobs` | Executável de segundo plano (sem HTTP) | `Hangfire.NetCore`, `WolverineFx.RuntimeCompilation`, OpenTelemetry |
| `AppHost` | Ambiente local | `Aspire.Hosting.*` |

## 3. Referências permitidas

| Projeto | Pode referenciar |
|---|---|
| `SharedKernel` | Nada |
| `Domain` | `SharedKernel` |
| `Application` | `Domain` |
| `Persistence` | `Application` |
| `Infrastructure` | `Application`, `Persistence` |
| `Connectors.Salesforce` (e futuros conectores) | `Application` |
| `Api` | `Application`, `Persistence`, `Infrastructure`, `Connectors.Salesforce` |
| `Jobs` | `Application`, `Persistence`, `Infrastructure`, `Connectors.Salesforce` |
| `AppHost` | `Api`, `Jobs` (registrados pelo caminho com `AddDotnetProject`, sem referência de projeto; [ADR-0032](adr/0032-aspire-17-ambiente-local.md)) |

**Proibido:**
- o `SharedKernel` depender de qualquer pacote ou projeto;
- o `Domain` depender de qualquer pacote ou de outro projeto além do `SharedKernel`;
- o `Application` depender de `Persistence`, `Infrastructure`, conectores, EF Core ou ASP.NET Core;
- um conector acessar o banco ou referenciar outro conector;
- o `Api` e o `Jobs` se referenciarem.

Os testes de arquitetura garantem essas regras ([TESTES.md](TESTES.md#7-testes-de-arquitetura)).

## 4. Arquivos da raiz

### `Directory.Build.props`

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest</AnalysisLevel>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" PrivateAssets="all" />
    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" />
  </ItemGroup>
</Project>
```

### `BannedSymbols.txt`

Proíbe na compilação o que tem substituto obrigatório:

```
P:System.DateTime.Now;Use TimeProvider
P:System.DateTime.UtcNow;Use TimeProvider
P:System.DateTimeOffset.Now;Use TimeProvider
P:System.DateTimeOffset.UtcNow;Use TimeProvider
M:System.Guid.NewGuid;Use Guid.CreateVersion7(agora)
M:System.Guid.CreateVersion7;Use Guid.CreateVersion7(agora) com o TimeProvider
```

A última linha proíbe só a sobrecarga **sem parâmetro** do `CreateVersion7`, que lê o relógio do sistema direto; a
sobrecarga `CreateVersion7(DateTimeOffset)` continua liberada.

### `global.json`

- **SDK:** .NET 10 (LTS, suportado até novembro de 2028), versão `10.0.404`, com `rollForward` `patch` (aceita só
  correções da mesma faixa).
- **Testes:** `"test": { "runner": "Microsoft.Testing.Platform" }`. O `xunit.v3` atual roda sobre o
  Microsoft.Testing.Platform v2, que o `dotnet test` do SDK do .NET 10 só executa nesse modo
  ([TESTES.md](TESTES.md#8-rodar)).

### `Directory.Packages.props`

Gerenciamento central de pacotes; nenhum `.csproj` declara versão (um `Version` no `PackageReference` dá o erro
NU1008). Todos são gratuitos. Versões conferidas em 03/12/2026 e atualizadas na Fase 1 (09/12/2026):

| Pacote | Versão | Licença |
|---|---|---|
| `WolverineFx`, `.RabbitMQ`, `.Postgresql`, `.EntityFrameworkCore`, `.FluentValidation`, `.RuntimeCompilation` | 6.67.0 ([ADR-0033](adr/0033-wolverinefx-6-67.md)); a 7.x entra quando sair estável, com ADR próprio | MIT |
| `Hangfire.Core`, `Hangfire.AspNetCore`, `Hangfire.NetCore` | 1.8.25 | LGPL v3 |
| `Hangfire.PostgreSql` | 1.21.1 | LGPL v3 |
| `Swashbuckle.AspNetCore` | 11.0.1 (usa Microsoft.OpenApi 3.x) | MIT |
| `Asp.Versioning.Mvc`, `Asp.Versioning.Mvc.ApiExplorer` | 10.2.1 | MIT |
| `Scrutor` | 7.0.0 | MIT |
| `FluentValidation` | 12.2.0 | Apache 2.0 |
| `CsvHelper` | 34.1.0 (a 34 reescreveu a configuração; exemplos da 33 não compilam) | MS-PL / Apache 2.0 |
| `Microsoft.EntityFrameworkCore`, `.Design` | 10.0.15 | MIT |
| `Npgsql.EntityFrameworkCore.PostgreSQL`, `Npgsql.OpenTelemetry` | 10.0.4 | PostgreSQL |
| `EFCore.NamingConventions` | 10.0.1 | Apache 2.0 |
| `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore` | 10.0.15 | MIT |
| `Microsoft.Extensions.Options.ConfigurationExtensions`, `Microsoft.Extensions.Options.DataAnnotations` | 10.0.15 | MIT |
| `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.Caching.Hybrid` | 10.x (entram com o conector, na Fase 2) | MIT |
| `Polly.Core` (a Api trata o `ExecutionRejectedException`) | 8.9.1 | BSD-3 |
| `RabbitMQ.Client` (health check da Api) | 7.2.2 | Apache 2.0 / MPL 2.0 |
| `Microsoft.CodeAnalysis.BannedApiAnalyzers` | 5.6.0 | MIT |
| `Microsoft.Extensions.Hosting`, `Microsoft.Extensions.DependencyInjection` | 10.0.15 | MIT |
| `Microsoft.CodeAnalysis.CSharp` (só nos testes de arquitetura) | 5.12.0 | MIT |
| `Microsoft.CodeAnalysis`, `Microsoft.CodeAnalysis.Scripting` (só nos testes de arquitetura e de integração, para alinhar o Roslyn acima do 5.0.0 que o `WolverineFx.RuntimeCompilation` fixa) | 5.12.0 | MIT |
| `OpenTelemetry.Extensions.Hosting`, `.Exporter.OpenTelemetryProtocol` e as instrumentações de ASP.NET Core, HttpClient e runtime | 1.21.0 | Apache 2.0 |
| `Aspire.Hosting.AppHost`, `.Dotnet`, `.PostgreSQL`, `.RabbitMQ` | 17.0.0 ([ADR-0032](adr/0032-aspire-17-ambiente-local.md)) | MIT |
| `Aspire.Hosting.Keycloak` | 17.0.0-preview.1.26567.5 (só existe em preview) | MIT |
| `xunit.v3` | 4.0.3 (xUnit v3 sobre o Microsoft.Testing.Platform v2) | Apache 2.0 |
| `Microsoft.Extensions.TimeProvider.Testing` | 10.11.1 | MIT |
| `FakeItEasy` | 9.0.1 | MIT |
| `Shouldly` | 4.3.0 | BSD-3 |
| `Testcontainers.PostgreSql`, `Testcontainers.RabbitMq` | 4.17.0 | MIT |
| `Alba` | 9.0.0 | Apache 2.0 |
| `WireMock.Net` | 2.36.0 | Apache 2.0 |
| `Microsoft.AspNetCore.Mvc.Testing` (testes de integração, com o Alba) | 10.0.15 | MIT |
| `TngTech.ArchUnitNET` (+ `.xUnitV3`) | 0.13.5 (fora por enquanto; [ADR-0037](adr/0037-testes-de-arquitetura-proprios.md)) | Apache 2.0 |

**Atualizar pacote:** só com motivo, uma biblioteca por vez, lendo as notas da versão. O WolverineFx 6 e 7 exige .NET 9
ou 10.

## 5. Aspire

Aspire 17 ([ADR-0032](adr/0032-aspire-17-ambiente-local.md)). Toda imagem tem a tag fixada no AppHost com
`WithImageTag`, para uma atualização do Aspire não trocar a versão sem aviso.

| Recurso | Nome no AppHost | Imagem | Porta |
|---|---|---|---|
| Api | `integrationhub-api` | — | 5000 |
| Jobs | `integrationhub-jobs` | — | — |
| PostgreSQL | `postgres`, banco `integrationhub-db` | `postgres:18.6` | 5432 (fixa) |
| pgAdmin | filho do `postgres` | `dpage/pgadmin4:9.19.0` | Dinâmica |
| RabbitMQ | `rabbitmq` | `rabbitmq:4.4-management` | Dinâmica no host (5672 no container); painel de gestão no dashboard |
| Keycloak | `keycloak` | `quay.io/keycloak/keycloak:26.8` | 8080 |
| WireMock (simula o Salesforce; desligável) | `wiremock` | `wiremock/wiremock:3.13.2` | Dinâmica |
| Grafana LGTM (opcional) | `observabilidade` | `grafana/otel-lgtm` (tag fixada quando entrar) | 3000 (Grafana) |

**Ao atualizar o Aspire:** conferir se as tags padrão da versão nova mudaram e decidir, uma a uma, se a imagem sobe
junto (o volume do PostgreSQL, por exemplo, não aceita troca de versão principal sem migração dos dados).

## 6. Referências

| Tema | Link oficial |
|---|---|
| Gerenciamento central de pacotes | [Central Package Management](https://learn.microsoft.com/nuget/consume-packages/central-package-management) |
| `Directory.Build.props` | [Customize the build by folder](https://learn.microsoft.com/visualstudio/msbuild/customize-by-directory) |
| `global.json` | [global.json overview](https://learn.microsoft.com/dotnet/core/tools/global-json) |
| Símbolos proibidos | [BannedApiAnalyzers](https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/BannedApiAnalyzers.Help.md) |
| Suporte do .NET 10 | [.NET support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core) |
| Versões dos pacotes | [WolverineFx no NuGet](https://www.nuget.org/packages/WolverineFx), [Hangfire.Core](https://www.nuget.org/packages/Hangfire.Core/), [CsvHelper](https://joshclose.github.io/CsvHelper/) |
