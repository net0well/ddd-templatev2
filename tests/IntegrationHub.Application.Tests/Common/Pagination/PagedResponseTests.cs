using IntegrationHub.Application.Common.Pagination;

namespace IntegrationHub.Application.Tests.Common.Pagination;

public sealed class PagedResponseTests
{
    [Fact]
    public void DeveIndicarProximaPagina_QuandoVierUmItemAMais()
    {
        string[] itens = ["a", "b", "c"];

        var resposta = PagedResponse<string>.Criar(itens, pagina: 2, tamanhoPagina: 2);

        resposta.Itens.ShouldBe(["a", "b"]);
        resposta.Pagina.ShouldBe(2);
        resposta.TamanhoPagina.ShouldBe(2);
        resposta.TemProximaPagina.ShouldBeTrue();
    }

    [Fact]
    public void DeveNaoIndicarProximaPagina_QuandoVieremItensAteOTamanho()
    {
        string[] paginaCheia = ["a", "b"];
        string[] paginaIncompleta = ["c"];

        var cheia = PagedResponse<string>.Criar(paginaCheia, pagina: 1, tamanhoPagina: 2);
        var incompleta = PagedResponse<string>.Criar(paginaIncompleta, pagina: 2, tamanhoPagina: 2);

        cheia.Itens.ShouldBe(["a", "b"]);
        cheia.TemProximaPagina.ShouldBeFalse();
        incompleta.Itens.ShouldBe(["c"]);
        incompleta.TemProximaPagina.ShouldBeFalse();
    }
}
