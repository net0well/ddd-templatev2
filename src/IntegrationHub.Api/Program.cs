using IntegrationHub.Api;

var builder = WebApplication.CreateBuilder(args);

builder.AddIntegrationHubApi();

var app = builder.Build();

app.UseIntegrationHubApi();

await app.RunAsync();
