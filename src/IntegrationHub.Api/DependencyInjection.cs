using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Api.Bootstrap;
using IntegrationHub.Api.ErrorHandling;
using IntegrationHub.Api.HealthChecks;
using IntegrationHub.Api.Swagger;
using IntegrationHub.Application;
using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Common.Metrics;
using IntegrationHub.Application.Ports;
using IntegrationHub.Connectors.Salesforce;
using IntegrationHub.Identity;
using IntegrationHub.Infrastructure;
using IntegrationHub.Persistence;
using IntegrationHub.Persistence.Context;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Wolverine;

namespace IntegrationHub.Api;

public static class DependencyInjection
{
    private const string EsquemaBearer = "Bearer";
    private const string MensagemDeCampoInvalido = "Valor ausente ou em formato inválido.";

    public static WebApplicationBuilder AddIntegrationHubApi(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton(TimeProvider.System);
        AdicionarTelemetria(builder);

        builder.Services
            .AddApplication(builder.Configuration)
            .AddPersistence(builder.Configuration)
            .AddInfrastructure()
            .AddSalesforceConnector(builder.Configuration)
            .AddKeycloakIdentity(builder.Configuration)
            .AddInjectableServices(typeof(DependencyInjection).Assembly);

        builder.Host.UseWolverine(opts =>
        {
            opts.ConfigurarWolverineComum(builder.Configuration, builder.Environment);
            // Os adapters do Keycloak e do Salesforce dependem de um HttpClient tipado, que o código gerado pelo Wolverine
            // não sabe montar.
            opts.CodeGeneration.AlwaysUseServiceLocationFor<IUsuarioPort>();
            opts.CodeGeneration.AlwaysUseServiceLocationFor<ICrmLeadPort>();
            opts.CodeGeneration.AlwaysUseServiceLocationFor<ICrmCasoPort>();
            opts.CodeGeneration.AlwaysUseServiceLocationFor<ICrmProdutoPort>();
            opts.CodeGeneration.AlwaysUseServiceLocationFor<ICrmContaPort>();
            opts.CodeGeneration.AlwaysUseServiceLocationFor<ICrmContatoPort>();
            opts.CodeGeneration.AlwaysUseServiceLocationFor<ICrmOportunidadePort>();
        });

        builder.Services.AddControllers().AddJsonOptions(opcoes => ConfigurarJson(opcoes.JsonSerializerOptions));
        builder.Services.AddApiVersioning(opcoes =>
            {
                opcoes.DefaultApiVersion = new ApiVersion(1, 0);
                opcoes.ApiVersionReader = new UrlSegmentApiVersionReader();
                opcoes.ReportApiVersions = true;
            })
            .AddMvc()
            .AddApiExplorer(opcoes =>
            {
                opcoes.GroupNameFormat = "'v'VVV";
                opcoes.SubstituteApiVersionInUrl = true;
            });
        builder.Services.AddProblemDetails(opcoes => opcoes.CustomizeProblemDetails = CompletarProblemDetails);
        builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(opcoes =>
            {
                opcoes.Authority = builder.Configuration["Autenticacao:Authority"];
                opcoes.Audience = builder.Configuration["Autenticacao:Audience"];
                opcoes.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
                // Fora do dev, o 401 não conta no WWW-Authenticate por que o token foi recusado.
                opcoes.IncludeErrorDetails = builder.Environment.IsDevelopment();
                opcoes.MapInboundClaims = false;
                opcoes.TokenValidationParameters.NameClaimType = "preferred_username";
                opcoes.TokenValidationParameters.RoleClaimType = "role";
            });

        // Rota nova nasce protegida: sem policy declarada, ainda exige usuário autenticado.
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Politicas.HubAnalista, politica => politica.RequireRole(Politicas.HubAnalista))
            .AddPolicy(Politicas.HubAdmin, politica => politica.RequireRole(Politicas.HubAdmin));

