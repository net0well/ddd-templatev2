using IntegrationHub.Domain.Usuarios.Rules;

namespace IntegrationHub.Domain.Tests.Usuarios.Rules;

public sealed class ProprioAcessoNaoPodeMudarRuleTests
{
    private const string Ana = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string Bruno = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";

    [Fact]
    public void DeveQuebrarSoQuandoOAlvoForQuemFaz_QuandoConferir()
    {
        (string? AutorId, string AlvoId)[] casos = [(Ana, Ana), (Bruno, Ana), (null, Ana)];

        var quebradas = casos.Select(caso => new ProprioAcessoNaoPodeMudarRule(caso.AutorId, caso.AlvoId).IsBroken());

        quebradas.ShouldBe([true, false, false]);
    }

    [Fact]
    public void DeveTerOCodigoEOTexto_QuandoQuebrar()
    {
        var regra = new ProprioAcessoNaoPodeMudarRule(Ana, Ana);

        regra.Code.ShouldBe("usuarios.proprio_acesso");
        regra.Message.ShouldBe("Não é possível alterar o próprio acesso.");
    }
}
