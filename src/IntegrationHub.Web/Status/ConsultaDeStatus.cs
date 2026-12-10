using IntegrationHub.Web.Authentication;

namespace IntegrationHub.Web.Status;

// Um por circuito (scoped): pega o access token do circuito e consulta o status da Api.
public sealed class ConsultaDeStatus(TokensDoCircuito tokens, ClienteDaApi cliente, TimeProvider relogio)
{
    public async Task<ResultadoDaConsulta> ConsultarAsync(CancellationToken cancellationToken)
    {
        // Keycloak sem resposta na renovação (conexão recusada ou tempo esgotado) conta como Api indisponível nesta
        // verificação: os tokens do circuito ficam como estavam e a próxima consulta tenta renovar de novo.
        string? accessToken;
        try
        {
            accessToken = await tokens.ObterAccessTokenAsync(cancellationToken);
        }
        catch (HttpRequestException)
        {
            return Resultado(SituacaoDaConsulta.ApiIndisponivel, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Resultado(SituacaoDaConsulta.ApiIndisponivel, null);
        }

        if (accessToken is null)
            return Resultado(SituacaoDaConsulta.SessaoEncerrada, null);

        var status = await cliente.ObterStatusAsync(accessToken, cancellationToken);

        return status is null
            ? Resultado(SituacaoDaConsulta.ApiIndisponivel, null)
            : Resultado(SituacaoDaConsulta.Ok, status);
    }

    private ResultadoDaConsulta Resultado(SituacaoDaConsulta situacao, StatusDaApi? status) =>
        new(situacao, status, relogio.GetUtcNow());
}