        builder.Services.AddRateLimiter(opcoes => ConfigurarLimites(opcoes, builder.Configuration));
        builder.Services.AddCors(opcoes => opcoes.AddDefaultPolicy(politica => politica
            .WithOrigins(builder.Configuration.GetSection("Seguranca:Cors:Origens").Get<string[]>() ?? [])
            .AllowAnyHeader()
            .AllowAnyMethod()));
        builder.Services.Configure<ForwardedHeadersOptions>(opcoes => ConfigurarProxyConfiavel(opcoes, builder.Configuration));

        AdicionarHealthChecks(builder.Services);
        AdicionarSwagger(builder.Services);
        builder.Services.AddHostedService<AdministradorInicialHostedService>();

        return builder;
    }

    public static WebApplication UseIntegrationHubApi(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        MapearHealthChecks(app);
        MapearSwagger(app);
        app.MapControllers();

        return app;
    }

    // O endpoint OTLP vem da variável padrão OTEL_EXPORTER_OTLP_ENDPOINT.
    private static void AdicionarTelemetria(WebApplicationBuilder builder)
    {
        builder.Services.AddOpenTelemetry()
            .ConfigureResource(recurso => recurso.AddService("integrationhub-api"))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddNpgsql()
                .AddSource("Wolverine"))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter("Wolverine")
                .AddMeter(IntegrationHubMetrics.Nome))
            .UseOtlpExporter();

        builder.Logging.AddOpenTelemetry(logs =>
        {
            logs.IncludeFormattedMessage = true;
            logs.IncludeScopes = true;
        });
    }

    private static void AdicionarHealthChecks(IServiceCollection services)
    {
        var tempoLimite = TimeSpan.FromSeconds(3);

        services.AddHttpClient<KeycloakHealthCheck>();
        services.AddHealthChecks()
            .AddDbContextCheck<IntegrationHubDbContext>(Dependencias.PostgreSql, tags: [Dependencias.Tag])
            .AddCheck<RabbitMqHealthCheck>(Dependencias.RabbitMq, failureStatus: null, tags: [Dependencias.Tag], timeout: tempoLimite)
            .AddCheck<KeycloakHealthCheck>(Dependencias.Keycloak, failureStatus: null, tags: [Dependencias.Tag], timeout: tempoLimite);
    }

    // Anônimos e fora do rate limit; respondem só Healthy ou Unhealthy, sem nome nem erro das dependências.
    private static void MapearHealthChecks(WebApplication app)
    {
        app.MapHealthChecks("/alive", new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous()
            .DisableRateLimiting();
        app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = registro => registro.Tags.Contains(Dependencias.Tag) })
            .AllowAnonymous()
            .DisableRateLimiting();
    }

    private static void AdicionarSwagger(IServiceCollection services)
    {
        services.ConfigureOptions<ConfigureSwaggerOptions>();
        services.AddSwaggerGen(opcoes =>
        {
            opcoes.AddSecurityDefinition(EsquemaBearer, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Token de acesso emitido pelo Keycloak."
            });
            opcoes.AddSecurityRequirement(documento => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(EsquemaBearer, documento)] = []
            });
        });
    }

    // Tela e JSON sem login só no Development; fora dele, só o JSON, com o papel hub.admin (a tela fica no Web).
    private static void MapearSwagger(WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapSwagger().AllowAnonymous();
            app.MapSwaggerUI("swagger", opcoes =>
                {
                    foreach (var versao in app.DescribeApiVersions())
                        opcoes.SwaggerEndpoint($"/swagger/{versao.GroupName}/swagger.json", versao.GroupName);
                })
                .AllowAnonymous();
        }
        else
        {
            app.MapSwagger().RequireAuthorization(Politicas.HubAdmin);
        }
    }

    // Nomes em camelCase, enum como texto, propriedade nula mantida no JSON e número só como número: o texto "10" no lugar
    // de um número é corpo inválido (o padrão do ASP.NET Core aceitaria).
    private static void ConfigurarJson(JsonSerializerOptions json)
    {
        json.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        json.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        json.NumberHandling = JsonNumberHandling.Strict;
        json.Converters.Add(new JsonStringEnumConverter());
    }

    private static void ConfigurarProxyConfiavel(ForwardedHeadersOptions opcoes, IConfiguration configuracao)
    {
        var redes = configuracao.GetSection("Seguranca:ProxyConfiavel:Redes").Get<string[]>() ?? [];

        opcoes.KnownProxies.Clear();
        opcoes.KnownIPNetworks.Clear();
        foreach (var rede in redes)
            opcoes.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(rede));

        // Com as duas listas vazias o middleware confiaria em qualquer origem; sem rede configurada, os cabeçalhos são ignorados.
        opcoes.ForwardedHeaders = redes.Length > 0
            ? ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
            : ForwardedHeaders.None;
    }

    private static void ConfigurarLimites(RateLimiterOptions opcoes, IConfiguration configuracao)
    {
        var porUsuario = configuracao.GetSection("Seguranca:RateLimit:PorUsuario");
        var salesforce = configuracao.GetSection("Seguranca:RateLimit:Salesforce");

        opcoes.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        opcoes.OnRejected = ResponderLimiteExcedidoAsync;

        opcoes.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(contexto =>
            RateLimitPartition.GetTokenBucketLimiter(Particao(RateLimitPolicies.PorUsuario, contexto), _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = porUsuario.GetValue<int>("Limite"),
                TokensPerPeriod = porUsuario.GetValue<int>("Reposicao"),
                ReplenishmentPeriod = porUsuario.GetValue<TimeSpan>("PeriodoReposicao"),
                QueueLimit = 0
            }));

        opcoes.AddPolicy(RateLimitPolicies.Salesforce, contexto =>
            RateLimitPartition.GetFixedWindowLimiter(Particao(RateLimitPolicies.Salesforce, contexto), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = salesforce.GetValue<int>("Limite"),
                Window = salesforce.GetValue<TimeSpan>("Janela"),
                QueueLimit = 0
            }));
    }

    // A partição é o sub do token já validado, nunca um valor que o cliente escolhe; sem usuário, o IP.
    private static string Particao(string politica, HttpContext contexto) =>
        contexto.User.FindFirst("sub")?.Value is { } sub
            ? $"{politica}:usuario:{sub}"
            : $"{politica}:ip:{contexto.Connection.RemoteIpAddress}";

    private static async ValueTask ResponderLimiteExcedidoAsync(OnRejectedContext contexto, CancellationToken cancellationToken)
    {
        if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
            contexto.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(espera.TotalSeconds).ToString(CultureInfo.InvariantCulture);

        var problemDetails = contexto.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto.HttpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = TitulosErro.LimiteDeRequisicoesExcedido,
                Extensions = { ["codigo"] = CodigosErro.LimiteDeRequisicoes }
            }
        });
    }

    // Todo erro sai com traceId; o que o ASP.NET Core gera sozinho (rota inexistente, corpo inválido) ganha título e código.
    private static void CompletarProblemDetails(ProblemDetailsContext contexto)
    {
        var problema = contexto.ProblemDetails;
        var status = problema.Status ?? contexto.HttpContext.Response.StatusCode;

        if (!problema.Extensions.ContainsKey("codigo"))
        {
            problema.Title = TitulosErro.DoStatus(status);
            problema.Extensions["codigo"] = CodigosErro.DoStatus(status);

            // Corpo que não pôde ser lido: a mensagem do ASP.NET Core vem em inglês e cita tipos .NET.
            if (problema is HttpValidationProblemDetails validacao)
            {
                foreach (var campo in validacao.Errors.Keys.ToList())
                    validacao.Errors[campo] = [MensagemDeCampoInvalido];
            }
        }

        problema.Extensions["traceId"] = Activity.Current?.Id ?? contexto.HttpContext.TraceIdentifier;
    }
}
