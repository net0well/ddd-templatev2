using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

var senhaPostgres = builder.AddParameter("postgres-senha", secret: true);
var senhaUsuariosTeste = builder.AddParameter("keycloak-senha-usuarios-teste", secret: true);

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

// O realm usa ${SENHA_USUARIOS_TESTE} como senha dos usuários de teste.
var keycloak = builder.AddKeycloak("keycloak", 8080)
    .WithImageTag("26.8")
    .WithDataVolume()
    .WithRealmImport("./Realms")
    .WithEnvironment("SENHA_USUARIOS_TESTE", senhaUsuariosTeste);

var api = builder.AddDotnetProject("integrationhub-api", "../IntegrationHub.Api/IntegrationHub.Api.csproj")
    .WithReference(banco).WaitFor(banco)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(keycloak).WaitFor(keycloak)
    // O endpoint principal do Keycloak se chama http, mas sobe em HTTPS com o certificado de desenvolvimento.
    .WithEnvironment("Autenticacao__Authority", ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/integrationhub"))
    .WithEnvironment("Autenticacao__Audience", "integrationhub-api")
    .WithExternalHttpEndpoints();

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
