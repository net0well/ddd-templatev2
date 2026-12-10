using IntegrationHub.Web.Authentication;

namespace IntegrationHub.Web.Status;

// Um por circuito (scoped): pega o access token do circuito e consulta o status da Api.
public sealed class ConsultaDeStatus(CircuitTokenStore tokens, ClienteDaApi cliente, TimeProvider relogio) : IConsultaDeStatus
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
        catch (InvalidOperationException excecao) when (CausadaPelaRede(excecao))
        {
            // Sem o discovery do Keycloak ainda lido (Web reiniciado depois do login), a falha de rede vem embrulhada.
            return Resultado(SituacaoDaConsulta.ApiIndisponivel, null);
        }

        if (accessToken is null)
            return Resultado(SituacaoDaConsulta.SessaoEncerrada, null);

        var status = await cliente.ObterStatusAsync(accessToken, cancellationToken);

        return status is null
            ? Resultado(SituacaoDaConsulta.ApiIndisponivel, null)
            : Resultado(SituacaoDaConsulta.Ok, status);
    }

    private static bool CausadaPelaRede(Exception excecao)
    {
        for (var causa = excecao.InnerException; causa is not null; causa = causa.InnerException)
        {
            if (causa is HttpRequestException)
                return true;
        }

        return false;
    }

    private ResultadoDaConsulta Resultado(SituacaoDaConsulta situacao, StatusDaApi? status) =>
        new(situacao, status, relogio.GetUtcNow());
}
