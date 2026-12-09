using IntegrationHub.Persistence.Helpers;

namespace IntegrationHub.IntegrationTests.Persistence.Helpers;

public sealed class LikeTests
{
    [Fact]
    public void DeveEscaparPorcentagemSublinhadoEBarra_QuandoMontarComecaCom()
    {
        var comSimbolos = Like.ComecaCom(@"50%_a\b");
        var barraAntesDoSimbolo = Like.ComecaCom(@"\%");
        var semSimbolos = Like.ComecaCom("Acme");

        Like.Escape.ShouldBe(@"\");
        comSimbolos.ShouldBe(@"50\%\_a\\b%");
        barraAntesDoSimbolo.ShouldBe(@"\\\%%");
        semSimbolos.ShouldBe("Acme%");
    }
}
