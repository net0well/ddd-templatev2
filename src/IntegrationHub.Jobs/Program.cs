using IntegrationHub.Jobs;

var builder = Host.CreateApplicationBuilder(args);

builder.AddIntegrationHubJobs();

var host = builder.Build();

host.UseIntegrationHubJobs();

await host.RunAsync();
