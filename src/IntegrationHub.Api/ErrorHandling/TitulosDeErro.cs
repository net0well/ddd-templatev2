namespace IntegrationHub.Api.ErrorHandling;

public static class TitulosDeErro
{
    public const string DadosInvalidos = "Dados inválidos";
    public const string NaoAutenticado = "Não autenticado";
    public const string AcessoNegado = "Acesso negado";
    public const string RecursoNaoEncontrado = "Recurso não encontrado";
    public const string Conflito = "Conflito";
    public const string RegraDeNegocioViolada = "Regra de negócio violada";
    public const string RecusadoPeloCrm = "Recusado pelo CRM";
    public const string LimiteDeRequisicoesExcedido = "Limite de requisições excedido";
    public const string ErroInterno = "Erro interno";
    public const string SistemaExternoIndisponivel = "Sistema externo indisponível";
    public const string RequisicaoInvalida = "Requisição inválida";

    public static string DoStatus(int status) => status switch
    {
        StatusCodes.Status400BadRequest => DadosInvalidos,
        StatusCodes.Status401Unauthorized => NaoAutenticado,
        StatusCodes.Status403Forbidden => AcessoNegado,
        StatusCodes.Status404NotFound => RecursoNaoEncontrado,
        StatusCodes.Status409Conflict => Conflito,
        StatusCodes.Status422UnprocessableEntity => RegraDeNegocioViolada,
        StatusCodes.Status429TooManyRequests => LimiteDeRequisicoesExcedido,
        StatusCodes.Status500InternalServerError => ErroInterno,
        StatusCodes.Status503ServiceUnavailable => SistemaExternoIndisponivel,
        >= StatusCodes.Status500InternalServerError => ErroInterno,
        _ => RequisicaoInvalida
    };
}
