using IntegrationHub.Application.Commands.Oportunidades.AtualizarOportunidade;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Commands.Oportunidades.AtualizarOportunidade;

public sealed class AtualizarOportunidadeRequestTests
{
    // O Wolverine escreve no log o texto da mensagem que falhou; os valores enviados e o nome de quem alterou ficam fora.
    [Fact]
    public void DeveNaoMostrarOsValoresNemONomeDoAutor_QuandoConverterEmTexto()
    {
        var request = new AtualizarOportunidadeRequest("006gL00000aqXzJQAU", "Negotiation/Review", 1500.50m, new DateOnly(2027, 1, 5),
            new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste"));

        var texto = $"{request}";

        texto.ShouldBe("AtualizarOportunidadeRequest { IdCrm = 006gL00000aqXzJQAU, Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
        texto.ShouldNotContain("Negotiation");
        texto.ShouldNotContain("1500");
        texto.ShouldNotContain("2027");
        texto.ShouldNotContain("Admin Teste");
    }

    // O idCrm vem da rota e chega ao log antes da validação: o retorno de carro e a quebra de linha saem como texto.
    [Fact]
    public void DeveEscreverOIdCrmNumaLinhaSo_QuandoConverterEmTexto()
    {
        const string id = "x\r\nfail: forjada";
        var autor = new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");

        $"{new AtualizarOportunidadeRequest(id, "Prospecting", null, null, autor)}".ShouldBe(
            @"AtualizarOportunidadeRequest { IdCrm = x\r\nfail: forjada, Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
    }
}
