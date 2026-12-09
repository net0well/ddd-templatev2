using Wolverine;
using Wolverine.FluentValidation;

namespace IntegrationHub.Infrastructure.Mensageria;

public static class ConfiguracaoWolverine
{
    public static void ConfigurarWolverineComum(this WolverineOptions opts)
    {
        opts.UseFluentValidation();
        opts.Discovery.IncludeAssembly(typeof(Application.DependencyInjection).Assembly);
    }
}
