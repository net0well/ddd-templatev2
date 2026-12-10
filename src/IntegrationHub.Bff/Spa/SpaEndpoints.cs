using System.Text.RegularExpressions;
using IntegrationHub.Bff.Authentication;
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
    // Só o próprio BFF põe o app ou a página de erro num iframe: outro site não induz cliques com a sessão do usuário.
    public const string SoMesmoSite = "frame-ancestors 'self'";

    private const string Index = "index.html";

    public static WebApplication UseSpa(this WebApplication app)
    {
        var arquivos = new StaticFileOptions { OnPrepareResponse = DefinirCabecalhos };
        var urlDesenvolvimento = app.Services.GetRequiredService<IOptions<SpaOptions>>().Value.UrlDesenvolvimento;

        app.UseStaticFiles(arquivos);
        // Caminho do BFF que não existe não é rota do app: 404 com sessão e 401 sem ela, em qualquer método.
        app.Map("/bff/{**resto}", () => TypedResults.NotFound()).RequireAuthorization(Politicas.SessaoApi);
        // Toda rota que o servidor não atende recebe o index.html; o roteador do Angular escolhe a tela. No
        // desenvolvimento, tudo o que o servidor não atende (rotas, arquivos e o WebSocket da recarga ao salvar) vai para
        // o ng serve, sem o cookie da sessão: os arquivos do app só existem nele.
        IEndpointConventionBuilder doApp = urlDesenvolvimento is null
            ? app.MapFallbackToFile($"{{*caminho:{RotaAppConstraint.Nome}}}", Index, arquivos)
            : app.MapForwarder("/{**caminho}", urlDesenvolvimento, transformacao =>
                {
                    transformacao.AddRequestHeaderRemove(HeaderNames.Cookie);
                    transformacao.AddResponseHeader(HeaderNames.ContentSecurityPolicy, SoMesmoSite, append: false, ResponseCondition.Always);
                })
                .WithOrder(int.MaxValue);
        doApp.RequireAuthorization();

        return app;
    }

    // O index.html é sempre revalidado, para o navegador pegar o build novo; os arquivos com hash no nome mudam de nome
    // a cada build e podem ficar no cache, só no do navegador: um cache compartilhado os entregaria sem sessão.
    private static void DefinirCabecalhos(StaticFileResponseContext contexto)
    {
        contexto.Context.Response.Headers.ContentSecurityPolicy = SoMesmoSite;
        if (contexto.File.Name == Index)
            contexto.Context.Response.Headers.CacheControl = "no-cache";
        else if (ArquivoComHash().IsMatch(contexto.File.Name))
            contexto.Context.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
    }

    // Nome que o build do Angular gera: main-AJCACF4A.js, styles-EV4FERET.css e, nos chunks, o hash em base64url
    // (chunk-CaprhUjt.js, chunk-Ca_rhUjt.js, chunk-Ca-rhUjt.js). Oito caracteres de letras, dígitos, "_" ou "-", com ao
    // menos um que não seja minúscula: um nome comum todo em minúsculas (x-outlined.woff2) não é hash.
    [GeneratedRegex("-(?![a-z]{8}\\.)[A-Za-z0-9_-]{8}\\.[a-z0-9]+$")]
    private static partial Regex ArquivoComHash();
}
