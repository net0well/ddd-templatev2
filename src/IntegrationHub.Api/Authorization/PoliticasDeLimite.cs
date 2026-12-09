namespace IntegrationHub.Api.Authorization;

// por-usuario vale para toda rota; salesforce vai por atributo nas rotas que gastam a cota do Salesforce.
public static class PoliticasDeLimite
{
    public const string PorUsuario = "por-usuario";
    public const string Salesforce = "salesforce";
}
