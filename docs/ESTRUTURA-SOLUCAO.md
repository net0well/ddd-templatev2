# Estrutura da solução

Uma solução (`IntegrationHub.slnx`), três executáveis (`Api`, `Jobs` e `Bff`), o app Angular (`Web`, fora da solução),
um projeto por sistema externo (na v1, só o Salesforce) e o projeto `Identity`, com o adapter do Keycloak para a gestão
de usuários, que só a Api usa.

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
│  ├─ IntegrationHub.Bff/              (host do front-end: login, sessão, entrega do app, repasse e tela do Swagger)
│  ├─ IntegrationHub.Web/              (app Angular, fora da .slnx: /rest, usuários, auditoria e páginas de aviso)
│  ├─ IntegrationHub.Application/
│  ├─ IntegrationHub.SharedKernel/     (base do domínio, sem pacote nem referência)
│  ├─ IntegrationHub.Domain/
│  ├─ IntegrationHub.Persistence/
│  ├─ IntegrationHub.Infrastructure/
│  ├─ IntegrationHub.Identity/         (adapter da Admin API do Keycloak para a gestão de usuários; só a Api referencia)
│  └─ Connectors/
│     └─ IntegrationHub.Connectors.Salesforce/   (consultas na hora e atualização imediata; só a Api registra até a Fase 3)
└─ tests/
   ├─ IntegrationHub.SharedKernel.Tests/
   ├─ IntegrationHub.Domain.Tests/
   ├─ IntegrationHub.Application.Tests/
   ├─ IntegrationHub.Identity.Tests/       (adapter do Keycloak com o WireMock, sem Docker)
   ├─ IntegrationHub.Connectors.Salesforce.Tests/   (conector do Salesforce com o WireMock, sem Docker)
   ├─ IntegrationHub.IntegrationTests/     (PostgreSQL e Keycloak em contêiner)
   ├─ IntegrationHub.Bff.Tests/
   └─ IntegrationHub.ArchitectureTests/
