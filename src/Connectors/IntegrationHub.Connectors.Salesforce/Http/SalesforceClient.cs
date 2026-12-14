using System.Net;
using System.Net.Http.Json;
using IntegrationHub.Connectors.Salesforce.ExternalModels;

namespace IntegrationHub.Connectors.Salesforce.Http;

// REST API da org: o endereço base já termina em /services/data/{versão}/. A mensagem de erro do Salesforce pode repetir o
// SOQL ou o valor enviado, então só o código do erro entra na exceção.
public sealed class SalesforceClient(HttpClient http)
{
    // As consultas da fase usam LIMIT de até 101 registros ou um id: a resposta vem inteira, sem nextRecordsUrl.
    public async Task<IReadOnlyList<T>> ConsultarAsync<T>(string soql, CancellationToken cancellationToken)
    {
        using var resposta = await http.GetAsync($"query?q={Uri.EscapeDataString(soql)}", cancellationToken);
        if (resposta.StatusCode == HttpStatusCode.BadRequest)
            throw new InvalidOperationException($"O Salesforce recusou a consulta ({await CodigoErroAsync(resposta, cancellationToken)}).");
        if (!resposta.IsSuccessStatusCode)
            throw await FalhaAsync(resposta, cancellationToken);

        var consulta = await resposta.Content.ReadFromJsonAsync<RespostaConsulta<T>>(cancellationToken);
        return consulta?.Records ?? throw new InvalidOperationException("O Salesforce respondeu à consulta sem os registros.");
    }

    // O 401 que chega aqui já passou pela renovação do token; o 403 de limite de uso já virou indisponibilidade.
    private static async Task<InvalidOperationException> FalhaAsync(HttpResponseMessage resposta, CancellationToken cancellationToken) =>
        resposta.StatusCode switch
        {
            HttpStatusCode.Unauthorized => new InvalidOperationException("O Salesforce recusou o token do conector depois de renová-lo."),
            HttpStatusCode.Forbidden => new InvalidOperationException($"O Salesforce negou a chamada ({await CodigoErroAsync(resposta, cancellationToken)})."),
            _ => new InvalidOperationException($"O Salesforce respondeu com o status {(int)resposta.StatusCode}.")
        };

    private static async Task<string> CodigoErroAsync(HttpResponseMessage resposta, CancellationToken cancellationToken)
    {
        var erros = await resposta.Content.ReadFromJsonAsync<List<ErroSalesforce>>(cancellationToken) ?? [];
        return string.Join(", ", erros.Select(erro => erro.ErrorCode));
    }
}
