using System.Reflection;
using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.ArchitectureTests.Exemplos;

namespace IntegrationHub.ArchitectureTests;

public sealed class InjecaoPorLifetimeTests
{
    private static readonly Type[] Marcadoras = [typeof(IInjectScoped), typeof(IInjectTransient), typeof(IInjectSingleton)];

    [Fact]
    public void DeveTerUmaImplementacaoPorInterface_QuandoClassesDeSrcForemMarcadas()
    {
        var assemblies = Solucao.AssembliesDeSrc();

        var duplicadas = InterfacesComMaisDeUmaImplementacao(assemblies);

        duplicadas.ShouldBeEmpty();
    }

    [Fact]
    public void DeveAcusarAInterface_QuandoDuasClassesMarcadasImplementaremAMesma()
    {
        var assemblies = new[] { typeof(InjecaoPorLifetimeTests).Assembly };

        var duplicadas = InterfacesComMaisDeUmaImplementacao(assemblies);

        duplicadas.ShouldHaveSingleItem().ShouldBe(typeof(IServicoDuplicadoExemplo));
    }

    // O Scrutor registra pela marca, e o Wolverine só aplica a transação ao DbContext que vem do contêiner.
    [Fact]
    public void DeveMarcarComIInjectScoped_QuandoForRepositorioQueriesOuAdapter()
    {
        var verificadas = Solucao.AssembliesDeSrc()
            .SelectMany(assembly => assembly.GetTypes())
            .Where(tipo => tipo is { IsClass: true, IsAbstract: false }
                && (tipo.Name.EndsWith("Repository", StringComparison.Ordinal)
                    || tipo.Name.EndsWith("Queries", StringComparison.Ordinal)
                    || tipo.Name.EndsWith("Adapter", StringComparison.Ordinal)))
            .ToList();

        var semAMarca = verificadas.Where(tipo => !typeof(IInjectScoped).IsAssignableFrom(tipo)).Select(tipo => tipo.FullName).ToList();

        verificadas.Select(tipo => tipo.FullName).ShouldContain("IntegrationHub.Persistence.Repositories.RegistroAuditoriaRepository");
        verificadas.Select(tipo => tipo.FullName).ShouldContain("IntegrationHub.Persistence.Queries.RegistroAuditoriaQueries");
        verificadas.Select(tipo => tipo.FullName).ShouldContain("IntegrationHub.Connectors.Salesforce.Adapters.SalesforceLeadAdapter");
        semAMarca.ShouldBeEmpty();
    }

    private static List<Type> InterfacesComMaisDeUmaImplementacao(IEnumerable<Assembly> assemblies) =>
        assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(tipo => tipo is { IsClass: true, IsAbstract: false } && Marcadoras.Any(marcadora => marcadora.IsAssignableFrom(tipo)))
            .SelectMany(classe => classe.GetInterfaces().Where(interfaceDaClasse => !Marcadoras.Contains(interfaceDaClasse)))
            .GroupBy(interfaceDaClasse => interfaceDaClasse)
            .Where(grupo => grupo.Count() > 1)
            .Select(grupo => grupo.Key)
            .ToList();
}
