using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IntegrationHub.Identity.Http;

// Admin API do realm: o endereço base já termina em /admin/realms/{realm}/.
public sealed class KeycloakAdminClient(HttpClient http)
{
    // Sem null no JSON: o PUT parcial só muda o que vai no corpo.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string caminho, object? corpo, CancellationToken cancellationToken)
    {
        using var requisicao = new HttpRequestMessage(metodo, caminho);
        if (corpo is not null)
            requisicao.Content = JsonContent.Create(corpo, options: Json);

        return await http.SendAsync(requisicao, cancellationToken);
    }
}
