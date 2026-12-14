using System.Security.Claims;
using IntegrationHub.Bff.Authentication;
using IntegrationHub.Bff.Options;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Bff.Sessao;

public static class SessaoEndpoints
{
    // O endereço dos links de observabilidade só vai para quem tem o hub.admin: o do painel do Aspire leva o token de login
    // dele. Os outros recebem só o nome, que o menu mostra desabilitado.
    public static IEndpointRouteBuilder MapSessao(this IEndpointRouteBuilder rotas)
    {
        rotas.MapGet("/bff/sessao", (HttpContext contexto, IAntiforgery antiforgery, IWebHostEnvironment ambiente,
                IOptions<StatusOptions> status, IOptions<ObservabilidadeOptions> observabilidade) =>
            {
                var usuario = contexto.User;

                return TypedResults.Ok(new SessaoDto(
                    usuario.FindFirstValue("preferred_username") ?? string.Empty,
                    usuario.FindAll(KeycloakRolesClaims.ClaimDoPapel).Select(papel => papel.Value).ToList(),
                    ambiente.EnvironmentName,
                    (int)status.Value.IntervaloDeAtualizacao.TotalSeconds,
                    // Grava também o cookie antiforgery, que o navegador manda junto com o formulário de logout.
                    TokenAntiforgery(antiforgery, contexto),
                    observabilidade.Value.Links
                        .Select(link => new LinkSessaoDto(link.Nome, usuario.IsInRole(Politicas.PapelHubAdmin) ? link.Url : null))
                        .ToList()));
            })
            .RequireAuthorization(Politicas.SessaoApi);

        return rotas;
    }

    private static string TokenAntiforgery(IAntiforgery antiforgery, HttpContext contexto) =>
        antiforgery.GetAndStoreTokens(contexto).RequestToken
        ?? throw new InvalidOperationException("O antiforgery não gerou o token da sessão.");
}
