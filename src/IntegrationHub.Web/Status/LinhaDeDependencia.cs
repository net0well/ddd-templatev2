namespace IntegrationHub.Web.Status;

// Uma linha da tabela de dependências: situação em texto ("Conectado" ou "Erro") e tempo em "{n} ms".
public sealed record LinhaDeDependencia(string Nome, string Situacao, string Tempo, bool Conectada);
