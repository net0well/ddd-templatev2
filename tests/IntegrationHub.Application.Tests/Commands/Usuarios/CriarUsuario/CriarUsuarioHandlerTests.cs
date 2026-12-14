using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Commands.Usuarios.CriarUsuario;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using Wolverine;

namespace IntegrationHub.Application.Tests.Commands.Usuarios.CriarUsuario;

public sealed class CriarUsuarioHandlerTests
{
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string Email = "ana.teste@exemplo.com";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");
    private static readonly CriarUsuarioRequest Request = new("Ana", "Teste", Email, PerfilUsuario.Administrador, Autor);

    private readonly IUsuarioPort _usuarios = A.Fake<IUsuarioPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();

    [Fact]
    public async Task DeveCriarComASenhaGeradaEOPerfil_QuandoOsDadosForemValidos()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        string? senhaEntregue = null;
        A.CallTo(() => _usuarios.CriarAsync(Email, "Ana", "Teste", PerfilUsuario.Administrador, A<string>._, cancellationToken))
            .Invokes((string _, string? _, string? _, PerfilUsuario _, string senha, CancellationToken _) => senhaEntregue = senha)
            .Returns(new ResultadoCriacaoUsuarioDto(Id, PerfilAtribuido: true));

        var criado = await Handler().Handle(Request, cancellationToken);

        senhaEntregue.ShouldNotBeNull().Length.ShouldBe(16);
        criado.ShouldBe(new UsuarioCriadoDto(Id, senhaEntregue, PerfilAtribuido: true));
    }

    [Fact]
    public async Task DeveGravarOPerfilDado_QuandoCriar()
    {
        var registros = Capturar();
        Criar(new ResultadoCriacaoUsuarioDto(Id, PerfilAtribuido: true));

        await Handler().Handle(Request with { Perfil = PerfilUsuario.Analista }, TestContext.Current.CancellationToken);

        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Criar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Usuario);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Perfil.ShouldBe(PerfilUsuario.Analista);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(Id, "Ana Teste", Email));
        registro.CamposAlterados.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveDevolverSemPerfilEGravarDoisRegistros_QuandoOPapelNaoForAtribuido()
    {
        var registros = Capturar();
        Criar(new ResultadoCriacaoUsuarioDto(Id, PerfilAtribuido: false));

        var criado = await Handler().Handle(Request, TestContext.Current.CancellationToken);

        criado.Id.ShouldBe(Id);
        criado.PerfilAtribuido.ShouldBeFalse();
        criado.SenhaTemporaria.Length.ShouldBe(16);
        registros.Count.ShouldBe(2);
        registros[0].Acao.ShouldBe(AcaoAuditoria.Criar);
        registros[0].Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registros[1].Acao.ShouldBe(AcaoAuditoria.TrocarPerfil);
        registros[1].Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registros.ShouldAllBe(registro => registro.Perfil == PerfilUsuario.Administrador
            && registro.Alvo == new AlvoAuditoriaDto(Id, "Ana Teste", Email)
            && registro.Autor == Autor);
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOEmailJaExistir()
    {
        var registros = Capturar();
        var conflito = new ConflictException("usuarios.email_em_uso", "Já existe um usuário com este e-mail.");
        A.CallTo(() => _usuarios.CriarAsync(A<string>._, A<string?>._, A<string?>._, A<PerfilUsuario>._, A<string>._, A<CancellationToken>._))
            .ThrowsAsync(conflito);

        var erro = await Should.ThrowAsync<ConflictException>(() => Handler().Handle(Request, TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(conflito);
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Criar);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Perfil.ShouldBe(PerfilUsuario.Administrador);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(null, "Ana Teste", Email));
        // Gravado mesmo se quem chamou desistir da requisição.
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOKeycloakEstiverFora()
    {
        var registros = Capturar();
        var indisponivel = new ServiceUnavailableException("usuarios.keycloak_indisponivel", "Não foi possível falar com o Keycloak.");
        A.CallTo(() => _usuarios.CriarAsync(A<string>._, A<string?>._, A<string?>._, A<PerfilUsuario>._, A<string>._, A<CancellationToken>._))
            .ThrowsAsync(indisponivel);

        var erro = await Should.ThrowAsync<ServiceUnavailableException>(() => Handler().Handle(Request, TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(indisponivel);
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Criar);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
    }

    // O Wolverine escreve a mensagem que falhou no log de erro: nome, sobrenome e e-mail ficam fora dela.
    [Fact]
    public void DeveNaoMostrarONomeNemOEmail_QuandoConverterEmTexto()
    {
        $"{Request}".ShouldBe("CriarUsuarioRequest { Perfil = Administrador, Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
    }

    private CriarUsuarioHandler Handler() => new(_usuarios, _bus);

    private void Criar(ResultadoCriacaoUsuarioDto resultado) =>
        A.CallTo(() => _usuarios.CriarAsync(A<string>._, A<string?>._, A<string?>._, A<PerfilUsuario>._, A<string>._, A<CancellationToken>._))
            .Returns(resultado);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }
}
