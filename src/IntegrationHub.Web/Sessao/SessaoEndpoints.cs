using System.Security.Claims;
using IntegrationHub.Web.Authentication;
using IntegrationHub.Web.Options;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Web.Sessao;

public static class SessaoEndpoints
{
    // O endereço dos links de observabilidade só vai para quem tem o hub.admin: o do painel do Aspire leva o token de login
    // dele. Os outros recebem só o nome, que o menu mostra desabilitado.
    public static IEndpointRouteBuilder MapSessao(this IEndpointRouteBuilder rotas)
    {
        rotas.MapGet("/bff/sessao", (ClaimsPrincipal usuario, IWebHostEnvironment ambiente, IOptions<StatusOptions> status,
                IOptions<ObservabilidadeOptions> observabilidade) =>
            TypedResults.Ok(new SessaoDto(
                usuario.FindFirstValue("preferred_username") ?? string.Empty,
                usuario.FindAll(KeycloakRolesClaims.ClaimDoPapel).Select(papel => papel.Value).ToList(),
                ambiente.EnvironmentName,
                (int)status.Value.IntervaloDeAtualizacao.TotalSeconds,
                observabilidade.Value.Links
                    .Select(link => new LinkSessaoDto(link.Nome, usuario.IsInRole(Politicas.PapelHubAdmin) ? link.Url : null))
                    .ToList())))
            .RequireAuthorization(Politicas.SessaoApi);

        return rotas;
    }
}
