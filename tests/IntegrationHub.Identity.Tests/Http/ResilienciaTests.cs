using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Identity.Http;
using Microsoft.Extensions.DependencyInjection;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace IntegrationHub.Identity.Tests.Http;

public sealed class ResilienciaTests
{
    [Fact]
    public async Task DeveRepetirSoOsGets_QuandoOKeycloakFalhar()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("token-de-teste");
        keycloak.Servidor.Given(Request.Create().WithPath(KeycloakFalso.CaminhoAdmin + "users/*").UsingAnyMethod())
            .RespondWith(Response.Create().WithStatusCode(503));
        using var host = keycloak.CriarHost();
        var cliente = host.Services.GetRequiredService<KeycloakAdminClient>();

        foreach (var metodo in new[] { HttpMethod.Get, HttpMethod.Post, HttpMethod.Put, HttpMethod.Delete })
            await Should.ThrowAsync<ServiceUnavailableException>(() =>
                cliente.EnviarAsync(metodo, $"users/{metodo.Method.ToLowerInvariant()}", new { enabled = false }, TestContext.Current.CancellationToken));

        keycloak.ChamadasAdmin().GroupBy(chamada => chamada.Method).ToDictionary(grupo => grupo.Key, grupo => grupo.Count())
            .ShouldBe(new Dictionary<string, int> { ["GET"] = 3, ["POST"] = 1, ["PUT"] = 1, ["DELETE"] = 1 }, ignoreOrder: true);
    }
}
