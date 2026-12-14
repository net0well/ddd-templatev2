using IntegrationHub.Application.TransferObjects.Oportunidades;

namespace IntegrationHub.Application.Tests.TransferObjects.Oportunidades;

public sealed class CamposOportunidadeDtoTests
{
    // O Wolverine escreve no log o texto do que falhou; os valores enviados ao CRM ficam de fora.
    [Fact]
    public void DeveNaoMostrarOsValores_QuandoConverterEmTexto()
    {
        var campos = new CamposOportunidadeDto("Prospecting", 1500.5m, new DateOnly(2027, 1, 5));

        var texto = $"{campos}";

        texto.ShouldBe("CamposOportunidadeDto { }");
        texto.ShouldNotContain("Prospecting");
        texto.ShouldNotContain("1500");
        texto.ShouldNotContain("2027");
    }
}
