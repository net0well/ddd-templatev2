using System.Text.RegularExpressions;
using IntegrationHub.Bff.Options;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Yarp.ReverseProxy.Transforms;

namespace IntegrationHub.Bff.Spa;

// Entrega o build do app Angular que fica no wwwroot. Chamado depois do UseAuthorization: o arquivo pedido sem
// endpoint passa pela FallbackPolicy, então nada do app sai sem sessão.
public static partial class SpaEndpoints
{
    private const string Index = "index.html";

    public static WebApplication UseSpa(this WebApplication app)
    {
        var arquivos = new StaticFileOptions { OnPrepareResponse = DefinirCache };
        var urlDesenvolvimento = app.Services.GetRequiredService<IOptions<SpaOptions>>().Value.UrlDesenvolvimento;

        app.UseStaticFiles(arquivos);
        // Toda rota que o servidor não atende recebe o index.html; o roteador do Angular escolhe a tela. No
        // desenvolvimento, tudo o que o servidor não atende (rotas, arquivos e o WebSocket da recarga ao salvar) vai para
        // o ng serve, sem o cookie da sessão.
        IEndpointConventionBuilder doApp = urlDesenvolvimento is null
            ? app.MapFallbackToFile(Index, arquivos)
            : app.MapForwarder("/{**caminho}", urlDesenvolvimento, transformacao => transformacao.AddRequestHeaderRemove(HeaderNames.Cookie))
                .WithOrder(int.MaxValue);
        doApp.RequireAuthorization();

        return app;
    }

    // O index.html é sempre revalidado, para o navegador pegar o build novo; os arquivos com hash no nome mudam de nome
    // a cada build e podem ficar no cache.
    private static void DefinirCache(StaticFileResponseContext contexto)
    {
        if (contexto.File.Name == Index)
            contexto.Context.Response.Headers.CacheControl = "no-cache";
        else if (ArquivoComHash().IsMatch(contexto.File.Name))
            contexto.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    }

    // Nome que o build do Angular gera: main-AJCACF4A.js, styles-EV4FERET.css e, nos chunks, letras misturadas
    // (chunk-CaprhUjt.js). Oito letras ou dígitos com ao menos uma maiúscula ou um dígito: um nome comum todo em
    // minúsculas (x-outlined.woff2) não é hash.
    [GeneratedRegex("-(?![a-z]{8}\\.)[A-Za-z0-9]{8}\\.[a-z0-9]+$")]
    private static partial Regex ArquivoComHash();
}
