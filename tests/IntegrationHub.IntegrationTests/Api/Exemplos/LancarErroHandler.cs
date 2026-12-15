using IntegrationHub.Application.Common.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace IntegrationHub.IntegrationTests.Api.Exemplos;

public sealed class LancarErroHandler
{
    public const string MensagemInterna = "Falha interna com Password=segredo-do-banco";
    public const string CodigoSistemaIndisponivel = "exemplos.sistema_exemplo_indisponivel";
    public const string MensagemSistemaIndisponivel = "Não foi possível falar com o sistema de exemplo. Tente de novo em alguns minutos.";
    public const string ErrosRecusadoPeloCrm =
        "INVALID_EMAIL_ADDRESS: Email: invalid email address: nao-e-um-email; FIELD_CUSTOM_VALIDATION_EXCEPTION: O telefone deve ter DDD.";

    public void Handle(LancarErroRequest request)
    {
        if (request.Erro == ErroExemplo.RegraDeNegocio)
            new EntidadeExemplo().Verificar(new RegraExemplo());

        throw request.Erro switch
        {
            ErroExemplo.NaoEncontrado => new NotFoundException("exemplos.exemplo_nao_encontrado", "Exemplo 001Xx000003DGb2AAG não encontrado."),
            ErroExemplo.Conflito => new ConflictException("exemplos.exemplo_em_andamento", "Já existe um exemplo em andamento."),
            ErroExemplo.RejeitadoPeloCrm => new RejeitadoPeloCrmException(ErrosRecusadoPeloCrm),
            ErroExemplo.Concorrencia => new DbUpdateConcurrencyException("Registro alterado por outra transação."),
            ErroExemplo.SistemaIndisponivel => new ServiceUnavailableException(CodigoSistemaIndisponivel, MensagemSistemaIndisponivel),
            _ => new InvalidOperationException(MensagemInterna)
        };
    }
}
