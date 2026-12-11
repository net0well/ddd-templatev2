using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Commands.Usuarios.EditarUsuario;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using Wolverine;

namespace IntegrationHub.Application.Tests.Commands.Usuarios.EditarUsuario;

public sealed class EditarUsuarioHandlerTests
{
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");
    private static readonly UsuarioDto Antes = new(Id, "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Analista, Ativo: true,
        new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), TrocaSenhaPendente: false);
    private static readonly EditarUsuarioRequest SemMudanca = new(Id, "Ana", "Teste", "ana.teste@exemplo.com", Autor);

    private readonly IUsuarioPort _usuarios = A.Fake<IUsuarioPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();

    public EditarUsuarioHandlerTests() =>
        A.CallTo(() => _usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Antes);

    [Fact]
    public async Task DeveGravarSoOsNomesDosCamposAlterados_QuandoEditar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var registros = Capturar();

        await Handler().Handle(SemMudanca with { Sobrenome = "Silva", Email = "ana.silva@exemplo.com" }, cancellationToken);

        A.CallTo(() => _usuarios.EditarAsync(Id, "Ana", "Silva", "ana.silva@exemplo.com", cancellationToken)).MustHaveHappenedOnceExactly();
        var registro = registros.ShouldHaveSingleItem();
        registro.CamposAlterados.ShouldBe(["sobrenome", "email"]);
        $"{registro}".ShouldNotContain("Silva");
        $"{registro}".ShouldNotContain("ana.silva@exemplo.com");
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(Id, "Ana Teste", "ana.teste@exemplo.com"));
    }

    [Fact]
    public async Task DeveGuardarONomeEOEmailDeAntes_QuandoEditar()
    {
        var registros = Capturar();

        await Handler().Handle(
            new EditarUsuarioRequest(Id, "Beatriz", "Souza", "beatriz.souza@exemplo.com", Autor), TestContext.Current.CancellationToken);

        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Editar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Usuario);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(Id, "Ana Teste", "ana.teste@exemplo.com"));
        registro.CamposAlterados.ShouldBe(["nome", "sobrenome", "email"]);
        registro.Perfil.ShouldBeNull();
    }

    // O Keycloak guarda o e-mail em minúsculas: mudar só a caixa do e-mail também não muda nada.
    [Fact]
    public async Task DeveNaoChamarNemGravar_QuandoNadaMudar()
    {
        var registros = Capturar();

        await Handler().Handle(SemMudanca, TestContext.Current.CancellationToken);
        await Handler().Handle(SemMudanca with { Email = "Ana.Teste@Exemplo.com" }, TestContext.Current.CancellationToken);

        A.CallTo(() => _usuarios.EditarAsync(A<string>._, A<string>._, A<string>._, A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
        registros.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOUsuarioNaoExistir()
    {
        var registros = Capturar();
        A.CallTo(() => _usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns((UsuarioDto?)null);

        var erro = await Should.ThrowAsync<NotFoundException>(
            () => Handler().Handle(SemMudanca with { Nome = "Beatriz" }, TestContext.Current.CancellationToken));

        erro.Codigo.ShouldBe("usuarios.usuario_nao_encontrado");
        A.CallTo(() => _usuarios.EditarAsync(A<string>._, A<string>._, A<string>._, A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Editar);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(Id));
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOEmailJaExistir()
    {
        var registros = Capturar();
        var conflito = new ConflictException("usuarios.email_em_uso", "Já existe um usuário com este e-mail.");
        A.CallTo(() => _usuarios.EditarAsync(A<string>._, A<string>._, A<string>._, A<string>._, A<CancellationToken>._)).ThrowsAsync(conflito);

        var erro = await Should.ThrowAsync<ConflictException>(
            () => Handler().Handle(SemMudanca with { Email = "outra@exemplo.com" }, TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(conflito);
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(Id, "Ana Teste", "ana.teste@exemplo.com"));
        registro.CamposAlterados.ShouldBe(["email"]);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOKeycloakEstiverFora()
    {
        var registros = Capturar();
        var indisponivel = new ServiceUnavailableException("usuarios.keycloak_indisponivel", "Não foi possível falar com o Keycloak.");
        A.CallTo(() => _usuarios.ObterAsync(Id, A<CancellationToken>._)).ThrowsAsync(indisponivel);

        var erro = await Should.ThrowAsync<ServiceUnavailableException>(
            () => Handler().Handle(SemMudanca with { Nome = "Beatriz" }, TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(indisponivel);
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(Id));
    }

    // O Wolverine escreve a mensagem que falhou no log de erro: nome, sobrenome e e-mail ficam fora dela.
    [Fact]
    public void DeveNaoMostrarONomeNemOEmail_QuandoConverterEmTexto()
    {
        $"{SemMudanca}".ShouldBe(
            $"EditarUsuarioRequest {{ Id = {Id}, Autor = AutorDto {{ Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f }} }}");
    }

    private EditarUsuarioHandler Handler() => new(_usuarios, _bus);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }
}
