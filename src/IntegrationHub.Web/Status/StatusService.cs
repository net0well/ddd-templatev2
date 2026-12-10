using IntegrationHub.Web.Authentication;

namespace IntegrationHub.Web.Status;

// Um por circuito (scoped): pega o access token do circuito e consulta o status da Api.
public sealed class StatusService(CircuitTokenStore tokens, StatusClient cliente, TimeProvider relogio) : IStatusService
{
    public async Task<ResultadoConsulta> ConsultarAsync(CancellationToken cancellationToken)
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
            return Resultado(SituacaoConsulta.ApiIndisponivel, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Resultado(SituacaoConsulta.ApiIndisponivel, null);
        }
        catch (InvalidOperationException excecao) when (CausadaPelaRede(excecao))
        {
            // Sem o discovery do Keycloak ainda lido (Web reiniciado depois do login), a falha de rede vem embrulhada.
            return Resultado(SituacaoConsulta.ApiIndisponivel, null);
        }

        if (accessToken is null)
            return Resultado(SituacaoConsulta.SessaoEncerrada, null);

        var status = await cliente.ObterStatusAsync(accessToken, cancellationToken);

        return status is null
            ? Resultado(SituacaoConsulta.ApiIndisponivel, null)
            : Resultado(SituacaoConsulta.Ok, status);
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

    private ResultadoConsulta Resultado(SituacaoConsulta situacao, StatusDto? status) =>
        new(situacao, status, relogio.GetUtcNow());
}
