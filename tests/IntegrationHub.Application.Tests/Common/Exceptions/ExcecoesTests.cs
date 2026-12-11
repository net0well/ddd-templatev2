using IntegrationHub.Application.Common.Exceptions;

namespace IntegrationHub.Application.Tests.Common.Exceptions;

public sealed class ExcecoesTests
{
    [Fact]
    public void DeveGuardarCodigoEMensagem_QuandoCriarAsExcecoesDaAplicacao()
    {
        var naoEncontrado = new NotFoundException("contas.conta_nao_encontrada", "Conta 001Xx000003DGb2AAG não encontrada.");
        var conflito = new ConflictException(
            "sincronizacoes.sincronizacao_em_andamento", "Já existe uma sincronização em andamento deste objeto.");
        var indisponivel = new ServiceUnavailableException(
            "usuarios.keycloak_indisponivel", "Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.");

        naoEncontrado.Codigo.ShouldBe("contas.conta_nao_encontrada");
        naoEncontrado.Message.ShouldBe("Conta 001Xx000003DGb2AAG não encontrada.");
        conflito.Codigo.ShouldBe("sincronizacoes.sincronizacao_em_andamento");
        conflito.Message.ShouldBe("Já existe uma sincronização em andamento deste objeto.");
        indisponivel.Codigo.ShouldBe("usuarios.keycloak_indisponivel");
        indisponivel.Message.ShouldBe("Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.");
    }
}
