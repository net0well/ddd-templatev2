using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Leads.ObterLead;

public sealed record ObterLeadRequest(string IdCrm, AutorDto Autor);
