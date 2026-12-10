namespace IntegrationHub.Web.Status;

// A situação vem em texto: "Conectado" ou "Erro".
public sealed record DependenciaDaApi(string Nome, string Situacao, long TempoDeRespostaEmMs)
{
    public bool Conectada => Situacao == "Conectado";
}
