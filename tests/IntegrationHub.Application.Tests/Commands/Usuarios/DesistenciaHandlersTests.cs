using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Commands.Usuarios.CriarUsuario;
using IntegrationHub.Application.Commands.Usuarios.DesativarUsuario;
using IntegrationHub.Application.Commands.Usuarios.EditarUsuario;
using IntegrationHub.Application.Commands.Usuarios.ExcluirUsuario;
using IntegrationHub.Application.Commands.Usuarios.GarantirAdministradorInicial;
using IntegrationHub.Application.Commands.Usuarios.ReativarUsuario;
using IntegrationHub.Application.Commands.Usuarios.RedefinirSenhaUsuario;
using IntegrationHub.Application.Commands.Usuarios.TrocarPerfilUsuario;
using IntegrationHub.Application.Common.Options;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Usuarios;
using Microsoft.Extensions.Logging.Abstractions;
using Wolverine;

namespace IntegrationHub.Application.Tests.Commands.Usuarios;

// Quem chamou desiste logo depois que o Keycloak aceitou a mudança: o registro de Sucesso sai mesmo assim. O bus falso
// recusa o token cancelado, como o Wolverine faz ao gravar.
public sealed class DesistenciaHandlersTests
{
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string Email = "ana.teste@exemplo.com";

