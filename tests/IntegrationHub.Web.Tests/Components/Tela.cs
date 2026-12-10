using Bunit;
using IntegrationHub.Web.Options;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using MudBlazor.Services;

namespace IntegrationHub.Web.Tests.Components;

// Serviços que as telas do Web usam, com o ambiente e os links de observabilidade de cada teste; o JavaScript do
// MudBlazor e o do tema respondem o valor padrão.
public static class Tela
{
    public static void Preparar(BunitContext contexto, string ambiente, params (string Nome, string Url)[] links)
    {
        contexto.JSInterop.Mode = JSRuntimeMode.Loose;
        contexto.Services.AddMudServices();
        contexto.Services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = ambiente });
        contexto.Services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new ObservabilidadeOptions
        {
            Links = links.Select(link => new LinkDeObservabilidade { Nome = link.Nome, Url = link.Url }).ToList(),
        }));
        contexto.Services.AddSingleton<AntiforgeryStateProvider, AntiforgeryDeTeste>();
    }
}
