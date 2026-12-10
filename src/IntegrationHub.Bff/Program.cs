using IntegrationHub.Bff;

var builder = WebApplication.CreateBuilder(args);

builder.AddIntegrationHubBff();

var app = builder.Build();

app.UseIntegrationHubBff();

await app.RunAsync();