    private static readonly AutorDto Autor = new(AutorId, "Admin Teste");
    private static readonly UsuarioDto Ana = new(Id, "Ana", "Teste", Email, PerfilUsuario.Analista,
        Ativo: true, new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), TrocaSenhaPendente: false);
    private static readonly ResultadoCriacaoUsuarioDto Criado = new(Id, PerfilAtribuido: true);

    [Fact]
    public async Task DeveGravarSucesso_QuandoQuemChamouDesistirDepoisDaMudancaNoKeycloak()
    {
        var registros = new[]
        {
            await DesistirDepoisDaMudancaAsync(
                (usuarios, desistir) => A.CallTo(() => usuarios.CriarAsync(Email, "Ana", "Teste", PerfilUsuario.Analista, A<string>._, A<CancellationToken>._))
                    .ReturnsLazily(() => Desistir(desistir, Criado)),
                (usuarios, bus, token) => new CriarUsuarioHandler(usuarios, bus)
                    .Handle(new CriarUsuarioRequest("Ana", "Teste", Email, PerfilUsuario.Analista, Autor), token)),
            await DesistirDepoisDaMudancaAsync(
                (usuarios, desistir) => A.CallTo(() => usuarios.EditarAsync(Id, "Ana Maria", "Teste", Email, A<CancellationToken>._)).Invokes(desistir),
                (usuarios, bus, token) => new EditarUsuarioHandler(usuarios, bus)
                    .Handle(new EditarUsuarioRequest(Id, "Ana Maria", "Teste", Email, Autor), token)),
            await DesistirDepoisDaMudancaAsync(
                (usuarios, desistir) => A.CallTo(() => usuarios.TrocarPerfilAsync(Id, PerfilUsuario.Administrador, A<CancellationToken>._)).Invokes(desistir),
                (usuarios, bus, token) => new TrocarPerfilUsuarioHandler(usuarios, bus)
                    .Handle(new TrocarPerfilUsuarioRequest(Id, PerfilUsuario.Administrador, Autor), token)),
            await DesistirDepoisDaMudancaAsync(
                (usuarios, desistir) => A.CallTo(() => usuarios.DesativarAsync(Id, A<CancellationToken>._)).Invokes(desistir),
                (usuarios, bus, token) => new DesativarUsuarioHandler(usuarios, bus).Handle(new DesativarUsuarioRequest(Id, Autor), token)),
            await DesistirDepoisDaMudancaAsync(
                (usuarios, desistir) =>
                {
                    A.CallTo(() => usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Ana with { Ativo = false });
                    A.CallTo(() => usuarios.ReativarAsync(Id, A<CancellationToken>._)).Invokes(desistir);
                },
                (usuarios, bus, token) => new ReativarUsuarioHandler(usuarios, bus).Handle(new ReativarUsuarioRequest(Id, Autor), token)),
            await DesistirDepoisDaMudancaAsync(
                (usuarios, desistir) => A.CallTo(() => usuarios.RedefinirSenhaAsync(Id, A<string>._, A<CancellationToken>._)).Invokes(desistir),
                (usuarios, bus, token) => new RedefinirSenhaUsuarioHandler(usuarios, bus).Handle(new RedefinirSenhaUsuarioRequest(Id, Autor), token)),
            await DesistirDepoisDaMudancaAsync(
                (usuarios, desistir) => A.CallTo(() => usuarios.ExcluirAsync(Id, A<CancellationToken>._)).Invokes(desistir),
                (usuarios, bus, token) => new ExcluirUsuarioHandler(usuarios, bus).Handle(new ExcluirUsuarioRequest(Id, Autor), token)),
            await DesistirDepoisDaMudancaAsync(
                (usuarios, desistir) =>
                {
                    A.CallTo(() => usuarios.ListarAdministradoresAtivosAsync(A<CancellationToken>._)).Returns([]);
                    A.CallTo(() => usuarios.ObterPorEmailAsync(Email, A<CancellationToken>._)).Returns((UsuarioDto?)null);
                    A.CallTo(() => usuarios.CriarAsync(Email, null, null, PerfilUsuario.Administrador, "Senha-Do-Segredo-9", A<CancellationToken>._))
                        .ReturnsLazily(() => Desistir(desistir, Criado));
                },
                (usuarios, bus, token) => new GarantirAdministradorInicialHandler(usuarios, bus,
                        Microsoft.Extensions.Options.Options.Create(new BootstrapOptions { EmailAdministrador = Email, SenhaTemporaria = "Senha-Do-Segredo-9" }),
                        NullLogger<GarantirAdministradorInicialHandler>.Instance)
                    .Handle(new GarantirAdministradorInicialRequest(), token)),
        };

        registros.Select(doHandler => string.Join(", ", doHandler.Select(registro => $"{registro.Acao} {registro.Resultado}"))).ShouldBe(
        [
            "Criar Sucesso", "Editar Sucesso", "TrocarPerfil Sucesso", "Desativar Sucesso", "Reativar Sucesso", "RedefinirSenha Sucesso",
            "Excluir Sucesso", "Criar Sucesso",
        ]);
    }

    // Prepara o handler com a ação que muda o Keycloak e desiste durante ela; devolve os registros gravados.
    private static async Task<List<RegistrarAuditoriaRequest>> DesistirDepoisDaMudancaAsync(
        Action<IUsuarioPort, Action> configurar, Func<IUsuarioPort, IMessageBus, CancellationToken, Task> executar)
    {
        var usuarios = A.Fake<IUsuarioPort>();
        var bus = A.Fake<IMessageBus>();
        var registros = new List<RegistrarAuditoriaRequest>();
        using var cancelamento = new CancellationTokenSource();
        A.CallTo(() => bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken token, TimeSpan? _) =>
            {
                token.ThrowIfCancellationRequested();
                registros.Add((RegistrarAuditoriaRequest)mensagem);
            });
        A.CallTo(() => usuarios.ObterAsync(Id, A<CancellationToken>._)).Returns(Ana);
        A.CallTo(() => usuarios.ListarAdministradoresAtivosAsync(A<CancellationToken>._)).Returns([AutorId]);
        configurar(usuarios, cancelamento.Cancel);

        await executar(usuarios, bus, cancelamento.Token);

        cancelamento.IsCancellationRequested.ShouldBeTrue();
        return registros;
    }

    private static T Desistir<T>(Action desistir, T resultado)
    {
        desistir();
        return resultado;
    }
}
