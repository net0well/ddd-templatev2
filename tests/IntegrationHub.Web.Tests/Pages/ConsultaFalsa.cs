using IntegrationHub.Web.Status;

namespace IntegrationHub.Web.Tests.Pages;

// Responde as consultas da página na ordem em que o teste preparou as respostas; uma resposta pode ficar pendente até
// o teste liberá-la, e uma consulta sem resposta preparada espera até ser cancelada.
public sealed class ConsultaFalsa : IConsultaDeStatus
{
    private readonly Lock _trava = new();
    private readonly Queue<TaskCompletionSource<ResultadoDaConsulta>> _respostas = new();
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

    public void Responder(ResultadoDaConsulta resultado) => ResponderDepois().SetResult(resultado);

    public TaskCompletionSource<ResultadoDaConsulta> ResponderDepois()
    {
        var resposta = new TaskCompletionSource<ResultadoDaConsulta>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_trava)
            _respostas.Enqueue(resposta);

        return resposta;
    }

    public Task<ResultadoDaConsulta> ConsultarAsync(CancellationToken cancellationToken)
    {
        lock (_trava)
        {
            _consultas.Add(cancellationToken);
            var resposta = _respostas.Count > 0 ? _respostas.Dequeue() : new TaskCompletionSource<ResultadoDaConsulta>();

            return resposta.Task.WaitAsync(cancellationToken);
        }
    }
}
