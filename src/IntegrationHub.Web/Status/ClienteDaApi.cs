using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace IntegrationHub.Web.Status;

// Consulta o status da Api com o access token do usuário. Nulo quando a Api não responde com 200 e um status válido:
// fora do ar, lenta além do limite do HttpClient, com erro ou com um corpo que não é o status; a tela mostra o aviso e
// a próxima consulta tenta de novo.
public sealed class ClienteDaApi(HttpClient http)
{
    // Campo obrigatório ausente ou nulo não vira objeto pela metade.
    private static readonly JsonSerializerOptions LeituraDoStatus = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public async Task<StatusDaApi?> ObterStatusAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, "api/v1/status");
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using var resposta = await http.SendAsync(requisicao, cancellationToken);
            if (resposta.StatusCode != HttpStatusCode.OK)
                return null;

            return await resposta.Content.ReadFromJsonAsync<StatusDaApi>(LeituraDoStatus, cancellationToken);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Tempo esgotado; o cancelamento pedido por quem chamou segue adiante.
            return null;
        }
    }
}
