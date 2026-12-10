using System.Diagnostics;
using System.Text.Encodings.Web;
using IntegrationHub.Bff.Navigation;
using IntegrationHub.Bff.Spa;

namespace IntegrationHub.Bff.Erros;

// Página de erro do servidor: aparece mesmo sem sessão, quando o app nem chega a carregar (o login com o Keycloak fora,
// por exemplo). Os arquivos do BFF exigem sessão, então o CSS e os ícones vêm no próprio HTML. Sem a exceção: só o
// código para achar a requisição nos logs e nos traces.
public static class ErroEndpoints
{
    public static IEndpointRouteBuilder MapErro(this IEndpointRouteBuilder rotas)
    {
        // Qualquer método: o tratador de erro repete a requisição que falhou (um POST, na saída) neste caminho.
        rotas.Map("/erro", (HttpContext contexto, IWebHostEnvironment ambiente) =>
            {
                contexto.Response.Headers.ContentSecurityPolicy = SpaEndpoints.SoMesmoSite;

                return TypedResults.Content(Pagina(ambiente.EnvironmentName, Activity.Current?.Id ?? contexto.TraceIdentifier), "text/html; charset=utf-8");
            })
            .AllowAnonymous();

        return rotas;
    }

    private static string Pagina(string ambiente, string codigoDeRastreio)
    {
        var html = HtmlEncoder.Default;

        return $$"""
            <!doctype html>
            <html lang="pt-BR">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Erro · IntegrationHub</title>
            <script>
              // Mesma escolha de tema do app; sem ela, o tema do sistema.
              try {
                var tema = localStorage.getItem('integrationhub.tema');
                if (tema === 'claro' || tema === 'escuro')
                  document.documentElement.style.colorScheme = tema === 'escuro' ? 'dark' : 'light';
              } catch (e) { }
            </script>
            <style>
              :root {
                color-scheme: light dark;
                --fundo: light-dark(#F2F3F5, #0F1113);
                --superficie: light-dark(#FFFFFF, #171A1D);
                --texto: light-dark(#1F2328, #E6E8EB);
                --texto-secundario: light-dark(#5B6470, #9AA4AF);
                --borda: light-dark(#D9DDE3, #2A2F35);
                --primaria: light-dark(#1E7B34, #3FB950);
                --atencao: light-dark(#A15C00, #D29922);
                --barra: light-dark(#14532D, #0E2716);
                --barra-texto: light-dark(#FFFFFF, #E6E8EB);
              }
              *, *::before, *::after { box-sizing: border-box; }
              body { margin: 0; background: var(--fundo); color: var(--texto); font-size: .875rem; line-height: 1.43; letter-spacing: .01071em;
                font-family: "Segoe UI", system-ui, -apple-system, Roboto, "Helvetica Neue", Arial, sans-serif; }
              .barra { height: 36px; display: flex; align-items: center; gap: 10px; padding: 0 24px; background: var(--barra);
                color: var(--barra-texto); }
              .marca { font-weight: 700; font-size: .95rem; letter-spacing: .2px; }
              .marca-separador { width: 1px; height: 18px; background: color-mix(in srgb, var(--barra-texto) 35%, transparent); }
              .marca-sub { font-size: .85rem; opacity: .85; }
              .ambiente { font-size: .68rem; font-weight: 700; letter-spacing: .6px; text-transform: uppercase; padding: 2px 6px;
                line-height: 18px; border-radius: 2px; margin-left: 6px; min-width: 0; overflow: hidden; text-overflow: ellipsis;
                white-space: nowrap; color: #FFFFFF; }
              .ambiente-dev { background: #0B6BCB; }
              .ambiente-prd { background: #C62828; }
              .pagina { padding: 20px 24px 32px; max-width: 1400px; }
              .cabecalho { padding-bottom: 14px; margin-bottom: 16px; border-bottom: 1px solid var(--borda); }
              .titulo { font-size: 1.35rem; font-weight: 600; margin: 2px 0 0; }
              .painel-aviso { max-width: 760px; background: var(--superficie); border: 1px solid var(--borda);
                border-left: 3px solid var(--atencao); border-radius: 2px; padding: 14px 16px; }
              .painel-aviso p { margin: 0 0 8px; }
              .secundario { color: var(--texto-secundario); }
              code { font-family: ui-monospace, "Cascadia Mono", Consolas, monospace; font-size: .82rem; overflow-wrap: anywhere; }
              .icone-linha { width: 20px; height: 20px; vertical-align: -4px; margin-right: 6px; fill: var(--atencao); }
              .voltar { display: inline-flex; align-items: center; gap: 8px; margin-top: 8px; padding: 3px 9px;
                border: 1px solid var(--primaria); border-radius: 2px; color: var(--primaria); font-size: .8125rem;
                font-weight: 600; line-height: 1.75; letter-spacing: .02857em; text-decoration: none; }
              .voltar:hover { background: color-mix(in srgb, var(--primaria) 8%, transparent); }
              .voltar svg { width: 18px; height: 18px; margin-left: -2px; fill: currentColor; }
              @media (max-width: 600px) {
                .barra { padding: 0 16px; }
                .marca-sub, .marca-separador { display: none; }
                .pagina { padding: 14px 12px 24px; }
              }
            </style>
            </head>
            <body>
            <header class="barra">
              <span class="marca">IntegrationHub</span>
              <span class="marca-separador"></span>
              <span class="marca-sub">Administração</span>
              <span class="ambiente ambiente-{{RotulosAmbiente.Cor(ambiente)}}">{{html.Encode(RotulosAmbiente.Sigla(ambiente))}}</span>
            </header>
            <main class="pagina">
              <div class="cabecalho">
                <h1 class="titulo">Não foi possível concluir a operação</h1>
              </div>
              <section class="painel-aviso">
                <p><svg class="icone-linha" viewBox="0 0 24 24" aria-hidden="true"><path d="M11 15h2v2h-2zm0-8h2v6h-2zm.99-5C6.47 2 2 6.48 2 12s4.47 10 9.99 10C17.52 22 22 17.52 22 12S17.52 2 11.99 2zM12 20c-4.42 0-8-3.58-8-8s3.58-8 8-8 8 3.58 8 8-3.58 8-8 8z"/></svg> Não foi possível concluir a operação. Tente de novo em alguns minutos.</p>
                <p class="secundario">Código de rastreio: <code>{{html.Encode(codigoDeRastreio)}}</code></p>
                <a class="voltar" href="/rest"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M20 11H7.83l5.59-5.59L12 4l-8 8 8 8 1.41-1.41L7.83 13H20v-2z"/></svg>Voltar para o status</a>
              </section>
            </main>
            </body>
            </html>
            """;
    }
}
