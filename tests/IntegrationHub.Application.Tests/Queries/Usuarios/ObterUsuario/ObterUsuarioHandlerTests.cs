using FakeItEasy;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.Queries.Usuarios.ObterUsuario;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.Tests.Queries.Usuarios.ObterUsuario;

public sealed class ObterUsuarioHandlerTests
{
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private readonly IUsuarioPort _usuarios = A.Fake<IUsuarioPort>();

    [Fact]
    public async Task DeveDevolverOUsuario_QuandoOPortEncontrar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var usuario = new UsuarioDto(Id, "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Administrador, Ativo: true,
            new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), TrocaSenhaPendente: true);
        A.CallTo(() => _usuarios.ObterAsync(Id, cancellationToken)).Returns(usuario);

        var encontrado = await new ObterUsuarioHandler(_usuarios).Handle(new ObterUsuarioRequest(Id), cancellationToken);

        encontrado.ShouldBe(usuario);
    }

    [Fact]
    public async Task DeveLancarNaoEncontrado_QuandoOPortNaoAcharOUsuario()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        A.CallTo(() => _usuarios.ObterAsync(Id, cancellationToken)).Returns((UsuarioDto?)null);

        var erro = await Should.ThrowAsync<NotFoundException>(
            () => new ObterUsuarioHandler(_usuarios).Handle(new ObterUsuarioRequest(Id), cancellationToken));

        erro.Codigo.ShouldBe("usuarios.usuario_nao_encontrado");
        erro.Message.ShouldBe("Usuário não encontrado.");
    }
}
