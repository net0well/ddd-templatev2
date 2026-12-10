using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Net.Http.Headers;
using Yarp.ReverseProxy.Transforms;
using Yarp.ReverseProxy.Transforms.Builder;

namespace IntegrationHub.Bff.Swagger;

// Chamadas do app e da tela do Swagger repassadas para a Api: a Api recebe o access token da sessão do usuário e nunca
// os cookies nem o Authorization vindos do navegador. O app e a tela do Swagger põem o X-CSRF: 1 em toda chamada; um
// site de fora não consegue mandar esse cabeçalho junto com o cookie da sessão, então a chamada sem ele para aqui.
public static class ApiForwardingTransform
{
    public const string CabecalhoCsrf = "X-CSRF";

    public static void Configurar(TransformBuilderContext contexto)
    {
        contexto.AddRequestHeaderRemove(HeaderNames.Cookie);
        contexto.AddRequestHeaderRemove(HeaderNames.Authorization);
        contexto.AddRequestTransform(async transformacao =>
        {
            var http = transformacao.HttpContext;
            if (http.Request.Headers[CabecalhoCsrf] != "1")
            {
                // Status diferente de 200 encerra a chamada sem repassar.
                http.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            var accessToken = await http.GetTokenAsync(CookieAuthenticationDefaults.AuthenticationScheme, "access_token");
            transformacao.ProxyRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        });
    }
}