```

As pastas de dentro de cada projeto estão em [CONVENCOES-CODIGO.md](CONVENCOES-CODIGO.md). Na raiz de cada projeto só
ficam o `DependencyInjection.cs` (todo projeto que registra algo tem um) e, nos executáveis, o `Program.cs`; o resto vai
para pastas ([ADR-0036](adr/0036-sharedkernel-e-organizacao-de-pastas.md)).

### Identity

O `IntegrationHub.Identity` implementa o port `IUsuarioPort` da Application sobre a Admin API do Keycloak, com a
estrutura de um conector, mas fora da lista de conectores: o Keycloak é o provedor de identidade do hub, não um sistema de
dados do negócio ([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)). Só a Api o referencia, porque só ela
tem a credencial da conta de serviço.

```
IntegrationHub.Identity/
├─ Adapters/         KeycloakUsuarioAdapter (IUsuarioPort)
├─ Authentication/   IKeycloakTokenProvider · KeycloakTokenProvider · KeycloakAutenticacaoHandler
├─ Http/             KeycloakAdminClient (HttpClient tipado) · KeycloakIndisponivelHandler
├─ Options/          KeycloakOptions (seção Identidade:Keycloak)
├─ ExternalModels/   UserRepresentation · RoleRepresentation · CredentialRepresentation · ErrorRepresentation
│                    TokenResposta
├─ Mappers/          UsuarioMapper (representação do Keycloak ↔ DTO; papéis ↔ perfil)
└─ DependencyInjection.cs   (AddKeycloakIdentity)
```

### Bff e app Angular

O front-end é o app Angular `IntegrationHub.Web`, entregue pelo `IntegrationHub.Bff`, um host ASP.NET Core sem telas
([ADR-0040](adr/0040-front-end-angular-com-bff.md)). O Bff faz o login no Keycloak, guarda a sessão em cookie, entrega o
app, repassa `/api/...` para a Api com o token do usuário e serve a tela do Swagger (em `Development` e `Production`, só
para `hub.admin`) e, na Fase 4, o painel do Hangfire. Ele não referencia nenhum projeto de `src/`: fala com a Api só por
HTTP e registra os próprios serviços no `DependencyInjection.cs`, sem as interfaces `IInject*` do `Application`.

```
IntegrationHub.Bff/
├─ Authentication/   AutenticacaoEndpoints · Politicas · KeycloakRolesClaims · CookieRedirectEvents
│                    OidcTokenRefresher · OidcTokens · ResultadoRenovacao · SituacaoRenovacao · CookieOidcRefresher
├─ Erros/            ErroEndpoints (/erro)
├─ Navigation/       RotulosAmbiente
├─ Options/          AutenticacaoOptions · ApiOptions · StatusOptions · ObservabilidadeOptions · SwaggerOptions
│                    SpaOptions · LinkObservabilidade · UrlHelper
├─ Sessao/           SessaoEndpoints (/bff/sessao) · SessaoDto · LinkSessaoDto
├─ Spa/              SpaEndpoints (o build do app ou, no dev, o repasse para o ng serve)
├─ Swagger/          ApiForwardingTransform
├─ Properties/launchSettings.json   (https://localhost:7110)
├─ appsettings.json · appsettings.Development.json
├─ IntegrationHub.Bff.csproj        (na publicação, põe o build do Angular no wwwroot)
├─ DependencyInjection.cs
└─ Program.cs
```

O `IntegrationHub.Web` é um workspace do Angular CLI. O `src/app` se divide em `core/` (o que é do app inteiro),
`shared/` (apresentação reutilizável) e `features/` (uma pasta por área, com rotas lazy); as regras estão em
[CONVENCOES-CODIGO.md](CONVENCOES-CODIGO.md#14-front-end-angular).

```
IntegrationHub.Web/
├─ angular.json · package.json · package-lock.json · tsconfig*.json · eslint.config.js · knip.json
├─ public/           favicon.ico
└─ src/
   ├─ index.html · main.ts · styles.scss · _theme-colors.scss · test-setup.ts
   └─ app/
      ├─ app.ts · app.html · app.scss · app.spec.ts · app.config.ts · app.routes.ts
      ├─ core/
      │  ├─ browser/      window-location
      │  ├─ http/         csrf.interceptor · sessao-expirada.interceptor
      │  ├─ layout/       layout · barra-superior · menu-lateral (componentes) · regras/itens-menu
      │  ├─ sessao/       sessao · sessao.service · papel.guard · regras/rotulos-ambiente
      │  └─ tema/         tema.service · seletor-tema.component
      ├─ shared/
      │  ├─ aviso/        aviso.component
      │  ├─ cartao-aviso/ cartao-aviso.component
      │  ├─ datas/        pt-br-date-adapter
      │  ├─ dialogo-confirmacao/ dialogo-confirmacao.component
      │  ├─ formatos/     formatos
      │  ├─ paginador/    paginador.component · pagina
      │  └─ regras/       problema-api (status, código e erros do ProblemDetails)
      └─ features/
         ├─ status/       status.routes · pagina-status/ · dados/ (status.service, status)
         │                regras/ (painel-status, historico-sessao, janela-historico, escala-grafico, versao)
         │                componentes/ (painel-resumo, tabela-dependencias, grafico-tempo-resposta,
         │                historico-verificacoes)
         ├─ usuarios/     usuarios.routes · pagina-usuarios/ (lista) · pagina-usuario/ (detalhe e ações)
         │                componentes/ (tabela-usuarios, dados-usuario) · dados/ (usuarios.service, usuario)
         │                dialogos/ (criar, editar, trocar perfil, senha temporária)
         │                formularios/ (esquema-usuario) · regras/ (rotulos, acoes, mensagens, erros-formulario)
         ├─ auditoria/    auditoria.routes · pagina-auditoria/ · componentes/ (filtros-auditoria, tabela-auditoria)
         │                dados/ (auditoria.service, registro-auditoria) · regras/ (periodo-auditoria, rotulos-auditoria)
         └─ avisos/       avisos.routes · acesso-negado/ · nao-encontrada/ · regras/ (texto-acesso-negado)
```

As áreas `usuarios/` e `auditoria/` são só do `hub.admin` (o `papelGuard` da rota); a `status/` é do `hub.analista`.

Cada `.ts` de `src/app` tem o seu `.spec.ts` ao lado, quando é regra, serviço, guard, interceptor ou componente.

## 2. Projetos

| Projeto | Papel | Pacotes principais |
|---|---|---|
| `SharedKernel` | Base do domínio: `Entity`, `IBusinessRule`, `DomainException`, `BusinessRuleViolationException` | Nenhum |
| `Domain` | Núcleo: hoje, a auditoria (`RegistroAuditoria`, com as ações de usuário, a atualização imediata e as consultas ao Salesforce), o perfil dos usuários e as travas de acesso; nas Fases 3 e 4, cópias locais, execução de sincronismo e lote. Regras e interfaces dos repositórios | Nenhum (referencia só o `SharedKernel`) |
| `Application` | Casos de uso (Commands, Queries), ports (`IUsuarioPort` e os `ICrm*Port` do Salesforce), DTOs, métricas próprias (`IIntegrationHubMetrics`), interfaces de ciclo de vida | `WolverineFx` (`IMessageBus`, `[NonTransactional]`), `FluentValidation`, `Scrutor` |
| `Persistence` | Banco: `DbContext`, `SchemaHelper`, mapeamentos, repositórios, queries, migrations (hoje, a `CriarTabelaRegistrosAuditoria`) | EF Core, Npgsql, `EFCore.NamingConventions`, `WolverineFx.EntityFrameworkCore`; `Microsoft.EntityFrameworkCore.Design` só para fixar a versão que o `WolverineFx.EntityFrameworkCore` traz (`ExcludeAssets="build;analyzers"`) |
| `Infrastructure` | Configuração do Wolverine (persistência no PostgreSQL, transação do EF Core, validação); nas Fases 3 e 4, RabbitMQ, armazenamento do Hangfire e gerador de CSV | `WolverineFx.Postgresql`, `WolverineFx.FluentValidation`; depois, `WolverineFx.RabbitMQ`, `Hangfire.NetCore`, `Hangfire.PostgreSql`, `CsvHelper` |
| `Identity` | Adapter da Admin API do Keycloak para a gestão de usuários: token da conta de serviço, chamadas e tradução das respostas | `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.Caching.Hybrid` |
| `Connectors.Salesforce` | Adapters do Salesforce das consultas na hora e da atualização imediata: token, SOQL, `PATCH` e a tradução das respostas ([CONECTORES.md](CONECTORES.md#4-estrutura-e-registro)); a leitura incremental vem na Fase 3, e os lotes por sObject Collections e Bulk API 2.0, na Fase 4. Põe "Salesforce" em `conectores` na `/rest` | `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.Caching.Hybrid`; o `CsvHelper` entra com o Bulk API 2.0, na Fase 4 |
| `Api` | Executável HTTP | ASP.NET Core, JwtBearer, `Asp.Versioning.Mvc.ApiExplorer`, `Swashbuckle.AspNetCore`, `WolverineFx.RuntimeCompilation`, `Polly.Core` (novas tentativas do primeiro administrador), OpenTelemetry, health checks; `Microsoft.EntityFrameworkCore.Design` só para o `dotnet ef` (`PrivateAssets`) |
| `Jobs` | Executável de segundo plano (sem HTTP); hoje sobe só com as camadas de baixo, sem o conector do Salesforce, que ele volta a registrar na Fase 3 | Hoje, `Microsoft.Extensions.Hosting`; com as filas e o Hangfire, `Hangfire.NetCore`, `WolverineFx.RuntimeCompilation` e OpenTelemetry |
| `Bff` | Executável HTTP do front-end, sem telas: login pelo Keycloak, sessão em cookie, `/bff/sessao`, entrega do app Angular, repasse para a Api, tela do Swagger e página de erro | `Microsoft.AspNetCore.Authentication.OpenIdConnect`, `Yarp.ReverseProxy`, `Swashbuckle.AspNetCore.SwaggerUI`, OpenTelemetry |
| `Web` | App Angular, fora da `.slnx`: a `/rest`, usuários, auditoria, o menu, o tema e as páginas de aviso | Angular e Angular Material ([pacotes do npm](#pacotes-do-npm)) |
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
| `Identity` | `Application` (e só a Api o referencia) |
| `Api` | `Application`, `Persistence`, `Infrastructure`, `Identity`, `Connectors.Salesforce` |
| `Jobs` | `Application`, `Persistence`, `Infrastructure`, `Connectors.Salesforce` (a referência continua; o registro do conector volta na Fase 3) |
| `Bff` | Nada (fala com a Api por HTTP; [ADR-0040](adr/0040-front-end-angular-com-bff.md)) |
| `Web` | Nenhum projeto .NET: o app fala só com o Bff, por HTTP |
| `AppHost` | `Api`, `Jobs` e `Bff` (registrados pelo caminho com `AddDotnetProject`, sem referência de projeto; [ADR-0032](adr/0032-aspire-17-ambiente-local.md)) e o `Web` (pela pasta, com `AddViteApp`, só ao rodar localmente) |

**Proibido:**
- o `SharedKernel` depender de qualquer pacote ou projeto;
- o `Domain` depender de qualquer pacote ou de outro projeto além do `SharedKernel`;
- o `Application` depender de `Persistence`, `Infrastructure`, conectores, EF Core ou ASP.NET Core;
- um conector acessar o banco ou referenciar outro conector;
- o `Identity` usar pacote de banco ou de web, ou ser referenciado por outro projeto além da Api (o Jobs e o Bff não
  recebem a credencial da conta de serviço);
- o `Api` e o `Jobs` se referenciarem;
- o `Bff` referenciar qualquer projeto de `src/`.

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
NU1008). Todos são gratuitos. Versões conferidas em 03/12/2026, atualizadas na Fase 1 (09/12/2026), revistas na página
de status e na troca do front-end para o Angular (10/12/2026), na gestão de usuários (11/12/2026) e no conector do Salesforce
(14/12/2026):

| Pacote | Versão | Licença |
|---|---|---|
| `WolverineFx`, `WolverineFx.Postgresql`, `WolverineFx.EntityFrameworkCore`, `WolverineFx.FluentValidation`, `WolverineFx.RuntimeCompilation` | 6.67.0 ([ADR-0033](adr/0033-wolverinefx-6-67.md)); o `WolverineFx.RabbitMQ` entra com as filas, na Fase 3; a 7.x entra quando sair estável, com ADR próprio | MIT |
| `Hangfire.Core`, `Hangfire.AspNetCore`, `Hangfire.NetCore` | 1.8.25 | LGPL v3 |
| `Hangfire.PostgreSql` | 1.21.1 | LGPL v3 |
| `Swashbuckle.AspNetCore` | 11.0.1 (usa Microsoft.OpenApi 3.x) | MIT |
| `Swashbuckle.AspNetCore.SwaggerUI` (só a tela, no Bff) | 11.0.1 | MIT |
| `Yarp.ReverseProxy` (repasse para a Api e, no dev, para o `ng serve`, no Bff) | 2.3.0 (publica até `net8.0` e roda no .NET 10) | MIT |
| `Microsoft.AspNetCore.Authentication.OpenIdConnect` (login do Bff) | 10.0.16 | MIT |
| `Asp.Versioning.Mvc`, `Asp.Versioning.Mvc.ApiExplorer` | 10.2.1 | MIT |
| `Scrutor` | 7.0.0 | MIT |
| `FluentValidation` | 12.2.0 | Apache 2.0 |
| `CsvHelper` (exportações e Bulk API 2.0, na Fase 4) | 34.1.0 (a 34 reescreveu a configuração; exemplos da 33 não compilam) | MS-PL / Apache 2.0 |
| `Microsoft.EntityFrameworkCore`, `.Design` | 10.0.16 | MIT |
| `Npgsql.EntityFrameworkCore.PostgreSQL`, `Npgsql.OpenTelemetry` | 10.0.4 | PostgreSQL |
| `EFCore.NamingConventions` | 10.0.1 | Apache 2.0 |
| `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore` | 10.0.16 | MIT |
| `Microsoft.Extensions.Options.ConfigurationExtensions`, `Microsoft.Extensions.Options.DataAnnotations` | 10.0.16 | MIT |
| `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.Caching.Hybrid` (no `Identity` e no conector do Salesforce) | 10.11.1 | MIT |
| `Polly.Core` (novas tentativas do primeiro administrador na Api) | 8.9.1 | BSD-3 |
| `RabbitMQ.Client` (health check da Api) | 7.2.2 | Apache 2.0 / MPL 2.0 |
| `Microsoft.CodeAnalysis.BannedApiAnalyzers` | 5.6.0 | MIT |
| `Microsoft.Extensions.Hosting`, `Microsoft.Extensions.DependencyInjection` | 10.0.16 | MIT |
| `Microsoft.Bcl.Cryptography` (Api, Bff e os testes do `Identity` e do conector), referenciado só para fixar a versão corrigida da dependência do `Microsoft.IdentityModel.Tokens` e do `WireMock.Net` | 10.0.16 | MIT |
| `Microsoft.CodeAnalysis.CSharp` (só nos testes de arquitetura) | 5.12.0 | MIT |
| `Microsoft.CodeAnalysis`, `Microsoft.CodeAnalysis.Scripting`, `Microsoft.CodeAnalysis.Workspaces.MSBuild` (só nos testes de arquitetura e de integração, para alinhar o Roslyn acima do 5.0.0 que o `WolverineFx.RuntimeCompilation` e o `Microsoft.EntityFrameworkCore.Design` pedem) | 5.12.0 | MIT |
| `OpenTelemetry.Extensions.Hosting`, `.Exporter.OpenTelemetryProtocol` e as instrumentações de ASP.NET Core, HttpClient e runtime | 1.21.0 | Apache 2.0 |
| `Aspire.Hosting.AppHost`, `.Dotnet`, `.PostgreSQL`, `.RabbitMQ` | 17.0.0 ([ADR-0032](adr/0032-aspire-17-ambiente-local.md)) | MIT |
| `Aspire.Hosting.JavaScript` (o app Angular no AppHost, com `AddViteApp`) | 17.0.0 | MIT |
| `Aspire.Hosting.Keycloak` | 17.0.0-preview.1.26567.5 (só existe em preview) | MIT |
| `xunit.v3` | 4.0.3 (xUnit v3 sobre o Microsoft.Testing.Platform v2) | Apache 2.0 |
| `Microsoft.Extensions.TimeProvider.Testing` | 10.11.1 | MIT |
| `Microsoft.Extensions.Diagnostics.Testing` (o `MetricCollector<T>` dos testes da aplicação e do conector) | 10.11.1 | MIT |
| `FakeItEasy` | 9.0.1 | MIT |
| `Shouldly` | 4.3.0 | BSD-3 |
| `Testcontainers.PostgreSql`, `Testcontainers.RabbitMq` (também sobem o Keycloak dos testes do realm, com o `ContainerBuilder` genérico) | 4.17.0 | MIT |
| `Alba` | 9.0.0 | Apache 2.0 |
| `WireMock.Net` | 2.36.0 | Apache 2.0 |
| `Microsoft.AspNetCore.Mvc.Testing` (testes de integração e do Bff, com o Alba) | 10.0.16 | MIT |
| `AngleSharp` (lê o HTML da página de erro nos testes do Bff) | 1.10.1 | MIT |
| `TngTech.ArchUnitNET` (+ `.xUnitV3`) | 0.13.5 (fora por enquanto; [ADR-0037](adr/0037-testes-de-arquitetura-proprios.md)) | Apache 2.0 |

**Atualizar pacote:** só com motivo, uma biblioteca por vez, lendo as notas da versão. O WolverineFx 6 e 7 exige .NET 9
ou 10.

### Pacotes do npm

Os do app Angular (`src/IntegrationHub.Web`). O `package.json` traz a faixa aceita (`^22.3.0`), e o `package-lock.json`, a
versão instalada, que é a da tabela; o `npm ci` instala exatamente a do lock. Todos são gratuitos e de licença aberta.

| Pacote | Versão | Licença |
|---|---|---|
| `@angular/core`, `@angular/common`, `@angular/compiler`, `@angular/forms`, `@angular/platform-browser`, `@angular/router` | 22.3.3 | MIT |
| `@angular/material`, `@angular/cdk` (componentes e harnesses) | 22.3.3 | MIT |
| `@angular/cli`, `@angular/build` (build, `ng serve` e o runner dos testes) | 22.3.1 | MIT |
| `@angular/compiler-cli` | 22.3.3 | MIT |
| `material-icons` (fonte outlined dos ícones, servida pelo app) | 1.13.14 | Apache-2.0 |
| `rxjs` | 7.8.2 | Apache-2.0 |
| `tslib` | 2.9.1 | 0BSD |
| `typescript` | 6.0.3 | Apache-2.0 |
| `angular-eslint` (lint do Angular) | 22.8.0 | MIT |
| `eslint`, `@eslint/js`, `typescript-eslint` | 10.16.0, 10.0.1 e 8.75.0 | MIT |
| `knip` (código, exports e dependências sem uso) | 6.55.0 | ISC |
| `vitest` (runner dos testes, pelo Angular CLI) | 5.1.2 | MIT |
| `jsdom` (DOM dos testes) | 31.1.0 | MIT |
| `prettier` (formata o que o `ng generate` cria) | 3.10.2 | MIT |

**Atualizar pacote do npm:** pelo Angular CLI (`ng update`) para o Angular e o Angular Material, que migra o código junto;
os demais, um por vez, com o build, o lint, o `knip` e os testes verdes depois de cada um.

## 5. Aspire

Aspire 17 ([ADR-0032](adr/0032-aspire-17-ambiente-local.md)). Toda imagem tem a tag fixada no AppHost com
`WithImageTag`, para uma atualização do Aspire não trocar a versão sem aviso.

| Recurso | Nome no AppHost | Imagem | Porta |
|---|---|---|---|
| Api | `integrationhub-api` | — | 5000 |
| Jobs | `integrationhub-jobs` | — | — |
| Bff | `integrationhub-bff` | — | 7110, HTTPS (fixa: é o endereço que o realm aceita na volta do login) |
| Web (app Angular) | `integrationhub-web` | — | Dinâmica (o `ng serve`, só ao rodar localmente; o navegador usa o endereço do Bff) |
| PostgreSQL | `postgres`, banco `integrationhub-db` | `postgres:18.6` | 5432 (fixa) |
| pgAdmin | filho do `postgres` | `dpage/pgadmin4:9.19.0` | Dinâmica |
| RabbitMQ | `rabbitmq` | `rabbitmq:4.4-management` | Dinâmica no host (5672 no container); painel de gestão no dashboard |
| Keycloak | `keycloak` | `quay.io/keycloak/keycloak:26.8` (a mesma imagem que os testes de integração do realm sobem) | 8080 |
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
| Pacotes do npm | [`npm ci`](https://docs.npmjs.com/cli/commands/npm-ci), [`ng update`](https://angular.dev/cli/update), [Knip](https://knip.dev/) |
