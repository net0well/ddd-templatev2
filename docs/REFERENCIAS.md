# Referências

Links oficiais de tudo o que o projeto usa, conferidos em 03/12/2026. Cada documento tem também uma seção
"Referências" com os links do seu tema.

- **Quando ler:** antes de implementar algo que dependa de uma biblioteca ou API externa, leia o link do tema, além do
  documento do projeto.
- **Se a documentação oficial contradisser um documento do projeto:** pare, registre a diferença e corrija o documento
  (ou abra um ADR) antes de seguir.
- **Microsoft Learn:** os links do ASP.NET Core usam `?view=aspnetcore-10.0`. O site abre na versão mais nova por padrão,
  que pode ser diferente da nossa.

## Processo e arquitetura

| Tema | Link |
|---|---|
| ADR (formato que usamos) | [Documenting Architecture Decisions (Nygard)](https://cognitect.com/blog/2011/11/15/documenting-architecture-decisions), [adr.github.io](https://adr.github.io/) |
| Spec-Driven Development | [TLC Spec-Driven](https://agent-skills.techleads.club/skills/tlc-spec-driven/), [EARS](https://alistairmavin.com/ears/); histórico: [GitHub Spec Kit](https://github.com/github/spec-kit) (funcionalidades 001 e 002) |
| Arquitetura hexagonal | [Hexagonal Architecture (Alistair Cockburn)](https://alistair.cockburn.us/hexagonal-architecture/) |
| CQRS | [CQRS (Martin Fowler)](https://martinfowler.com/bliki/CQRS.html), [CommandQuerySeparation](https://martinfowler.com/bliki/CommandQuerySeparation.html) |

## .NET

| Tema | Link |
|---|---|
| Suporte do .NET 10 (LTS até novembro de 2028) | [.NET support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core), [releases and support](https://learn.microsoft.com/dotnet/core/releases-and-support) |
| `TimeProvider` | [What is TimeProvider?](https://learn.microsoft.com/dotnet/standard/datetime/timeprovider-overview) |
| `FakeTimeProvider` | [Testing with FakeTimeProvider](https://learn.microsoft.com/dotnet/core/extensions/timeprovider-testing) |
| Guid v7 | [Guid.CreateVersion7](https://learn.microsoft.com/dotnet/api/system.guid.createversion7?view=net-10.0) |
| Tipos de data | [Compare types related to date and time](https://learn.microsoft.com/dotnet/standard/datetime/choosing-between-datetime), [DateOnly e TimeOnly](https://learn.microsoft.com/dotnet/standard/datetime/how-to-use-dateonly-timeonly) |
| Fusos e ICU | [FindSystemTimeZoneById](https://learn.microsoft.com/dotnet/api/system.timezoneinfo.findsystemtimezonebyid?view=net-10.0), [Globalization and ICU](https://learn.microsoft.com/dotnet/core/extensions/globalization-icu) |
| HybridCache | [HybridCache no ASP.NET Core](https://learn.microsoft.com/aspnet/core/performance/caching/hybrid?view=aspnetcore-10.0), [Caching in .NET](https://learn.microsoft.com/dotnet/core/extensions/caching), [HybridCacheEntryFlags](https://learn.microsoft.com/dotnet/api/microsoft.extensions.caching.hybrid.hybridcacheentryflags?view=net-10.0) |
| `IHttpClientFactory` e `DelegatingHandler` | [HTTP requests with IHttpClientFactory](https://learn.microsoft.com/aspnet/core/fundamentals/http-requests?view=aspnetcore-10.0), [Use the IHttpClientFactory](https://learn.microsoft.com/dotnet/core/extensions/httpclient-factory), [HttpClient guidelines](https://learn.microsoft.com/dotnet/fundamentals/networking/http/httpclient-guidelines) |
| Resiliência HTTP | [Build resilient HTTP apps](https://learn.microsoft.com/dotnet/core/resilience/http-resilience) |
| Options | [Options pattern](https://learn.microsoft.com/dotnet/core/extensions/options) |
| Métricas | [Creating metrics](https://learn.microsoft.com/dotnet/core/diagnostics/metrics-instrumentation), [Gauge&lt;T&gt;](https://learn.microsoft.com/dotnet/api/system.diagnostics.metrics.gauge-1?view=net-10.0) |
| Build | [Central Package Management](https://learn.microsoft.com/nuget/consume-packages/central-package-management), [Directory.Build.props](https://learn.microsoft.com/visualstudio/msbuild/customize-by-directory), [global.json](https://learn.microsoft.com/dotnet/core/tools/global-json), [BannedApiAnalyzers](https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/BannedApiAnalyzers.Help.md) |

## ASP.NET Core

| Tema | Link |
|---|---|
| Web APIs com controllers | [Create web APIs](https://learn.microsoft.com/aspnet/core/web-api/?view=aspnetcore-10.0), [OpenAPI metadata](https://learn.microsoft.com/aspnet/core/fundamentals/openapi/include-metadata?view=aspnetcore-10.0) |
| Versionamento | [aspnet-api-versioning](https://github.com/dotnet/aspnet-api-versioning), [URL Path Versioning](https://dotnet.github.io/aspnet-api-versioning/aspnet-core/how-to/version-by-url.html), [Swashbuckle integration](https://dotnet.github.io/aspnet-api-versioning/aspnet-core/docs/swashbuckle.html) |
| Swagger | [Swashbuckle.AspNetCore](https://github.com/domaindrivendev/Swashbuckle.AspNetCore) |
| Erros | [Handle errors in APIs](https://learn.microsoft.com/aspnet/core/fundamentals/error-handling-api?view=aspnetcore-10.0), [IExceptionHandler](https://learn.microsoft.com/aspnet/core/fundamentals/error-handling?view=aspnetcore-10.0), [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) |
| Autenticação e autorização | [JWT bearer](https://learn.microsoft.com/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0), [Claims](https://learn.microsoft.com/aspnet/core/security/authentication/claims?view=aspnetcore-10.0), [Policies e FallbackPolicy](https://learn.microsoft.com/aspnet/core/security/authorization/policies?view=aspnetcore-10.0) |
| Rate limit | [Rate limiting middleware](https://learn.microsoft.com/aspnet/core/performance/rate-limit?view=aspnetcore-10.0) |
| CORS e proxy | [CORS](https://learn.microsoft.com/aspnet/core/security/cors?view=aspnetcore-10.0), [Proxy e load balancer](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0) |
| Segredos no dev | [User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets?view=aspnetcore-10.0) |
| Health checks | [Health checks](https://learn.microsoft.com/aspnet/core/host-and-deploy/health-checks?view=aspnetcore-10.0) |
| BFF (login, sessão e arquivos do app) | [OpenID Connect Web (UI) authentication](https://learn.microsoft.com/aspnet/core/security/authentication/configure-oidc-web-authentication?view=aspnetcore-10.0), [Static file authorization](https://learn.microsoft.com/aspnet/core/fundamentals/static-files?view=aspnetcore-10.0#static-file-authorization), [Prevent CSRF attacks](https://learn.microsoft.com/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0) |

## Angular

| Tema | Link |
|---|---|
| Angular | [Style guide](https://angular.dev/style-guide), [Signals](https://angular.dev/guide/signals), [Route loading strategies](https://angular.dev/guide/routing/loading-strategies), [Angular CLI](https://angular.dev/tools/cli), [`ng update`](https://angular.dev/cli/update) |
| Testes | [Testing](https://angular.dev/guide/testing), [Component harnesses](https://angular.dev/guide/testing/component-harnesses-overview), [Vitest](https://vitest.dev/) |
| Angular Material | [Angular Material](https://material.angular.dev/) |
| Código sem uso | [Knip](https://knip.dev/) |
| No AppHost | [Aspire: JavaScript apps](https://aspire.dev/integrations/frameworks/javascript/) |

## EF Core e PostgreSQL

| Tema | Link |
|---|---|
| `DbContext` e modelo | [DbContext configuration](https://learn.microsoft.com/ef/core/dbcontext-configuration/), [Creating a model](https://learn.microsoft.com/ef/core/modeling/) |
| Owned types, backing fields, concorrência | [Owned entity types](https://learn.microsoft.com/ef/core/modeling/owned-entities), [Backing fields](https://learn.microsoft.com/ef/core/modeling/backing-field), [Concurrency](https://learn.microsoft.com/ef/core/saving/concurrency) |
| Migrations | [CLI](https://learn.microsoft.com/ef/core/cli/dotnet), [Applying migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying), [Design-time DbContext](https://learn.microsoft.com/ef/core/cli/dbcontext-creation) |
| Npgsql | [Date and time](https://www.npgsql.org/doc/types/datetime.html), [xmin](https://www.npgsql.org/efcore/modeling/concurrency.html), [ILike e collations](https://www.npgsql.org/efcore/misc/collations-and-case-sensitivity.html), [EFCore.NamingConventions](https://github.com/efcore/EFCore.NamingConventions) |

## Wolverine

| Tema | Link |
|---|---|
| Início e mediator | [Getting started](https://wolverinefx.net/introduction/getting-started.html), [Wolverine as Mediator](https://wolverinefx.net/tutorials/mediator.html), [Message Bus](https://wolverinefx.net/guide/messaging/message-bus.html) |
| Boas práticas | [Best practices](https://wolverinefx.net/introduction/best-practices.html) |
| Transação e outbox com EF Core | [Transactional middleware](https://wolverinefx.net/guide/durability/efcore/transactional-middleware.html), [Inbox/outbox](https://wolverinefx.net/guide/durability/efcore/outbox-and-inbox.html), [Durable messaging](https://wolverinefx.net/guide/durability/) |
| Durabilidade e líder | [Leadership and troubleshooting](https://wolverinefx.net/guide/durability/leadership-and-troubleshooting.html), [Node roles (7.0, ainda só no repositório)](https://github.com/JasperFx/wolverine/blob/main/docs/guide/durability/node-roles.md) |
| Consumidores | [Listeners](https://wolverinefx.net/guide/messaging/listeners.html), [Exclusive node processing](https://wolverinefx.net/guide/messaging/exclusive-node-processing.html) |
| RabbitMQ | [Transporte](https://wolverinefx.net/guide/messaging/transports/rabbitmq/), [Listening](https://wolverinefx.net/guide/messaging/transports/rabbitmq/listening.html), [Dead letter queues](https://wolverinefx.net/guide/messaging/transports/rabbitmq/deadletterqueues.html), [Object management](https://wolverinefx.net/guide/messaging/transports/rabbitmq/object-management.html) |
| Erros e validação | [Error handling](https://wolverinefx.net/guide/handlers/error-handling.html), [FluentValidation](https://wolverinefx.net/guide/handlers/fluent-validation.html) |
| Testes | [Testing](https://wolverinefx.net/guide/testing.html) |
| Versões | [WolverineFx no NuGet](https://www.nuget.org/packages/WolverineFx) |

## RabbitMQ

| Tema | Link |
|---|---|
| Filas quorum e limite de reentregas | [Quorum Queues](https://www.rabbitmq.com/docs/quorum-queues) |
| DLX | [Dead Letter Exchanges](https://www.rabbitmq.com/docs/dlx) |
| Cluster | [Clustering Guide](https://www.rabbitmq.com/docs/clustering), [rabbitmq-queues](https://www.rabbitmq.com/docs/man/rabbitmq-queues.8) |
| Mover mensagens | [Shovel](https://www.rabbitmq.com/docs/shovel), [Dynamic Shovels](https://www.rabbitmq.com/docs/shovel-dynamic) |
| Monitoramento | [Prometheus plugin](https://www.rabbitmq.com/docs/prometheus) |
| Kubernetes | [Cluster Operator](https://www.rabbitmq.com/kubernetes/operator/operator-overview) |
| Recursos removidos (espelhamento clássico) | [Deprecated features](https://www.rabbitmq.com/release-information/deprecated-features-list) |

## Hangfire

| Tema | Link |
|---|---|
| ASP.NET Core | [ASP.NET Core Applications](https://docs.hangfire.io/en/latest/getting-started/aspnet-core-applications.html) |
| Jobs recorrentes | [Performing Recurrent Tasks](https://docs.hangfire.io/en/latest/background-methods/performing-recurrent-tasks.html), [Upgrading to 1.8](https://docs.hangfire.io/en/latest/upgrade-guides/upgrading-to-hangfire-1.8.html) |
| Painel | [Using Dashboard UI](https://docs.hangfire.io/en/latest/configuration/using-dashboard.html) |
| Concorrência e tentativas | [Concurrency & Rate Limiting](https://docs.hangfire.io/en/latest/background-processing/throttling.html), [Dealing with Exceptions](https://docs.hangfire.io/en/latest/background-processing/dealing-with-exceptions.html) |
| Cancelamento | [Using Cancellation Tokens](https://docs.hangfire.io/en/latest/background-methods/using-cancellation-tokens.html) |
| Servidor separado | [Placing Processing into Another Process](https://docs.hangfire.io/en/latest/background-processing/placing-processing-into-another-process.html) |
| PostgreSQL | [Hangfire.PostgreSql](https://github.com/hangfire-postgres/Hangfire.PostgreSql) |

## Salesforce

| Tema | Link |
|---|---|
| Visão geral das APIs | [Trailhead: API Basics](https://trailhead.salesforce.com/content/learn/modules/api_basics), [REST API Developer Guide](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/intro_rest.htm) |
| Autenticação | [OAuth 2.0 Client Credentials Flow](https://help.salesforce.com/s/articleView?id=xcloud.remoteaccess_oauth_client_credentials_flow.htm&type=5), [External Client Apps](https://help.salesforce.com/s/articleView?id=xcloud.external_client_apps.htm&type=5), [Session policies](https://help.salesforce.com/s/articleView?id=xcloud.connected_app_manage_session_policies.htm&type=5) |
| Usuário de integração | [Salesforce Integration User](https://help.salesforce.com/s/articleView?id=platform.integration_user.htm&type=5) |
| Consultas | [Query](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/resources_query.htm), [QueryAll](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/resources_queryall.htm), [Query Options Header](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/headers_queryoptions.htm) |
| SOQL | [SOQL and SOSL Reference](https://developer.salesforce.com/docs/atlas.en-us.soql_sosl.meta/soql_sosl/sforce_api_calls_soql_sosl_intro.htm), [OFFSET](https://developer.salesforce.com/docs/atlas.en-us.soql_sosl.meta/soql_sosl/sforce_api_calls_soql_select_offset.htm), [datas](https://developer.salesforce.com/docs/atlas.en-us.soql_sosl.meta/soql_sosl/sforce_api_calls_soql_select_dateformats.htm), [escape de texto](https://developer.salesforce.com/docs/atlas.en-us.soql_sosl.meta/soql_sosl/sforce_api_calls_soql_select_quotedstringescapes.htm) |
| Campos de sistema | [System Fields (SystemModstamp)](https://developer.salesforce.com/docs/atlas.en-us.object_reference.meta/object_reference/system_fields.htm) |
| Escrita pela REST | [Update a Record](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/dome_update_fields.htm), [sObject Collections](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/resources_composite_sobjects_collections.htm) |
| Bulk API 2.0 | [Guia e quando usar](https://developer.salesforce.com/docs/platform/api-asynch/guide/asynch-api-intro.html), [Preparar o CSV](https://developer.salesforce.com/docs/platform/api-asynch/guide/datafiles-prepare-csv.html), [Estados do job](https://developer.salesforce.com/docs/platform/api-asynch/guide/bulk-api-2-job-states.html), [Falhas](https://developer.salesforce.com/docs/platform/api-asynch/guide/get-job-failed-results.html) |
| Limites | [Limites de API](https://developer.salesforce.com/docs/platform/salesforce-app-limits-cheatsheet/guide/salesforce-app-limits-platform-api.html), [Limites do Bulk API](https://developer.salesforce.com/docs/platform/salesforce-app-limits-cheatsheet/guide/salesforce-app-limits-platform-bulkapi.html), [Header de uso](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/headers_api_usage.htm) |
| Erros | [Status Codes and Error Responses](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/errorcodes.htm) |
| Lixeira | [Recycle Bin](https://help.salesforce.com/s/articleView?id=xcloud.home_delete.htm&type=5) |
| Org de desenvolvimento | [Developer Edition](https://developer.salesforce.com/signup), [expiração por inatividade](https://help.salesforce.com/s/articleView?id=xcloud.admin_de_org_expiration.htm&type=5) |

**Acesso às páginas:** o site developer.salesforce.com bloqueia leitura automática (ferramentas e scripts recebem 403);
abra os links no navegador.

## Identidade

| Tema | Link |
|---|---|
| Keycloak | [Server Administration Guide](https://www.keycloak.org/docs/latest/server_admin/index.html), [Audience](https://www.keycloak.org/docs/latest/server_admin/index.html#audience-support), [Import/export de realms](https://www.keycloak.org/server/importExport), [OIDC endpoints](https://www.keycloak.org/securing-apps/oidc-layers) |

## Observabilidade

| Tema | Link |
|---|---|
| OpenTelemetry no .NET | [.NET observability with OpenTelemetry](https://learn.microsoft.com/dotnet/core/diagnostics/observability-with-otel) |
| Instrumentações (query string mascarada) | [ASP.NET Core](https://github.com/open-telemetry/opentelemetry-dotnet-contrib/blob/main/src/OpenTelemetry.Instrumentation.AspNetCore/README.md), [HttpClient](https://github.com/open-telemetry/opentelemetry-dotnet-contrib/blob/main/src/OpenTelemetry.Instrumentation.Http/README.md) |
| Collector | [OpenTelemetry Collector](https://opentelemetry.io/docs/collector/) |
| Grafana | [Loki](https://grafana.com/docs/grafana/latest/datasources/loki/), [Tempo](https://grafana.com/docs/grafana/latest/datasources/tempo/), [Prometheus](https://grafana.com/docs/grafana/latest/datasources/prometheus/), [Alerting](https://grafana.com/docs/grafana/latest/alerting/), [docker-otel-lgtm](https://github.com/grafana/docker-otel-lgtm) |

## Ambiente local

| Tema | Link |
|---|---|
| Aspire | [What is Aspire?](https://aspire.dev/get-started/what-is-aspire/), [AppHost](https://aspire.dev/get-started/app-host/), [PostgreSQL](https://aspire.dev/integrations/databases/postgres/postgres-host/), [RabbitMQ](https://aspire.dev/integrations/messaging/rabbitmq/rabbitmq-host/), [Keycloak](https://aspire.dev/integrations/security/keycloak/), [Parâmetros](https://aspire.dev/fundamentals/external-parameters/) |
| WireMock (container) | [Docker](https://wiremock.org/docs/standalone/docker/), [Request matching](https://wiremock.org/docs/request-matching/), [Response templating](https://wiremock.org/docs/response-templating/) |

## Bibliotecas de aplicação

| Tema | Link |
|---|---|
| Scrutor | [Scanning](https://github.com/khellang/Scrutor#scanning) |
| FluentValidation | [Built-in validators](https://docs.fluentvalidation.net/en/latest/built-in-validators.html), [Collections](https://docs.fluentvalidation.net/en/latest/collections.html), [Custom validators](https://docs.fluentvalidation.net/en/latest/custom-validators.html), [Localization](https://docs.fluentvalidation.net/en/latest/localization.html) |
| CsvHelper 34 | [Getting started](https://joshclose.github.io/CsvHelper/getting-started.html), [Writing](https://joshclose.github.io/CsvHelper/writing.html), [Reading](https://joshclose.github.io/CsvHelper/reading.html) |

## Testes

| Tema | Link |
|---|---|
| xUnit v3 | [Getting started](https://xunit.net/docs/getting-started/v3/getting-started) |
| Dublês e asserções | [FakeItEasy](https://fakeiteasy.github.io/docs/stable/), [Shouldly](https://docs.shouldly.org/documentation/equality/shouldbe) |
| Integração | [Integration tests no ASP.NET Core](https://learn.microsoft.com/aspnet/core/test/integration-tests?view=aspnetcore-10.0), [Alba](https://jasperfx.github.io/alba/guide/gettingstarted.html) |
| Containers | [Testcontainers PostgreSQL](https://dotnet.testcontainers.org/modules/postgres/), [Testcontainers RabbitMQ](https://dotnet.testcontainers.org/modules/rabbitmq/) |
| Simulação HTTP | [WireMock.Net](https://wiremock.org/dotnet/) |
| Arquitetura | [ArchUnitNET](https://archunitnet.readthedocs.io/en/latest/) |
