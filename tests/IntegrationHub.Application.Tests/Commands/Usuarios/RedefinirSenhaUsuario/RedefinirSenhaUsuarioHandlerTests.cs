using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Commands.Usuarios.RedefinirSenhaUsuario;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using Wolverine;

namespace IntegrationHub.Application.Tests.Commands.Usuarios.RedefinirSenhaUsuario;

public sealed class RedefinirSenhaUsuarioHandlerTests
{
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");
    private static readonly UsuarioDto Usuario = new(Id, "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Analista,
        Ativo: true, new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), TrocaSenhaPendente: false);

    private readonly IUsuarioPort _usuarios = A.Fake<IUsuarioPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();

    [Fact]
    public async Task DeveDevolverASenhaEntregueAoPortSemGravaLa_QuandoRedefinir()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var registros = Capturar();
        string? senhaEntregue = null;
        A.CallTo(() => _usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Usuario);
        A.CallTo(() => _usuarios.RedefinirSenhaAsync(Id, A<string>._, cancellationToken))
            .Invokes((string _, string senha, CancellationToken _) => senhaEntregue = senha);

        var redefinida = await Handler().Handle(new RedefinirSenhaUsuarioRequest(Id, Autor), cancellationToken);

        senhaEntregue.ShouldNotBeNull().Length.ShouldBe(16);
        redefinida.SenhaTemporaria.ShouldBe(senhaEntregue);
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.RedefinirSenha);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Usuario);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(Id, "Ana Teste", "ana.teste@exemplo.com"));
        registro.CamposAlterados.ShouldBeEmpty();
        registro.Perfil.ShouldBeNull();
        $"{registro}".ShouldNotContain(senhaEntregue);
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOUsuarioNaoExistir()
    {
        var registros = Capturar();
        A.CallTo(() => _usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns((UsuarioDto?)null);

        var erro = await Should.ThrowAsync<NotFoundException>(
            () => Handler().Handle(new RedefinirSenhaUsuarioRequest(Id, Autor), TestContext.Current.CancellationToken));

        erro.Codigo.ShouldBe("usuarios.usuario_nao_encontrado");
        A.CallTo(() => _usuarios.RedefinirSenhaAsync(A<string>._, A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.RedefinirSenha);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(Id));
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOKeycloakEstiverFora()
    {
        var registros = Capturar();
        var indisponivel = new ServiceUnavailableException("usuarios.keycloak_indisponivel", "Não foi possível falar com o Keycloak.");
        A.CallTo(() => _usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Usuario);
        A.CallTo(() => _usuarios.RedefinirSenhaAsync(Id, A<string>._, A<CancellationToken>._)).ThrowsAsync(indisponivel);

        var erro = await Should.ThrowAsync<ServiceUnavailableException>(
            () => Handler().Handle(new RedefinirSenhaUsuarioRequest(Id, Autor), TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(indisponivel);
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(Id, "Ana Teste", "ana.teste@exemplo.com"));
    }

    private RedefinirSenhaUsuarioHandler Handler() => new(_usuarios, _bus);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }
}
