using IntegrationHub.Application.TransferObjects.Leads;

namespace IntegrationHub.Application.Ports;

public interface ICrmLeadPort
{
    // Em ordem de nome, com desempate pelo id; filtro vazio ou só com espaços não filtra.
    Task<IReadOnlyList<LeadDto>> ListarAsync(string? nome, string? status, int pular, int quantidade, CancellationToken cancellationToken);

    // Nulo quando o lead não existe ou o id é de outro objeto.
    Task<LeadDto?> ObterAsync(string idCrm, CancellationToken cancellationToken);
}
