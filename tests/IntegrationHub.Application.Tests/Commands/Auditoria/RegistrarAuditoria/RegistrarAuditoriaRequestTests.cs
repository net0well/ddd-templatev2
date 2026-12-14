using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Auditoria;

namespace IntegrationHub.Application.Tests.Commands.Auditoria.RegistrarAuditoria;

public sealed class RegistrarAuditoriaRequestTests
{
    private const string IdCrm = "003gL00000Lw5S3QAJ";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");

    [Fact]
    public void DeveGuardarOObjetoEComecarComoFalhaSemPerfilNemCampos_QuandoIniciarComOObjeto()
    {
        var alvo = AlvoAuditoriaDto.SoId(IdCrm);

        var atualizacao = RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.Atualizar, ObjetoAuditoria.Contato, Autor, alvo);
        var consulta = RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.Consultar, ObjetoAuditoria.Lead, Autor, new AlvoAuditoriaDto(null, null, null));

        atualizacao.Acao.ShouldBe(AcaoAuditoria.Atualizar);
        atualizacao.Objeto.ShouldBe(ObjetoAuditoria.Contato);
        atualizacao.Autor.ShouldBe(Autor);
        atualizacao.Alvo.ShouldBe(alvo);
        atualizacao.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        atualizacao.CamposAlterados.ShouldBeEmpty();
        atualizacao.Perfil.ShouldBeNull();
        consulta.Acao.ShouldBe(AcaoAuditoria.Consultar);
        consulta.Objeto.ShouldBe(ObjetoAuditoria.Lead);
        consulta.Alvo.ShouldBe(new AlvoAuditoriaDto(null, null, null));
        consulta.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        consulta.CamposAlterados.ShouldBeEmpty();
        consulta.Perfil.ShouldBeNull();
    }
}
