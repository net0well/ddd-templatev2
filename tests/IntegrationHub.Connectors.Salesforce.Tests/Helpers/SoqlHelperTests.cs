using System.Globalization;
using IntegrationHub.Connectors.Salesforce.Helpers;

namespace IntegrationHub.Connectors.Salesforce.Tests.Helpers;

public sealed class SoqlHelperTests
{
    [Fact]
    public void DeveEscaparBarraAspasEQuebras_QuandoMontarUmTexto()
    {
        SoqlHelper.Texto("O'Brien").ShouldBe("""'O\'Brien'""");
        SoqlHelper.Texto("a\\b \"c\"\nd\re\tf").ShouldBe("""'a\\b \"c\"\nd\re\tf'""");
        SoqlHelper.Texto("Open - Not Contacted").ShouldBe("'Open - Not Contacted'");
    }

    [Fact]
    public void DeveTratarPorcentoESublinhadoComoTexto_QuandoMontarOComecaCom()
    {
        SoqlHelper.ComecaCom("O'Brien%_").ShouldBe("""'O\'Brien\%\_%'""");
        SoqlHelper.ComecaCom("Lara").ShouldBe("'Lara%'");
    }

    // O mesmo filtro que a org de dev aceitou, com OFFSET 2000, sem erro de SOQL.
    [Fact]
    public void DeveMontarOFiltroAceitoPelaOrg_QuandoONomeTrouxerTodosOsCaracteresEspeciais()
    {
        SoqlHelper.ComecaCom("O'Brien\\ \"x\"\n\t%_").ShouldBe("""'O\'Brien\\ \"x\"\n\t\%\_%'""");
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en-US")]
    public void DeveEscreverTrueEFalseIguais_QuandoACulturaMudar(string cultura)
    {
        var anterior = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(cultura);
        try
        {
            SoqlHelper.Booleano(true).ShouldBe("true");
            SoqlHelper.Booleano(false).ShouldBe("false");
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }
}
