using IntegrationHub.Application.Common.Exceptions;
using Microsoft.EntityFrameworkCore;
using Polly.CircuitBreaker;

namespace IntegrationHub.IntegrationTests.Api.Exemplos;

public sealed class LancarErroHandler
{
    public const string MensagemInterna = "Falha interna com Password=segredo-do-banco";
    public const string CodigoSistemaIndisponivel = "exemplos.sistema_exemplo_indisponivel";
    public const string MensagemSistemaIndisponivel = "Não foi possível falar com o sistema de exemplo. Tente de novo em alguns minutos.";

    public void Handle(LancarErroRequest request)
    {
        if (request.Erro == ErroExemplo.RegraDeNegocio)
            new EntidadeExemplo().Verificar(new RegraExemplo());

        throw request.Erro switch
        {
            ErroExemplo.NaoEncontrado => new NotFoundException("exemplos.exemplo_nao_encontrado", "Exemplo 001Xx000003DGb2AAG não encontrado."),
            ErroExemplo.Conflito => new ConflictException("exemplos.exemplo_em_andamento", "Já existe um exemplo em andamento."),
            ErroExemplo.RejeitadoPeloCrm => new RejeitadoPeloCrmException("FIELD_CUSTOM_VALIDATION_EXCEPTION: O telefone deve ter DDD."),
            ErroExemplo.Concorrencia => new DbUpdateConcurrencyException("Registro alterado por outra transação."),
            ErroExemplo.FalhaHttp => new HttpRequestException("Falha ao chamar https://exemplo.my.salesforce.com"),
            ErroExemplo.ExecucaoRecusada => new BrokenCircuitException("Circuito aberto"),
            ErroExemplo.SistemaIndisponivel => new ServiceUnavailableException(CodigoSistemaIndisponivel, MensagemSistemaIndisponivel),
            _ => new InvalidOperationException(MensagemInterna)
        };
    }
}
