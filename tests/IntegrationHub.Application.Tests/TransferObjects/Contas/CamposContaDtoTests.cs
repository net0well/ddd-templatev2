using IntegrationHub.Application.TransferObjects.Contas;

namespace IntegrationHub.Application.Tests.TransferObjects.Contas;

public sealed class CamposContaDtoTests
{
    // O Wolverine escreve no log o texto do que falhou; os valores enviados ao CRM ficam de fora.
    [Fact]
    public void DeveNaoMostrarOsValores_QuandoConverterEmTexto()
    {
        var campos = new CamposContaDto("Conta Teste 01 Ltda", "+55 11 5555-0100", "https://conta-teste.example.com", "Technology");

        var texto = $"{campos}";

        texto.ShouldBe("CamposContaDto { }");
        texto.ShouldNotContain("Conta Teste 01 Ltda");
        texto.ShouldNotContain("5555-0100");
        texto.ShouldNotContain("conta-teste.example.com");
        texto.ShouldNotContain("Technology");
    }
}
