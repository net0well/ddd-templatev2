namespace IntegrationHub.Web.Sessao;

// Sem o hub.admin, o link vai só com o nome, sem endereço.
public sealed record LinkSessaoDto(string Nome, string? Url);
