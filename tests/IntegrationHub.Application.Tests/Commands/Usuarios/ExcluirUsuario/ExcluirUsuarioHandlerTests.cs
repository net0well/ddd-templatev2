using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Commands.Usuarios.ExcluirUsuario;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.SharedKernel.Exceptions;
using Wolverine;

namespace IntegrationHub.Application.Tests.Commands.Usuarios.ExcluirUsuario;

public sealed class ExcluirUsuarioHandlerTests
{
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";

    private static readonly AutorDto Autor = new(AutorId, "Admin Teste");
    private static readonly UsuarioDto Administrador = new(Id, "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Administrador,
        Ativo: true, new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), TrocaSenhaPendente: false);
    private static readonly AlvoAuditoriaDto AlvoAntes = new(Id, "Ana Teste", "ana.teste@exemplo.com");

    private readonly IUsuarioPort _usuarios = A.Fake<IUsuarioPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();

    [Fact]
    public async Task DeveExcluirEGuardarONomeEOEmailDeAntes_QuandoExcluir()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var registros = Capturar();
        A.CallTo(() => _usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Administrador);
        AdministradoresAtivos(Id, AutorId);

        await Handler().Handle(new ExcluirUsuarioRequest(Id, Autor), cancellationToken);

        A.CallTo(() => _usuarios.ExcluirAsync(Id, cancellationToken)).MustHaveHappenedOnceExactly();
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Excluir);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Usuario);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(AlvoAntes);
        registro.Perfil.ShouldBeNull();
    }

    [Fact]
    public async Task DeveRecusarSemExcluir_QuandoForOUltimoAdministradorAtivo()
    {
        var registros = Capturar();
        A.CallTo(() => _usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Administrador);
        AdministradoresAtivos(Id);

        var erro = await Should.ThrowAsync<BusinessRuleViolationException>(
            () => Handler().Handle(new ExcluirUsuarioRequest(Id, Autor), TestContext.Current.CancellationToken));

        erro.Code.ShouldBe("usuarios.sem_administrador_ativo");
        A.CallTo(() => _usuarios.ExcluirAsync(A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Excluir);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(AlvoAntes);
    }

    [Fact]
    public async Task DeveRecusarSemExcluir_QuandoOAdminExcluirASiMesmo()
    {
        var registros = Capturar();
        A.CallTo(() => _usuarios.ObterAsync(AutorId, A<CancellationToken>._)).Returns(Administrador with { Id = AutorId });
        AdministradoresAtivos(Id, AutorId);

        var erro = await Should.ThrowAsync<BusinessRuleViolationException>(
            () => Handler().Handle(new ExcluirUsuarioRequest(AutorId, Autor), TestContext.Current.CancellationToken));

        erro.Code.ShouldBe("usuarios.proprio_acesso");
        A.CallTo(() => _usuarios.ExcluirAsync(A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
        registros.ShouldHaveSingleItem().Resultado.ShouldBe(ResultadoAuditoria.Falha);
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOUsuarioNaoExistir()
    {
        var registros = Capturar();
        A.CallTo(() => _usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns((UsuarioDto?)null);

        var erro = await Should.ThrowAsync<NotFoundException>(
            () => Handler().Handle(new ExcluirUsuarioRequest(Id, Autor), TestContext.Current.CancellationToken));

        erro.Codigo.ShouldBe("usuarios.usuario_nao_encontrado");
        A.CallTo(() => _usuarios.ExcluirAsync(A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(Id));
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOKeycloakEstiverFora()
    {
        var registros = Capturar();
        var indisponivel = new ServiceUnavailableException("usuarios.keycloak_indisponivel", "Não foi possível falar com o Keycloak.");
        A.CallTo(() => _usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Administrador);
        AdministradoresAtivos(Id, AutorId);
        A.CallTo(() => _usuarios.ExcluirAsync(Id, A<CancellationToken>._)).ThrowsAsync(indisponivel);

        var erro = await Should.ThrowAsync<ServiceUnavailableException>(
            () => Handler().Handle(new ExcluirUsuarioRequest(Id, Autor), TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(indisponivel);
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(AlvoAntes);
    }

    private ExcluirUsuarioHandler Handler() => new(_usuarios, _bus);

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
