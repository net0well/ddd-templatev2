using Bunit;
using IntegrationHub.Web.Components.Layout;

namespace IntegrationHub.Web.Tests.Components;

// O script do Blazor mostra cada parte do aviso pelas classes components-reconnect-*; os textos são os do Web.
public sealed class ReconnectModalTests : BunitContext
{
    [Fact]
    public void DeveTerOsTextosEmPortugues_QuandoRenderizarOAvisoDeConexao()
    {
        var aviso = Render<ReconnectModal>();

        aviso.Find("dialog#components-reconnect-modal").ShouldNotBeNull();
        Texto(aviso, "p.components-reconnect-first-attempt-visible").ShouldBe("Reconectando ao servidor...");
        Texto(aviso, "p.components-reconnect-repeated-attempt-visible").ShouldBe("Não deu certo. Tentando de novo em s.");
        aviso.Find("p.components-reconnect-repeated-attempt-visible #components-seconds-to-next-attempt").ShouldNotBeNull();
        Texto(aviso, "p.components-reconnect-failed-visible").ShouldBe("Não foi possível reconectar.");
        Texto(aviso, "button#components-reconnect-button.components-reconnect-failed-visible").ShouldBe("Recarregar");
        Texto(aviso, "p.components-pause-visible").ShouldBe("A sessão foi pausada pelo servidor.");
        Texto(aviso, "p.components-resume-failed-visible").ShouldBe("Não foi possível retomar a sessão.");
        Texto(aviso, "button#components-resume-button.components-pause-visible.components-resume-failed-visible").ShouldBe("Retomar");
        aviso.Find("script[type='module']").GetAttribute("src").ShouldBe("Components/Layout/ReconnectModal.razor.js");
    }

    private static string Texto(IRenderedComponent<ReconnectModal> aviso, string seletor) =>
        string.Join(' ', aviso.Find(seletor).TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
