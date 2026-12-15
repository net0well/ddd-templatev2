using IntegrationHub.Application.Commands.Contas.AtualizarConta;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Commands.Contas.AtualizarConta;

public sealed class AtualizarContaRequestTests
{
    // O Wolverine escreve no log o texto da mensagem que falhou; os valores enviados e o nome de quem alterou ficam fora.
    [Fact]
    public void DeveNaoMostrarOsValoresNemONomeDoAutor_QuandoConverterEmTexto()
    {
        var request = new AtualizarContaRequest("001gL00002IDMCDQA5", "Acme Teste", "+55 11 5555-0100", "https://acme.example.com",
            "Technology", new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste"));

        var texto = $"{request}";

        texto.ShouldBe("AtualizarContaRequest { IdCrm = 001gL00002IDMCDQA5, Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
        texto.ShouldNotContain("Acme Teste");
        texto.ShouldNotContain("5555-0100");
        texto.ShouldNotContain("acme.example.com");
        texto.ShouldNotContain("Technology");
        texto.ShouldNotContain("Admin Teste");
    }

    // O idCrm vem da rota e chega ao log antes da validação: o retorno de carro e a quebra de linha saem como texto.
    [Fact]
    public void DeveEscreverOIdCrmNumaLinhaSo_QuandoConverterEmTexto()
    {
        const string id = "x\r\nfail: forjada";
        var autor = new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");

        $"{new AtualizarContaRequest(id, "Acme Teste", null, null, null, autor)}".ShouldBe(
            @"AtualizarContaRequest { IdCrm = x\r\nfail: forjada, Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
    }
}
