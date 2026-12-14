using IntegrationHub.Application.Commands.Usuarios;

namespace IntegrationHub.Application.Tests.Commands.Usuarios;

public sealed class SenhaTemporariaHelperTests
{
    private const int Geracoes = 500;
    private const string Simbolos = "!@#$%&*-_=+?";
    private const string Ambiguos = "0Oo1lI";

    [Fact]
    public void DeveGerarDezesseisCaracteresComAsQuatroClassesSemAmbiguos_QuandoGerar()
    {
        var senhas = Enumerable.Range(0, Geracoes).Select(_ => SenhaTemporariaHelper.Gerar()).ToList();

        senhas.ShouldAllBe(senha => senha.Length == 16);
        senhas.ShouldAllBe(senha => senha.Any(char.IsAsciiLetterUpper));
        senhas.ShouldAllBe(senha => senha.Any(char.IsAsciiLetterLower));
        senhas.ShouldAllBe(senha => senha.Any(char.IsAsciiDigit));
        senhas.ShouldAllBe(senha => senha.Any(caractere => Simbolos.Contains(caractere)));
        senhas.ShouldAllBe(senha => senha.All(caractere => char.IsAsciiLetterOrDigit(caractere) || Simbolos.Contains(caractere)));
        senhas.ShouldAllBe(senha => !senha.Any(caractere => Ambiguos.Contains(caractere)));
        senhas.Distinct(StringComparer.Ordinal).Count().ShouldBe(Geracoes);
    }

    [Fact]
    public void DeveUsarTodoOAlfabetoSemAmbiguos_QuandoGerarMuitasVezes()
    {
        var usados = Enumerable.Range(0, Geracoes).SelectMany(_ => SenhaTemporariaHelper.Gerar()).ToHashSet();
        var alfabeto = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789" + Simbolos;

        usados.ShouldBe(alfabeto.Where(caractere => !Ambiguos.Contains(caractere)).ToHashSet(), ignoreOrder: true);
    }
}
