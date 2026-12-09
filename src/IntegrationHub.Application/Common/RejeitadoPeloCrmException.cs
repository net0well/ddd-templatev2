namespace IntegrationHub.Application.Common;

public sealed class RejeitadoPeloCrmException(string mensagem) : Exception(mensagem)
{
    public string Codigo => "comum.rejeitado_pelo_crm";
}
