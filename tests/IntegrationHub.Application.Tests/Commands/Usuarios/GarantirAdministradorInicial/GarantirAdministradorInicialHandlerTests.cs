using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Commands.Usuarios.GarantirAdministradorInicial;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Common.Options;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace IntegrationHub.Application.Tests.Commands.Usuarios.GarantirAdministradorInicial;

public sealed class GarantirAdministradorInicialHandlerTests
{
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string Email = "primeiro.admin@exemplo.com";
    private const string Senha = "Senha-Temporaria-Do-Segredo-9";

    private static readonly AutorDto Sistema = new(null, "Sistema (subida)");
    private static readonly UsuarioDto Existente = new(Id, "Ana", "Teste", Email, PerfilUsuario.Analista,
        Ativo: false, new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), TrocaSenhaPendente: false);

    private readonly IUsuarioPort _usuarios = A.Fake<IUsuarioPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();
    private readonly LoggerFalso _logger = new();

    [Fact]
    public async Task DeveCriarOAdministradorEGravarComoSistema_QuandoNaoHouverAdministradorAtivo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var registros = Capturar();
        AdministradoresAtivos();
        A.CallTo(() => _usuarios.ObterPorEmailAsync(Email, A<CancellationToken>._)).Returns((UsuarioDto?)null);
        A.CallTo(() => _usuarios.CriarAsync(Email, null, null, PerfilUsuario.Administrador, Senha, cancellationToken))
            .Returns(new ResultadoCriacaoUsuarioDto(Id, PerfilAtribuido: true));

        await Handler(Email, Senha).Handle(new GarantirAdministradorInicialRequest(), cancellationToken);

        A.CallTo(() => _usuarios.CriarAsync(Email, null, null, PerfilUsuario.Administrador, Senha, cancellationToken)).MustHaveHappenedOnceExactly();
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Criar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Usuario);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Perfil.ShouldBe(PerfilUsuario.Administrador);
        registro.Autor.ShouldBe(Sistema);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(Id, null, Email));
        registro.CamposAlterados.ShouldBeEmpty();
        _logger.Registros.ShouldBe([(LogLevel.Information, $"Administrador inicial criado (id {Id}).")]);
        _logger.Registros.ShouldAllBe(log => !log.Texto.Contains(Email) && !log.Texto.Contains(Senha));
    }

    [Fact]
    public async Task DeveNaoMudarNada_QuandoJaHouverAdministradorAtivo()
    {
        var registros = Capturar();
        AdministradoresAtivos("9d8c7b6a-5f4e-4d3c-8b2a-1f0e9d8c7b6a");

        await Handler(Email, Senha).Handle(new GarantirAdministradorInicialRequest(), TestContext.Current.CancellationToken);

        Fake.GetCalls(_usuarios).Select(chamada => chamada.Method.Name).ShouldBe([nameof(IUsuarioPort.ListarAdministradoresAtivosAsync)]);
        registros.ShouldBeEmpty();
        _logger.Registros.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null, Senha, "Bootstrap:EmailAdministrador")]
    [InlineData(Email, " ", "Bootstrap:SenhaTemporaria")]
    public async Task DeveAvisarONomeDaChaveSemOValor_QuandoFaltarAConfiguracao(string? email, string? senha, string chave)
    {
        var registros = Capturar();
        AdministradoresAtivos();

        await Handler(email, senha).Handle(new GarantirAdministradorInicialRequest(), TestContext.Current.CancellationToken);

        _logger.Registros.ShouldBe(
            [(LogLevel.Warning, $"Nenhum hub.admin ativo e a configuração {chave} está vazia: o administrador inicial não foi criado.")]);
        _logger.Registros.ShouldAllBe(log => !log.Texto.Contains(Email) && !log.Texto.Contains(Senha));
        Fake.GetCalls(_usuarios).Select(chamada => chamada.Method.Name).ShouldBe([nameof(IUsuarioPort.ListarAdministradoresAtivosAsync)]);
        registros.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveDarOPerfilEReativarSemTrocarASenha_QuandoOEmailJaExistir()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var registros = Capturar();
        AdministradoresAtivos();
        A.CallTo(() => _usuarios.ObterPorEmailAsync(Email, A<CancellationToken>._)).Returns(Existente);

        await Handler(Email, Senha).Handle(new GarantirAdministradorInicialRequest(), cancellationToken);

        A.CallTo(() => _usuarios.TrocarPerfilAsync(Id, PerfilUsuario.Administrador, cancellationToken)).MustHaveHappenedOnceExactly()
            .Then(A.CallTo(() => _usuarios.ReativarAsync(Id, cancellationToken)).MustHaveHappenedOnceExactly());
        A.CallTo(() => _usuarios.RedefinirSenhaAsync(A<string>._, A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
        A.CallTo(() => _usuarios.CriarAsync(A<string>._, A<string?>._, A<string?>._, A<PerfilUsuario>._, A<string>._, A<CancellationToken>._))
            .MustNotHaveHappened();
        registros.Select(registro => (registro.Acao, registro.Resultado, registro.Perfil)).ShouldBe(
        [
            (AcaoAuditoria.TrocarPerfil, ResultadoAuditoria.Sucesso, PerfilUsuario.Administrador),
            (AcaoAuditoria.Reativar, ResultadoAuditoria.Sucesso, (PerfilUsuario?)null)
        ]);
        registros.ShouldAllBe(registro => registro.Autor == Sistema && registro.Alvo == new AlvoAuditoriaDto(Id, "Ana Teste", Email));
    }

    [Fact]
    public async Task DeveSoReativar_QuandoOEmailJaForDeUmAdministradorDesativado()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var registros = Capturar();
        AdministradoresAtivos();
        A.CallTo(() => _usuarios.ObterPorEmailAsync(Email, A<CancellationToken>._))
            .Returns(Existente with { Perfil = PerfilUsuario.Administrador });

        await Handler(Email, Senha).Handle(new GarantirAdministradorInicialRequest(), cancellationToken);

        A.CallTo(() => _usuarios.ReativarAsync(Id, cancellationToken)).MustHaveHappenedOnceExactly();
        A.CallTo(() => _usuarios.TrocarPerfilAsync(A<string>._, A<PerfilUsuario>._, A<CancellationToken>._)).MustNotHaveHappened();
        registros.ShouldHaveSingleItem().Acao.ShouldBe(AcaoAuditoria.Reativar);
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOutraSubidaJaTiverCriadoOEmail()
    {
        var registros = Capturar();
        AdministradoresAtivos();
        A.CallTo(() => _usuarios.ObterPorEmailAsync(Email, A<CancellationToken>._)).Returns((UsuarioDto?)null);
        var conflito = new ConflictException("usuarios.email_em_uso", "Já existe um usuário com este e-mail.");
        A.CallTo(() => _usuarios.CriarAsync(A<string>._, A<string?>._, A<string?>._, A<PerfilUsuario>._, A<string>._, A<CancellationToken>._))
            .ThrowsAsync(conflito);

        var erro = await Should.ThrowAsync<ConflictException>(() =>
            Handler(Email, Senha).Handle(new GarantirAdministradorInicialRequest(), TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(conflito);
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Criar);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Autor.ShouldBe(Sistema);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(null, null, Email));
    }

    private GarantirAdministradorInicialHandler Handler(string? email, string? senha) =>
        new(_usuarios, _bus, Microsoft.Extensions.Options.Options.Create(new BootstrapOptions { EmailAdministrador = email, SenhaTemporaria = senha }), _logger);

    private void AdministradoresAtivos(params string[] ids) =>
        A.CallTo(() => _usuarios.ListarAdministradoresAtivosAsync(A<CancellationToken>._)).Returns(ids);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }

    // Guarda o nível e o texto de cada log, com o valor de cada propriedade da mensagem.
    private sealed class LoggerFalso : ILogger<GarantirAdministradorInicialHandler>
    {
        public List<(LogLevel Nivel, string Texto)> Registros { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Registros.Add((logLevel, formatter(state, exception)));
    }
}
