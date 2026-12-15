using IntegrationHub.Application.TransferObjects.Leads;

namespace IntegrationHub.Application.Tests.TransferObjects.Leads;

public sealed class LeadDtoTests
{
    // O Wolverine escreve no log o texto do que falhou; nome, empresa, e-mail e telefone são dados pessoais.
    [Fact]
    public void DeveMostrarSoOIdCrm_QuandoConverterEmTexto()
    {
        var lead = new LeadDto(
            "00QgL00000m8lSjUAI", "Lara Teste", "Empresa Teste A", "lara.teste@example.com", "+55 11 5555-0300",
            "Open - Not Contacted", "Web", new DateTimeOffset(2026, 12, 9, 16, 21, 33, TimeSpan.Zero));

        var texto = $"{lead}";

        texto.ShouldBe("LeadDto { IdCrm = 00QgL00000m8lSjUAI }");
        texto.ShouldNotContain("Lara");
        texto.ShouldNotContain("Empresa Teste A");
        texto.ShouldNotContain("lara.teste@example.com");
        texto.ShouldNotContain("5555-0300");
    }
}
