namespace IntegrationHub.Api.ErrorHandling;

public static class CodigosDeErro
{
    public const string Validacao = "comum.validacao";
    public const string NaoAutenticado = "comum.nao_autenticado";
    public const string AcessoNegado = "comum.acesso_negado";
    public const string NaoEncontrado = "comum.nao_encontrado";
    public const string Concorrencia = "comum.concorrencia";
    public const string LimiteDeRequisicoes = "comum.limite_requisicoes";
    public const string ErroInterno = "comum.erro_interno";
    public const string SistemaExternoIndisponivel = "comum.sistema_externo_indisponivel";
    public const string RequisicaoInvalida = "comum.requisicao_invalida";

    // Código dos erros gerados pelo próprio ASP.NET Core, que não passam por uma exceção da aplicação.
    public static string DoStatus(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Validacao,
        StatusCodes.Status401Unauthorized => NaoAutenticado,
        StatusCodes.Status403Forbidden => AcessoNegado,
        StatusCodes.Status404NotFound => NaoEncontrado,
        StatusCodes.Status429TooManyRequests => LimiteDeRequisicoes,
        StatusCodes.Status503ServiceUnavailable => SistemaExternoIndisponivel,
        >= StatusCodes.Status500InternalServerError => ErroInterno,
        _ => RequisicaoInvalida
    };
}
