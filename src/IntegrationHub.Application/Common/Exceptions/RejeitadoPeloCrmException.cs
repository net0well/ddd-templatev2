namespace IntegrationHub.Application.Common.Exceptions;

// A mensagem é fixa: o Wolverine registra a exceção no log de erro, e o texto do Salesforce pode repetir o valor enviado.
public sealed class RejeitadoPeloCrmException(string erros) : Exception("O Salesforce recusou a alteração.")
{
    public string Codigo => "comum.rejeitado_pelo_crm";

    // "CODIGO: mensagem; CODIGO: mensagem", só para o detail do 422.
    public string Erros { get; } = erros;
}
