using System.Diagnostics;
using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using Microsoft.Extensions.Time.Testing;

namespace IntegrationHub.Application.Tests.Commands.Auditoria.RegistrarAuditoria;

public sealed class RegistrarAuditoriaHandlerTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 11, 13, 0, 0, TimeSpan.Zero);

    private readonly IRegistroAuditoriaRepository _registros = A.Fake<IRegistroAuditoriaRepository>();
    private readonly FakeTimeProvider _relogio = new(Agora);

    [Fact]
    public void DeveUsarAHoraDoRelogioEOTraceIdDaAtividade_QuandoRegistrar()
    {
        var gravados = Capturar();
        var request = new RegistrarAuditoriaRequest(AcaoAuditoria.Editar, ObjetoAuditoria.Usuario,
            new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste"),
            new AlvoAuditoriaDto("0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77", "Ana Teste", "ana.teste@exemplo.com"),
            ResultadoAuditoria.Sucesso, ["nome", "email"], PerfilUsuario.Analista);
        using var atividade = new Activity("acao-auditada").SetIdFormat(ActivityIdFormat.W3C).Start();

        new RegistrarAuditoriaHandler(_registros, _relogio).Handle(request);

        var registro = gravados.ShouldHaveSingleItem();
        registro.Quando.ShouldBe(Agora);
        registro.Id.Version.ShouldBe(7);
        registro.TraceId.ShouldBe(atividade.TraceId.ToHexString());
        registro.TraceId.ShouldNotBeNull().Length.ShouldBe(32);
        registro.Acao.ShouldBe(AcaoAuditoria.Editar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Usuario);
        registro.AutorId.ShouldBe("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f");
        registro.AutorNome.ShouldBe("Admin Teste");
        registro.AlvoId.ShouldBe("0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77");
        registro.AlvoNome.ShouldBe("Ana Teste");
        registro.AlvoEmail.ShouldBe("ana.teste@exemplo.com");
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.CamposAlterados.ShouldBe(["nome", "email"]);
        registro.Perfil.ShouldBe(PerfilUsuario.Analista);
    }

    [Fact]
    public void DeveGravarSemTraceId_QuandoNaoHouverAtividade()
    {
        var gravados = Capturar();
        var request = RegistrarAuditoriaRequest.Iniciar(
            AcaoAuditoria.Criar, new AutorDto(null, "Sistema (subida)"), AlvoAuditoriaDto.SoId("0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77"));

        new RegistrarAuditoriaHandler(_registros, _relogio).Handle(request);

        Activity.Current.ShouldBeNull();
        gravados.ShouldHaveSingleItem().TraceId.ShouldBeNull();
    }

    [Fact]
    public void DeveComecarComoFalhaSemCamposNemPerfil_QuandoIniciar()
    {
        var autor = new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");
        var alvo = AlvoAuditoriaDto.SoId("0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77");

        var desativacao = RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.Desativar, autor, alvo);
        var trocaPerfil = RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.TrocarPerfil, autor, alvo, PerfilUsuario.Administrador);

        desativacao.ShouldBe(new RegistrarAuditoriaRequest(
            AcaoAuditoria.Desativar, ObjetoAuditoria.Usuario, autor, alvo, ResultadoAuditoria.Falha, desativacao.CamposAlterados, null));
        desativacao.CamposAlterados.ShouldBeEmpty();
        trocaPerfil.Perfil.ShouldBe(PerfilUsuario.Administrador);
        trocaPerfil.Resultado.ShouldBe(ResultadoAuditoria.Falha);
    }

    private List<RegistroAuditoria> Capturar()
    {
        var gravados = new List<RegistroAuditoria>();
        A.CallTo(() => _registros.Adicionar(A<RegistroAuditoria>._)).Invokes((RegistroAuditoria registro) => gravados.Add(registro));

        return gravados;
    }
}
