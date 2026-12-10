namespace IntegrationHub.Web.Status;

// Consulta do status da Api usada pela página /rest.
public interface IConsultaDeStatus
{
    Task<ResultadoDaConsulta> ConsultarAsync(CancellationToken cancellationToken);
}
