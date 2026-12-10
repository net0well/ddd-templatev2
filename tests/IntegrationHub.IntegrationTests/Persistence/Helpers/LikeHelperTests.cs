using IntegrationHub.Persistence.Helpers;

namespace IntegrationHub.IntegrationTests.Persistence.Helpers;

public sealed class LikeHelperTests
{
    [Fact]
    public void DeveEscaparPorcentagemSublinhadoEBarra_QuandoMontarComecaCom()
    {
        var comSimbolos = LikeHelper.ComecaCom(@"50%_a\b");
        var barraAntesDoSimbolo = LikeHelper.ComecaCom(@"\%");
        var semSimbolos = LikeHelper.ComecaCom("Acme");

        LikeHelper.Escape.ShouldBe(@"\");
        comSimbolos.ShouldBe(@"50\%\_a\\b%");
        barraAntesDoSimbolo.ShouldBe(@"\\\%%");
        semSimbolos.ShouldBe("Acme%");
    }
}
