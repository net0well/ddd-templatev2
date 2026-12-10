using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

var senhaPostgres = builder.AddParameter("postgres-senha", secret: true);
var senhaUsuariosTeste = builder.AddParameter("keycloak-senha-usuarios-teste", secret: true);
var segredoClientWeb = builder.AddParameter("keycloak-segredo-client-web", secret: true);

var postgres = builder.AddPostgres("postgres", password: senhaPostgres)
    .WithImageTag("18.6")
    .WithHostPort(5432)
    .WithDataVolume()
    .WithPgAdmin(pgAdmin => pgAdmin.WithImageTag("9.19.0"));
var banco = postgres.AddDatabase("integrationhub-db", "integrationhub");

var rabbitMq = builder.AddRabbitMQ("rabbitmq")
    .WithManagementPlugin()
    .WithImageTag("4.4-management")
    .WithDataVolume();

// O realm usa ${SENHA_USUARIOS_TESTE} como senha dos usuários de teste e ${SEGREDO_CLIENT_WEB} como secret do client
// integrationhub-web.
var keycloak = builder.AddKeycloak("keycloak", 8080)
    .WithImageTag("26.8")
    .WithDataVolume()
    .WithRealmImport("./Realms")
    .WithEnvironment("SENHA_USUARIOS_TESTE", senhaUsuariosTeste)
    .WithEnvironment("SEGREDO_CLIENT_WEB", segredoClientWeb);

var api = builder.AddDotnetProject("integrationhub-api", "../IntegrationHub.Api/IntegrationHub.Api.csproj")
    .WithReference(banco).WaitFor(banco)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(keycloak).WaitFor(keycloak)
    // O endpoint principal do Keycloak se chama http, mas sobe em HTTPS com o certificado de desenvolvimento.
    .WithEnvironment("Autenticacao__Authority", ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/integrationhub"))
    .WithEnvironment("Autenticacao__Audience", "integrationhub-api")
    .WithExternalHttpEndpoints();

// A porta https fixa (7110) vem do launchSettings do Web: é a que o realm aceita na volta do login e da saída.
var web = builder.AddDotnetProject("integrationhub-web", "../IntegrationHub.Web/IntegrationHub.Web.csproj")
    .WaitFor(keycloak)
    .WaitFor(api)
    .WithEnvironment("Autenticacao__Authority", ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/integrationhub"))
    .WithEnvironment("Autenticacao__ClientId", "integrationhub-web")
    .WithEnvironment("Autenticacao__ClientSecret", segredoClientWeb)
    .WithEnvironment("Api__UrlBase", api.GetEndpoint("http"))
    .WithExternalHttpEndpoints();

// O link "Painel do Aspire" do Web já entra no painel: é a URL de login com o token que o Aspire gerou nesta subida. Ele
// só aparece dentro do Web, depois do login; fora dele, o painel continua pedindo o token.
var urlPainel = builder.Configuration["ASPNETCORE_URLS"]?.Split(';')
    .FirstOrDefault(url => url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
if (urlPainel is not null && builder.Configuration["AppHost:BrowserToken"] is { Length: > 0 } tokenPainel)
    web.WithEnvironment("Observabilidade__Links__0__Nome", "Painel do Aspire")
        .WithEnvironment("Observabilidade__Links__0__Url", $"{urlPainel.TrimEnd('/')}/login?t={Uri.EscapeDataString(tokenPainel)}");

// O app Angular em modo de desenvolvimento (ng serve, que usa o Vite por dentro, com recarga ao salvar). O Aspire escolhe
// a porta e o Web repassa para ele o que não atende; o navegador continua no endereço do Web. Na publicação o build do
// Angular vai dentro do Web, então o recurso só existe ao rodar localmente.
if (builder.ExecutionContext.IsRunMode)
{
    var webClient = builder.AddViteApp("integrationhub-web-client", "../IntegrationHub.Web.Client", "start")
        .WithHttpHealthCheck("/");

    web.WaitFor(webClient)
        .WithEnvironment("Spa__UrlDesenvolvimento", webClient.GetEndpoint("http"));
}

var jobs = builder.AddDotnetProject("integrationhub-jobs", "../IntegrationHub.Jobs/IntegrationHub.Jobs.csproj")
    .WithReference(banco).WaitFor(banco)
    .WithReference(rabbitMq).WaitFor(rabbitMq);

if (builder.Configuration.GetValue("Salesforce:UsarWireMock", defaultValue: true))
{
    var wiremock = builder.AddContainer("wiremock", "wiremock/wiremock", "3.13.2")
        .WithBindMount("./WireMock", "/home/wiremock")
        .WithHttpEndpoint(targetPort: 8080, name: "http");

    foreach (var projeto in new[] { api, jobs })
        projeto.WaitFor(wiremock)
            .WithEnvironment("Conectores__Salesforce__UrlDoDominio", wiremock.GetEndpoint("http"))
            .WithEnvironment("Conectores__Salesforce__ClientId", "wiremock")
            .WithEnvironment("Conectores__Salesforce__ClientSecret", "wiremock");
}

builder.Build().Run();
