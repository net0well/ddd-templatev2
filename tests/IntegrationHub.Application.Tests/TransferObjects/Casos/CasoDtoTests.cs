using IntegrationHub.Application.TransferObjects.Casos;

namespace IntegrationHub.Application.Tests.TransferObjects.Casos;

public sealed class CasoDtoTests
{
    // O Wolverine escreve no log o texto do que falhou; o assunto do caso pode trazer dados pessoais.
    [Fact]
    public void DeveMostrarSoOIdCrm_QuandoConverterEmTexto()
    {
        var caso = new CasoDto(
            "500gL00001naJnQQAU", "00001029", "Caso Teste 04 - Integração parada", "New", "High", "Email", "001gL00002ICAD8QAP",
            new DateTimeOffset(2026, 12, 14, 17, 43, 58, TimeSpan.Zero), null);

        var texto = $"{caso}";

        texto.ShouldBe("CasoDto { IdCrm = 500gL00001naJnQQAU }");
        texto.ShouldNotContain("Integração parada");
        texto.ShouldNotContain("00001029");
        texto.ShouldNotContain("001gL00002ICAD8QAP");
    }
}
