using IntegrationHub.Application.TransferObjects.Casos;

namespace IntegrationHub.Application.Ports;

public interface ICrmCasoPort
{
    // Do mais recente ao mais antigo, com desempate pelo id; filtro vazio ou só com espaços não filtra.
    Task<IReadOnlyList<CasoDto>> ListarAsync(string? contaIdCrm, string? status, int pular, int quantidade, CancellationToken cancellationToken);

    // Nulo quando o caso não existe ou o id é de outro objeto.
    Task<CasoDto?> ObterAsync(string idCrm, CancellationToken cancellationToken);
}
