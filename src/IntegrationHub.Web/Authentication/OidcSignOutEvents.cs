using IntegrationHub.Web.Swagger;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace IntegrationHub.Web.Authentication;

// O app sai por fetch, que não segue o redirecionamento para o Keycloak, de outra origem. Com o X-CSRF, o Web encerra o
// cookie e devolve em JSON o endereço do logout do Keycloak; o app leva o navegador até ele.
public static class OidcSignOutEvents
{
    public static async Task DevolverEnderecoAoApp(RedirectContext contexto)
    {
        if (contexto.Request.Headers[ApiForwardingTransform.CabecalhoCsrf] != "1")
            return;

        // O handler só protege o state depois deste evento; sem ele, a volta do Keycloak não leva à /rest.
        contexto.ProtocolMessage.State = contexto.Options.StateDataFormat.Protect(contexto.Properties);
        contexto.HandleResponse();
        await contexto.Response.WriteAsJsonAsync(new LogoutDto(contexto.ProtocolMessage.CreateLogoutRequestUrl()));
    }
}
