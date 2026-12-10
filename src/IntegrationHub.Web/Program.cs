using IntegrationHub.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddIntegrationHubWeb();

var app = builder.Build();

app.UseIntegrationHubWeb();

await app.RunAsync();
