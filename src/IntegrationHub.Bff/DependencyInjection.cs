using System.Security.Claims;
using IntegrationHub.Bff.Authentication;
using IntegrationHub.Bff.Erros;
using IntegrationHub.Bff.Options;
using IntegrationHub.Bff.Sessao;
using IntegrationHub.Bff.Spa;
using IntegrationHub.Bff.Swagger;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace IntegrationHub.Bff;

public static class DependencyInjection
{
    // Rota do app, que mostra o aviso a quem não tem o papel.
    private const string PaginaDeAcessoNegado = "/acesso-negado";

    public static WebApplicationBuilder AddIntegrationHubBff(this WebApplicationBuilder builder)
    {
        AdicionarTelemetria(builder);

        // Fora do Development, o secret do client e o token do usuário só trafegam cifrados.
        AdicionarOpcoes<AutenticacaoOptions>(builder, AutenticacaoOptions.Secao)
            .Validate(autenticacao => builder.Environment.IsDevelopment() || UrlHelper.EhHttps(autenticacao.Authority),
                "Autenticacao:Authority deve usar https fora do Development.");
        AdicionarOpcoes<ApiOptions>(builder, ApiOptions.Secao)
            .Validate(api => builder.Environment.IsDevelopment() || UrlHelper.EhHttps(api.UrlBase),
                "Api:UrlBase deve usar https fora do Development.");
        AdicionarOpcoes<StatusOptions>(builder, StatusOptions.Secao);
        AdicionarOpcoes<ObservabilidadeOptions>(builder, ObservabilidadeOptions.Secao);
        AdicionarOpcoes<SwaggerOptions>(builder, SwaggerOptions.Secao);
        // O ng serve só roda no desenvolvimento; fora dele, o BFF entrega o build.
        AdicionarOpcoes<SpaOptions>(builder, SpaOptions.Secao)
            .Validate(spa => spa.UrlDesenvolvimento is null || builder.Environment.IsDevelopment(),
                "Spa:UrlDesenvolvimento só é aceita no Development.");

        builder.Services.AddSingleton(TimeProvider.System);
        AdicionarAutenticacao(builder);
        builder.Services.AddHealthChecks();
        builder.Services.AddRouting(opcoes => opcoes.ConstraintMap.Add(RotaAppConstraint.Nome, typeof(RotaAppConstraint)));
        builder.Services.AddHttpForwarder();
        builder.Services.Configure<ForwardedHeadersOptions>(opcoes => ConfigurarProxyConfiavel(opcoes, builder.Configuration));

        return builder;
    }

    public static WebApplication UseIntegrationHubBff(this WebApplication app)
    {
        // Atrás do ingress, o esquema e o IP do navegador vêm dos cabeçalhos dele: o login monta o redirect_uri em https.
        app.UseForwardedHeaders();

        // Fora do Development, erro não tratado vira a página de erro, sem pilha. Sem páginas de status: 401 e 403 das
        // chamadas repassadas continuam sem corpo.
        if (!app.Environment.IsDevelopment())
            app.UseExceptionHandler("/erro", createScopeForErrors: true);

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseSpa();
        MapearHealthCheck(app);
        app.MapAutenticacao();
        app.MapSessao();
        app.MapErro();
        MapearRepasseParaAApi(app);
        MapearTelaDoSwagger(app);

        return app;
    }

    // O endpoint OTLP vem da variável padrão OTEL_EXPORTER_OTLP_ENDPOINT.
    private static void AdicionarTelemetria(WebApplicationBuilder builder)
    {
        builder.Services.AddOpenTelemetry()
            .ConfigureResource(recurso => recurso.AddService("integrationhub-bff"))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation())
            .UseOtlpExporter();

        builder.Logging.AddOpenTelemetry(logs =>
        {
            logs.IncludeFormattedMessage = true;
            logs.IncludeScopes = true;
        });

