namespace IntegrationHub.Api.Authorization;

// Cada policy exige o papel do Keycloak de mesmo nome.
public static class Politicas
{
    public const string CrmLeitura = "crm.leitura";
    public const string CrmAtualizacao = "crm.atualizacao";
    public const string CrmSincronizacao = "crm.sincronizacao";
    public const string CrmExportacao = "crm.exportacao";
    public const string HubAdmin = "hub.admin";
}
