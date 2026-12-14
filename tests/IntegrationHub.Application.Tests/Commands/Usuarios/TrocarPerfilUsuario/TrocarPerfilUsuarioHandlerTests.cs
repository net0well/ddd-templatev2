using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Commands.Usuarios.TrocarPerfilUsuario;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.SharedKernel.Exceptions;
using Wolverine;

namespace IntegrationHub.Application.Tests.Commands.Usuarios.TrocarPerfilUsuario;

public sealed class TrocarPerfilUsuarioHandlerTests
{
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string OutroAdmin = "9d8c7b6a-5f4e-4d3c-8b2a-1f0e9d8c7b6a";
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";

    private static readonly AutorDto Autor = new(AutorId, "Admin Teste");
    private static readonly UsuarioDto Administrador = new(Id, "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Administrador,
        Ativo: true, new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), TrocaSenhaPendente: false);
    private static readonly UsuarioDto Analista = Administrador with { Perfil = PerfilUsuario.Analista };

    private readonly IUsuarioPort _usuarios = A.Fake<IUsuarioPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();

    [Fact]
    public async Task DeveGravarOPerfilDado_QuandoTrocarOPerfil()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var registros = Capturar();
        Alvo(Administrador);
        AdministradoresAtivos(Id, OutroAdmin);

        await Handler().Handle(new TrocarPerfilUsuarioRequest(Id, PerfilUsuario.Analista, Autor), cancellationToken);

        A.CallTo(() => _usuarios.TrocarPerfilAsync(Id, PerfilUsuario.Analista, cancellationToken)).MustHaveHappenedOnceExactly();
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.TrocarPerfil);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Usuario);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Perfil.ShouldBe(PerfilUsuario.Analista);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(Id, "Ana Teste", "ana.teste@exemplo.com"));
        registro.CamposAlterados.ShouldBeEmpty();
    }

    [Fact]
    public async Task DevePromoverSemConferirAsTravas_QuandoOPerfilNovoForAdministrador()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var registros = Capturar();
        Alvo(Analista);

        await Handler().Handle(new TrocarPerfilUsuarioRequest(Id, PerfilUsuario.Administrador, Autor), cancellationToken);

        A.CallTo(() => _usuarios.ListarAdministradoresAtivosAsync(A<CancellationToken>._)).MustNotHaveHappened();
        A.CallTo(() => _usuarios.TrocarPerfilAsync(Id, PerfilUsuario.Administrador, cancellationToken)).MustHaveHappenedOnceExactly();
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Perfil.ShouldBe(PerfilUsuario.Administrador);
    }

    [Fact]
    public async Task DeveNaoChamarNemGravar_QuandoOPerfilForOMesmo()
    {
        var registros = Capturar();
        Alvo(Analista);

        await Handler().Handle(new TrocarPerfilUsuarioRequest(Id, PerfilUsuario.Analista, Autor), TestContext.Current.CancellationToken);

        A.CallTo(() => _usuarios.TrocarPerfilAsync(A<string>._, A<PerfilUsuario>._, A<CancellationToken>._)).MustNotHaveHappened();
        registros.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveRecusarSemTrocar_QuandoOAdminTirarOProprioAcesso()
    {
        var registros = Capturar();
        Alvo(Administrador with { Id = AutorId });
        AdministradoresAtivos(AutorId, OutroAdmin);

        var erro = await Should.ThrowAsync<BusinessRuleViolationException>(() => Handler().Handle(
            new TrocarPerfilUsuarioRequest(AutorId, PerfilUsuario.Analista, Autor), TestContext.Current.CancellationToken));

        erro.Code.ShouldBe("usuarios.proprio_acesso");
        A.CallTo(() => _usuarios.TrocarPerfilAsync(A<string>._, A<PerfilUsuario>._, A<CancellationToken>._)).MustNotHaveHappened();
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Perfil.ShouldBe(PerfilUsuario.Analista);
    }

    [Fact]
    public async Task DeveRecusarSemTrocar_QuandoForOUltimoAdministradorAtivo()
    {
        var registros = Capturar();
        Alvo(Administrador);
        AdministradoresAtivos(Id);

        var erro = await Should.ThrowAsync<BusinessRuleViolationException>(() => Handler().Handle(
            new TrocarPerfilUsuarioRequest(Id, PerfilUsuario.Analista, Autor), TestContext.Current.CancellationToken));

        erro.Code.ShouldBe("usuarios.sem_administrador_ativo");
        A.CallTo(() => _usuarios.TrocarPerfilAsync(A<string>._, A<PerfilUsuario>._, A<CancellationToken>._)).MustNotHaveHappened();
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(Id, "Ana Teste", "ana.teste@exemplo.com"));
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOUsuarioNaoExistir()
    {
        var registros = Capturar();
        A.CallTo(() => _usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns((UsuarioDto?)null);

        var erro = await Should.ThrowAsync<NotFoundException>(() => Handler().Handle(
            new TrocarPerfilUsuarioRequest(Id, PerfilUsuario.Administrador, Autor), TestContext.Current.CancellationToken));

        erro.Codigo.ShouldBe("usuarios.usuario_nao_encontrado");
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(Id));
        registro.Perfil.ShouldBe(PerfilUsuario.Administrador);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOKeycloakEstiverFora()
    {
        var registros = Capturar();
        Alvo(Analista);
        var indisponivel = new ServiceUnavailableException("usuarios.keycloak_indisponivel", "Não foi possível falar com o Keycloak.");
        A.CallTo(() => _usuarios.TrocarPerfilAsync(A<string>._, A<PerfilUsuario>._, A<CancellationToken>._)).ThrowsAsync(indisponivel);

        var erro = await Should.ThrowAsync<ServiceUnavailableException>(() => Handler().Handle(
            new TrocarPerfilUsuarioRequest(Id, PerfilUsuario.Administrador, Autor), TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(indisponivel);
        registros.ShouldHaveSingleItem().Resultado.ShouldBe(ResultadoAuditoria.Falha);
    }

    private TrocarPerfilUsuarioHandler Handler() => new(_usuarios, _bus);

    private void Alvo(UsuarioDto usuario) =>
        A.CallTo(() => _usuarios.ObterAsync(usuario.Id, A<CancellationToken>._)).Returns(usuario);

    private void AdministradoresAtivos(params string[] ids) =>
        A.CallTo(() => _usuarios.ListarAdministradoresAtivosAsync(A<CancellationToken>._)).Returns(ids);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }
}
