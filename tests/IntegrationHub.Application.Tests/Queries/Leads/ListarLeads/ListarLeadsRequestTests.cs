using IntegrationHub.Application.Queries.Leads.ListarLeads;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Queries.Leads.ListarLeads;

public sealed class ListarLeadsRequestTests
{
    // O Wolverine escreve no log o texto da mensagem que falhou; o filtro de nome e o nome de quem consultou são dados pessoais.
    [Fact]
    public void DeveNaoMostrarONomeDoFiltroNemODoAutor_QuandoConverterEmTexto()
    {
        var request = new ListarLeadsRequest(
            "Lara Teste", "Open - Not Contacted", new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste"), 2, 10);

        var texto = $"{request}";

        texto.ShouldBe("ListarLeadsRequest { Status = Open - Not Contacted, Pagina = 2, TamanhoPagina = 10, " +
            "Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
        texto.ShouldNotContain("Lara");
        texto.ShouldNotContain("Analista Teste");
    }

    // O status vem da query e chega ao log antes da validação: o retorno de carro e a quebra de linha saem como texto.
    [Fact]
    public void DeveEscreverOStatusNumaLinhaSo_QuandoConverterEmTexto()
    {
        var request = new ListarLeadsRequest(
            null, "x\r\nfail: forjada", new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste"), 2, 10);

        $"{request}".ShouldBe(
            @"ListarLeadsRequest { Status = x\r\nfail: forjada, Pagina = 2, TamanhoPagina = 10, " +
            "Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
    }
}
