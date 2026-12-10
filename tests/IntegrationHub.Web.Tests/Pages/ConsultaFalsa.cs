using IntegrationHub.Web.Status;

namespace IntegrationHub.Web.Tests.Pages;

// Responde as consultas da página na ordem em que o teste preparou as respostas; uma resposta pode ficar pendente até
// o teste liberá-la, e uma consulta sem resposta preparada espera até ser cancelada.
public sealed class ConsultaFalsa : IStatusService
{
    private readonly Lock _trava = new();
    private readonly Queue<TaskCompletionSource<ResultadoConsulta>> _respostas = new();
    private readonly List<CancellationToken> _consultas = [];

    public int Consultas
    {
        get
        {
            lock (_trava)
                return _consultas.Count;
        }
    }

    public CancellationToken UltimoCancelamento
    {
        get
        {
            lock (_trava)
                return _consultas[^1];
        }
    }

    public void Responder(ResultadoConsulta resultado) => ResponderDepois().SetResult(resultado);

    public TaskCompletionSource<ResultadoConsulta> ResponderDepois()
    {
        var resposta = new TaskCompletionSource<ResultadoConsulta>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_trava)
            _respostas.Enqueue(resposta);

        return resposta;
    }

    public Task<ResultadoConsulta> ConsultarAsync(CancellationToken cancellationToken)
    {
        lock (_trava)
        {
            _consultas.Add(cancellationToken);
            var resposta = _respostas.Count > 0 ? _respostas.Dequeue() : new TaskCompletionSource<ResultadoConsulta>();

            return resposta.Task.WaitAsync(cancellationToken);
        }
    }
}
