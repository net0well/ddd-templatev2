using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Tests.Common.Lifetimes.Exemplos;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Application.Tests.Common.Lifetimes;

public sealed class ServicosMarcadosExtensionsTests
{
    private readonly ServiceCollection _services = new();

    [Theory]
    [InlineData(typeof(IServicoScopedExemplo), typeof(ServicoScopedExemplo), ServiceLifetime.Scoped)]
    [InlineData(typeof(IServicoTransientExemplo), typeof(ServicoTransientExemplo), ServiceLifetime.Transient)]
    [InlineData(typeof(IServicoSingletonExemplo), typeof(ServicoSingletonExemplo), ServiceLifetime.Singleton)]
    public void DeveRegistrarPelaInterfaceNoCicloDaMarca_QuandoClasseForMarcada(
        Type servico, Type implementacao, ServiceLifetime ciclo)
    {
        var assembly = typeof(ServicosMarcadosExtensionsTests).Assembly;

        _services.AddServicosMarcados(assembly);

        var registro = _services.Where(descritor => descritor.ServiceType == servico).ShouldHaveSingleItem();
        registro.ImplementationType.ShouldBe(implementacao);
        registro.Lifetime.ShouldBe(ciclo);
    }

    [Fact]
    public void DeveNaoRegistrarAsInterfacesMarcadoras_QuandoClassesForemMarcadas()
    {
        var assembly = typeof(ServicosMarcadosExtensionsTests).Assembly;

        _services.AddServicosMarcados(assembly);

        _services.ShouldNotContain(descritor => descritor.ServiceType == typeof(IInjectScoped)
            || descritor.ServiceType == typeof(IInjectTransient)
            || descritor.ServiceType == typeof(IInjectSingleton));
    }
}
