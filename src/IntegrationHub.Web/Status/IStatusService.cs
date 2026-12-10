namespace IntegrationHub.Web.Status;

// Consulta do status da Api usada pela página /rest.
public interface IStatusService
{
    Task<ResultadoConsulta> ConsultarAsync(CancellationToken cancellationToken);
}