        // O YARP registra em Information o caminho repassado, com a query, que pode trazer dado pessoal.
        builder.Logging.AddFilter("Yarp", LogLevel.Warning);
    }

    // Login pelo Keycloak (code + PKCE) com a sessão num cookie; os tokens ficam dentro do cookie cifrado, nunca no
    // navegador em texto. Sem offline_access: o Keycloak já devolve o refresh token na sessão normal.
    private static void AdicionarAutenticacao(WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication(opcoes =>
            {
                opcoes.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                opcoes.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddCookie(opcoes =>
            {
                opcoes.Cookie.HttpOnly = true;
                opcoes.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                opcoes.Cookie.SameSite = SameSiteMode.Lax;
                opcoes.LoginPath = "/authentication/login";
                opcoes.AccessDeniedPath = PaginaDeAcessoNegado;
                opcoes.Events.OnRedirectToLogin = CookieRedirectEvents.SemSessao;
                opcoes.Events.OnRedirectToAccessDenied = CookieRedirectEvents.SemPermissao;
                opcoes.Events.OnValidatePrincipal = contexto =>
                    contexto.HttpContext.RequestServices.GetRequiredService<CookieOidcRefresher>().ValidarAsync(contexto);
            })
            .AddOpenIdConnect(opcoes =>
            {
                opcoes.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                opcoes.ResponseType = OpenIdConnectResponseType.Code;
                opcoes.SaveTokens = true;
                opcoes.MapInboundClaims = false;
                opcoes.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
                // Renovação travada não segura a consulta da /rest além do limite usado para a Api.
                opcoes.BackchannelTimeout = TimeSpan.FromSeconds(10);
                opcoes.TokenValidationParameters.NameClaimType = "preferred_username";
                opcoes.TokenValidationParameters.RoleClaimType = KeycloakRolesClaims.ClaimDoPapel;
                opcoes.Events.OnTokenValidated = contexto =>
                {
                    if (contexto.Principal?.Identity is ClaimsIdentity identidade)
                        KeycloakRolesClaims.Adicionar(identidade);

                    return Task.CompletedTask;
                };
                // O destino depois do login é o caminho pedido sem sessão; um caminho como //site-externo o navegador lê
                // como outro site. Só endereço do próprio BFF; o resto volta para a /rest.
                opcoes.Events.OnRedirectToIdentityProvider = contexto =>
                {
                    if (!RedirectHttpResult.IsLocalUrl(contexto.Properties.RedirectUri))
                        contexto.Properties.RedirectUri = AutenticacaoEndpoints.PaginaInicial;

                    return Task.CompletedTask;
                };
                // Sem a sessão do BFF não há id token para o logout do Keycloak, que então exige o client_id junto com o
                // post_logout_redirect_uri.
                opcoes.Events.OnRedirectToIdentityProviderForSignOut = contexto =>
                {
                    if (string.IsNullOrEmpty(contexto.ProtocolMessage.IdTokenHint))
                        contexto.ProtocolMessage.ClientId = contexto.Options.ClientId;

                    return Task.CompletedTask;
                };
            });

        // Authority, client e secret vêm das options validadas na subida.
        builder.Services.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
            .Configure<IOptions<AutenticacaoOptions>>((opcoes, autenticacao) =>
            {
                opcoes.Authority = autenticacao.Value.Authority;
                opcoes.ClientId = autenticacao.Value.ClientId;
                opcoes.ClientSecret = autenticacao.Value.ClientSecret;
            });

        builder.Services.AddSingleton<OidcTokenRefresher>();
        builder.Services.AddSingleton<CookieOidcRefresher>();
        // Token do formulário de logout, entregue ao app em /bff/sessao. Em https o cookie só volta por conexão cifrada.
        builder.Services.AddAntiforgery(opcoes =>
        {
            opcoes.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            opcoes.Cookie.HttpOnly = true;
            opcoes.Cookie.SameSite = SameSiteMode.Strict;
        });

        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Politicas.HubAdmin, politica => politica.RequireRole(Politicas.PapelHubAdmin))
            .AddPolicy(Politicas.HubAdminApi, politica => politica
                .AddAuthenticationSchemes(CookieAuthenticationDefaults.AuthenticationScheme)
                .RequireRole(Politicas.PapelHubAdmin))
            .AddPolicy(Politicas.HubAnalistaApi, politica => politica
                .AddAuthenticationSchemes(CookieAuthenticationDefaults.AuthenticationScheme)
                .RequireRole(Politicas.PapelHubAnalista))
            .AddPolicy(Politicas.SessaoApi, politica => politica
                .AddAuthenticationSchemes(CookieAuthenticationDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser());
    }

    // Configuração inválida impede a subida; a mensagem de cada erro nomeia a chave.
    private static OptionsBuilder<TOpcoes> AdicionarOpcoes<TOpcoes>(WebApplicationBuilder builder, string secao) where TOpcoes : class =>
        builder.Services.AddOptions<TOpcoes>()
            .Bind(builder.Configuration.GetSection(secao))
            .ValidateDataAnnotations()
            .ValidateOnStart();

    // As chamadas do app a /api, o JSON e o "Try it out" da tela do Swagger chegam à Api por aqui, com o token do usuário.
    // Sem sessão ou sem o papel, 401 e 403 sem redirecionar e sem chamar a Api; a Api que falha não é chamada de novo.
    // O /api exige só o hub.analista (que o hub.admin inclui): o 403 da Api numa rota de hub.admin volta sem mudança.
    private static void MapearRepasseParaAApi(WebApplication app)
    {
        var api = app.Services.GetRequiredService<IOptions<ApiOptions>>().Value.UrlBase;
        app.MapForwarder("/swagger/{versao}/swagger.json", api, ApiForwardingTransform.Configurar)
            .RequireAuthorization(Politicas.HubAdminApi);
        app.MapForwarder("/api/{**caminho}", api, ApiForwardingTransform.Configurar)
            .RequireAuthorization(Politicas.HubAnalistaApi);
    }

    // Uma entrada por versão de Swagger:Versoes; o documento de cada uma vem da Api pelo repasse. A tela põe o X-CSRF em
    // toda chamada que faz, a busca do JSON e o "Try it out".
    private static void MapearTelaDoSwagger(WebApplication app)
    {
        var versoes = app.Services.GetRequiredService<IOptions<SwaggerOptions>>().Value.Versoes;
        app.MapSwaggerUI("swagger", opcoes =>
            {
                foreach (var versao in versoes)
                    opcoes.SwaggerEndpoint($"/swagger/{versao}/swagger.json", versao);
                opcoes.UseRequestInterceptor($"(req) => {{ req.headers['{ApiForwardingTransform.CabecalhoCsrf}'] = '1'; return req; }}");
            })
            .RequireAuthorization(Politicas.HubAdmin);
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

    // Anônimo e sem checar nada: responde só Healthy enquanto o processo está de pé.
    private static void MapearHealthCheck(WebApplication app) =>
        app.MapHealthChecks("/alive", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
}
