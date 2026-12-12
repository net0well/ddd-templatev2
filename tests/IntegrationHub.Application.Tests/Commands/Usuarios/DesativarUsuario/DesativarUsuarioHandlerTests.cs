using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Commands.Usuarios.DesativarUsuario;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.SharedKernel.Exceptions;
using Wolverine;

namespace IntegrationHub.Application.Tests.Commands.Usuarios.DesativarUsuario;

public sealed class DesativarUsuarioHandlerTests
{
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";

    private static readonly AutorDto Autor = new(AutorId, "Admin Teste");
    private static readonly UsuarioDto Ativo = new(Id, "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Administrador,
        Ativo: true, new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), TrocaSenhaPendente: false);
    private static readonly AlvoAuditoriaDto AlvoAntes = new(Id, "Ana Teste", "ana.teste@exemplo.com");

    [Fact]
    public async Task DeveDesativarEGravarSucesso_QuandoHouverOutroAdministradorAtivo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (usuarios, bus, registros) = Fakes();
        A.CallTo(() => usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Ativo);
        A.CallTo(() => usuarios.ListarAdministradoresAtivosAsync(A<CancellationToken>._)).Returns([Id, AutorId]);

        await new DesativarUsuarioHandler(usuarios, bus).Handle(new DesativarUsuarioRequest(Id, Autor), cancellationToken);

        A.CallTo(() => usuarios.DesativarAsync(Id, cancellationToken)).MustHaveHappenedOnceExactly();
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Desativar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Usuario);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(AlvoAntes);
        registro.Perfil.ShouldBeNull();
    }

    [Fact]
    public async Task DeveNaoChamarNemGravar_QuandoJaEstiverDesativado()
    {
        var (usuarios, bus, registros) = Fakes();
        A.CallTo(() => usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Ativo with { Ativo = false });

        await new DesativarUsuarioHandler(usuarios, bus).Handle(new DesativarUsuarioRequest(Id, Autor), TestContext.Current.CancellationToken);

        A.CallTo(() => usuarios.DesativarAsync(A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
        registros.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveRecusarSemDesativar_QuandoOAdminDesativarASiMesmo()
    {
        var (usuarios, bus, registros) = Fakes();
        A.CallTo(() => usuarios.ObterAsync(AutorId, A<CancellationToken>._)).Returns(Ativo with { Id = AutorId });
        A.CallTo(() => usuarios.ListarAdministradoresAtivosAsync(A<CancellationToken>._)).Returns([Id, AutorId]);

        var erro = await Should.ThrowAsync<BusinessRuleViolationException>(() => new DesativarUsuarioHandler(usuarios, bus)
            .Handle(new DesativarUsuarioRequest(AutorId, Autor), TestContext.Current.CancellationToken));

        erro.Code.ShouldBe("usuarios.proprio_acesso");
        A.CallTo(() => usuarios.DesativarAsync(A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
        registros.ShouldHaveSingleItem().Resultado.ShouldBe(ResultadoAuditoria.Falha);
    }

    // 404, 422 (último administrador ativo) e 503: em cada um, a Falha é gravada e a mesma exceção sobe.
    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoAAcaoFalhar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var indisponivel = new ServiceUnavailableException("usuarios.keycloak_indisponivel", "Não foi possível falar com o Keycloak.");

        var (naoEncontrado, registrosNaoEncontrado, desativouNaoEncontrado) = await Executar(
            usuarios => A.CallTo(() => usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns((UsuarioDto?)null), cancellationToken);
        var (ultimoAdmin, registrosUltimoAdmin, desativouUltimoAdmin) = await Executar(usuarios =>
        {
            A.CallTo(() => usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Ativo);
            A.CallTo(() => usuarios.ListarAdministradoresAtivosAsync(A<CancellationToken>._)).Returns([Id]);
        }, cancellationToken);
        var (foraDoAr, registrosForaDoAr, _) = await Executar(usuarios =>
        {
            A.CallTo(() => usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Ativo);
            A.CallTo(() => usuarios.ListarAdministradoresAtivosAsync(A<CancellationToken>._)).Returns([Id, AutorId]);
            A.CallTo(() => usuarios.DesativarAsync(Id, A<CancellationToken>._)).ThrowsAsync(indisponivel);
        }, cancellationToken);

        naoEncontrado.ShouldBeOfType<NotFoundException>().Codigo.ShouldBe("usuarios.usuario_nao_encontrado");
        ultimoAdmin.ShouldBeOfType<BusinessRuleViolationException>().Code.ShouldBe("usuarios.sem_administrador_ativo");
        foraDoAr.ShouldBeSameAs(indisponivel);
        desativouNaoEncontrado.ShouldBeFalse();
        desativouUltimoAdmin.ShouldBeFalse();
        registrosNaoEncontrado.ShouldHaveSingleItem().Alvo.ShouldBe(AlvoAuditoriaDto.SoId(Id));
        registrosUltimoAdmin.ShouldHaveSingleItem().Alvo.ShouldBe(AlvoAntes);
        registrosForaDoAr.ShouldHaveSingleItem().Alvo.ShouldBe(AlvoAntes);
        new[] { registrosNaoEncontrado, registrosUltimoAdmin, registrosForaDoAr }.SelectMany(registros => registros)
            .ShouldAllBe(registro => registro.Acao == AcaoAuditoria.Desativar && registro.Resultado == ResultadoAuditoria.Falha);
    }

    private static async Task<(Exception Erro, List<RegistrarAuditoriaRequest> Registros, bool Desativou)> Executar(
        Action<IUsuarioPort> configurar, CancellationToken cancellationToken)
    {
        var (usuarios, bus, registros) = Fakes();
        var desativou = false;
        A.CallTo(() => usuarios.DesativarAsync(Id, A<CancellationToken>._)).Invokes(() => desativou = true);
        configurar(usuarios);

        var erro = await Should.ThrowAsync<Exception>(
            () => new DesativarUsuarioHandler(usuarios, bus).Handle(new DesativarUsuarioRequest(Id, Autor), cancellationToken));
        // Gravado mesmo se quem chamou desistir da requisição.
        A.CallTo(() => bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();

        return (erro, registros, desativou);
    }

    private static (IUsuarioPort Usuarios, IMessageBus Bus, List<RegistrarAuditoriaRequest> Registros) Fakes()
    {
        var usuarios = A.Fake<IUsuarioPort>();
        var bus = A.Fake<IMessageBus>();
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return (usuarios, bus, registros);
    }
}
