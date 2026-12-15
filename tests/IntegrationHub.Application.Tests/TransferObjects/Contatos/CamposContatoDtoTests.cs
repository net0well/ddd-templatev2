using IntegrationHub.Application.TransferObjects.Contatos;

namespace IntegrationHub.Application.Tests.TransferObjects.Contatos;

public sealed class CamposContatoDtoTests
{
    // O Wolverine escreve no log o texto do que falhou; e-mail, telefone e cargo são dados pessoais.
    [Fact]
    public void DeveNaoMostrarOsValores_QuandoConverterEmTexto()
    {
        var campos = new CamposContatoDto("contato.teste@example.com", "+55 11 5555-0200", "Comprador");

        var texto = $"{campos}";

        texto.ShouldBe("CamposContatoDto { }");
        texto.ShouldNotContain("contato.teste@example.com");
        texto.ShouldNotContain("5555-0200");
        texto.ShouldNotContain("Comprador");
    }
}
