using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Connectors.Salesforce.ExternalModels;

namespace IntegrationHub.Connectors.Salesforce.Http;

// REST API da org: o endereço base já termina em /services/data/{versão}/. A mensagem de erro do Salesforce pode repetir o
// SOQL ou o valor enviado, então só o código do erro entra na exceção.
public sealed class SalesforceClient(HttpClient http)
{
    // Sem null no JSON: o PATCH só muda os campos que vão no corpo.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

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

    // Uma chamada só, sem ler o registro antes. O 404 vem para registro que não existe, na lixeira ou de outro objeto
    // (NOT_FOUND, ENTITY_IS_DELETED, INVALID_CROSS_REFERENCE_KEY); o 400 é a recusa do Salesforce.
    public async Task<ResultadoAtualizacaoRegistroDto> AtualizarAsync(string objeto, string idCrm, object campos, CancellationToken cancellationToken)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Patch, $"sobjects/{objeto}/{Uri.EscapeDataString(idCrm)}")
        {
            Content = JsonContent.Create(campos, options: Json)
        };
        using var resposta = await http.SendAsync(requisicao, cancellationToken);
        if (resposta.IsSuccessStatusCode)
            return ResultadoAtualizacaoRegistroDto.Atualizado;
        if (resposta.StatusCode == HttpStatusCode.NotFound)
            return ResultadoAtualizacaoRegistroDto.NaoEncontrado;
        if (resposta.StatusCode == HttpStatusCode.BadRequest)
            return ResultadoAtualizacaoRegistroDto.Recusado(await ErrosAsync(resposta, cancellationToken));

        throw await FalhaAsync(resposta, cancellationToken);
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

    // "CODIGO: mensagem; CODIGO: mensagem", só para o detail do 422.
    private static async Task<string> ErrosAsync(HttpResponseMessage resposta, CancellationToken cancellationToken)
    {
        var erros = await resposta.Content.ReadFromJsonAsync<List<ErroSalesforce>>(cancellationToken) ?? [];
        return string.Join("; ", erros.Select(erro => $"{erro.ErrorCode}: {erro.Message}"));
    }
}
