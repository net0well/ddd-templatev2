using System.Reflection;
using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.ArchitectureTests.Exemplos;

namespace IntegrationHub.ArchitectureTests;

public sealed class InjecaoPorCicloDeVidaTests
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
        var assemblies = new[] { typeof(InjecaoPorCicloDeVidaTests).Assembly };

        var duplicadas = InterfacesComMaisDeUmaImplementacao(assemblies);

        duplicadas.ShouldHaveSingleItem().ShouldBe(typeof(IServicoDuplicadoExemplo));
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
