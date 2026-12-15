using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using IntegrationHub.Connectors.Salesforce.Options;
using IntegrationHub.Identity.Options;
using IntegrationHub.IntegrationTests;

[assembly: AssemblyFixture(typeof(RangeAttributesFixture))]

namespace IntegrationHub.IntegrationTests;

// O RangeAttribute com limites em texto (como TimeSpan) converte os limites na primeira validação, sem trava, e a
// validação das options usa a mesma instância dele no processo inteiro. Hosts subindo em paralelo podiam pegar a
// conversão pela metade e falhar com InvalidCastException. Converter aqui, antes de qualquer host, evita a corrida.
public sealed class RangeAttributesFixture
{
    public RangeAttributesFixture()
    {
        // IsValid(null) só converte os limites e aceita o nulo, sem rodar outra regra das options.
        foreach (var atributo in new[] { typeof(KeycloakOptions).Assembly, typeof(SalesforceOptions).Assembly }.SelectMany(Listar))
            atributo.IsValid(null);
    }

    // As mesmas instâncias que a validação usa: as do TypeDescriptor, guardadas para o processo inteiro.
    public static IReadOnlyList<RangeAttribute> Listar(Assembly assembly) =>
        assembly.GetTypes()
            .Where(tipo => tipo.Name.EndsWith("Options", StringComparison.Ordinal))
            .SelectMany(tipo => TypeDescriptor.GetProperties(tipo).Cast<PropertyDescriptor>())
            .SelectMany(propriedade => propriedade.Attributes.OfType<RangeAttribute>())
            .ToList();
}
