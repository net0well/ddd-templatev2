using System.Text.RegularExpressions;
using Microsoft.AspNetCore.StaticFiles;

namespace IntegrationHub.Web.Spa;

// Entrega o build do app Angular que fica no wwwroot. Chamado depois do UseAuthorization: o arquivo pedido sem
// endpoint passa pela FallbackPolicy, então nada do app sai sem sessão.
public static partial class SpaEndpoints
{
    private const string Index = "index.html";

    public static WebApplication UseSpa(this WebApplication app)
    {
        var arquivos = new StaticFileOptions { OnPrepareResponse = DefinirCache };

        app.UseStaticFiles(arquivos);
        // Toda rota que o servidor não atende recebe o index.html; o roteador do Angular escolhe a tela.
        app.MapFallbackToFile(Index, arquivos).RequireAuthorization();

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

    // Nome que o build do Angular gera: main-AJCACF4A.js, styles-EV4FERET.css.
    [GeneratedRegex("-[A-Z0-9]{8}\\.[a-z0-9]+$")]
    private static partial Regex ArquivoComHash();
}
