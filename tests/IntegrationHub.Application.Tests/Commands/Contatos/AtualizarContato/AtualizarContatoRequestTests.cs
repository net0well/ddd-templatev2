using IntegrationHub.Application.Commands.Contatos.AtualizarContato;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Commands.Contatos.AtualizarContato;

public sealed class AtualizarContatoRequestTests
{
    // O Wolverine escreve no log o texto da mensagem que falhou; e-mail, telefone, cargo e o nome de quem alterou ficam fora.
    [Fact]
    public void DeveNaoMostrarOsValoresNemONomeDoAutor_QuandoConverterEmTexto()
    {
        var request = new AtualizarContatoRequest("003gL00001nina0AAA", "nina.ficticia@example.com", "+55 11 5555-0200", "Compradora",
            new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste"));

        var texto = $"{request}";

        texto.ShouldBe("AtualizarContatoRequest { IdCrm = 003gL00001nina0AAA, Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
        texto.ShouldNotContain("nina.ficticia@example.com");
        texto.ShouldNotContain("5555-0200");
        texto.ShouldNotContain("Compradora");
        texto.ShouldNotContain("Admin Teste");
    }

    // O idCrm vem da rota e chega ao log antes da validação: o retorno de carro e a quebra de linha saem como texto.
    [Fact]
    public void DeveEscreverOIdCrmNumaLinhaSo_QuandoConverterEmTexto()
    {
        const string id = "x\r\nfail: forjada";
        var autor = new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");

        $"{new AtualizarContatoRequest(id, "nina.ficticia@example.com", null, null, autor)}".ShouldBe(
            @"AtualizarContatoRequest { IdCrm = x\r\nfail: forjada, Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
    }
}
