using FakeItEasy;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.Queries.Usuarios.ListarUsuarios;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.Tests.Queries.Usuarios.ListarUsuarios;

public sealed class ListarUsuariosHandlerTests
{
    private readonly IUsuarioPort _usuarios = A.Fake<IUsuarioPort>();

    [Fact]
    public async Task DeveOrdenarPorNomeEDesempatarPorEmail_QuandoListar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        // Fora de ordem, com acento e maiúsculas: na ordem do código dos caracteres, "Érica" e "álvaro" iriam para o fim
        // e "Carla.B" viria antes de "carla.a".
        UsuarioResumoDto[] encontrados =
        [
            Usuario("5", "Érica", "Souza", "erica@exemplo.com"),
            Usuario("4", "eduardo", "Lima", "eduardo@exemplo.com"),
            Usuario("3", "Carla", "Dias", "Carla.B@exemplo.com"),
            Usuario("1", "álvaro", "Reis", "alvaro@exemplo.com"),
            Usuario("6", "Carla", "Dias", "carla.a@exemplo.com"),
            Usuario("2", "Ana", "Paula", "ana@exemplo.com"),
            Usuario("7", "Bruno", "Costa", "bruno@exemplo.com"),
        ];
        A.CallTo(() => _usuarios.ListarAsync("a", cancellationToken)).Returns(encontrados);

        var pagina = await new ListarUsuariosHandler(_usuarios).Handle(new ListarUsuariosRequest("a"), cancellationToken);

        pagina.Itens.Select(usuario => usuario.Id).ShouldBe(["1", "2", "7", "6", "3", "4", "5"]);
        pagina.Itens.ShouldAllBe(usuario => encontrados.Contains(usuario));
        pagina.Pagina.ShouldBe(1);
        pagina.TemProximaPagina.ShouldBeFalse();
    }

    [Fact]
    public async Task DeveDesempatarPeloId_QuandoNomeEEmailForemIguais()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        A.CallTo(() => _usuarios.ListarAsync(null, cancellationToken)).Returns(
            [Usuario("b", "Ana", "Paula", "ana@exemplo.com"), Usuario("a", "ANA", "PAULA", "ANA@exemplo.com")]);

        var pagina = await new ListarUsuariosHandler(_usuarios).Handle(new ListarUsuariosRequest(null), cancellationToken);

        pagina.Itens.Select(usuario => usuario.Id).ShouldBe(["a", "b"]);
    }

    [Fact]
    public async Task DevePaginarDeVinteEmVinte_QuandoNaoInformarOTamanho()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        // 41 usuários, do "Usuario 41" ao "Usuario 01", para a ordem trocar a sequência recebida.
        var encontrados = Enumerable.Range(1, 41).Reverse()
            .Select(numero => Usuario($"{numero:00}", "Usuario", $"{numero:00}", $"usuario{numero:00}@exemplo.com"))
            .ToList();
        A.CallTo(() => _usuarios.ListarAsync(null, cancellationToken)).Returns(encontrados);
        var handler = new ListarUsuariosHandler(_usuarios);

        var primeira = await handler.Handle(new ListarUsuariosRequest(null), cancellationToken);
        var segunda = await handler.Handle(new ListarUsuariosRequest(null, Pagina: 2), cancellationToken);
        var terceira = await handler.Handle(new ListarUsuariosRequest(null, Pagina: 3), cancellationToken);
        var semProximaComPaginaCheia = await new ListarUsuariosHandler(Port(encontrados.Skip(1).ToList()))
            .Handle(new ListarUsuariosRequest(null, Pagina: 2), cancellationToken);

        primeira.TamanhoPagina.ShouldBe(20);
        primeira.Itens.Select(usuario => usuario.Id).ShouldBe(Ids(1, 20));
        primeira.TemProximaPagina.ShouldBeTrue();
        segunda.Pagina.ShouldBe(2);
        segunda.Itens.Select(usuario => usuario.Id).ShouldBe(Ids(21, 20));
        segunda.TemProximaPagina.ShouldBeTrue();
        terceira.Itens.Select(usuario => usuario.Id).ShouldBe(["41"]);
        terceira.TemProximaPagina.ShouldBeFalse();
        semProximaComPaginaCheia.Itens.Count.ShouldBe(20);
        semProximaComPaginaCheia.TemProximaPagina.ShouldBeFalse();
    }

    [Fact]
    public async Task DeveDevolverPaginaVazia_QuandoAPaginaPassarDoFim()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        A.CallTo(() => _usuarios.ListarAsync(null, cancellationToken)).Returns([Usuario("1", "Ana", "Paula", "ana@exemplo.com")]);

        var pagina = await new ListarUsuariosHandler(_usuarios)
            .Handle(new ListarUsuariosRequest(null, Pagina: int.MaxValue, TamanhoPagina: 100), cancellationToken);

        pagina.Itens.ShouldBeEmpty();
        pagina.TemProximaPagina.ShouldBeFalse();
    }

    // O Wolverine escreve a mensagem que falhou no log de erro: o termo da busca pode ser nome ou e-mail.
    [Fact]
    public void DeveNaoMostrarABusca_QuandoConverterEmTexto()
    {
        var request = new ListarUsuariosRequest("ana.teste@exemplo.com", 2, 50);

        $"{request}".ShouldBe("ListarUsuariosRequest { Pagina = 2, TamanhoPagina = 50 }");
    }

    private static UsuarioResumoDto Usuario(string id, string nome, string sobrenome, string email) =>
        new(id, nome, sobrenome, email, PerfilUsuario.Analista, true);

    private static IUsuarioPort Port(IReadOnlyList<UsuarioResumoDto> usuarios)
    {
        var port = A.Fake<IUsuarioPort>();
        A.CallTo(() => port.ListarAsync(A<string?>._, A<CancellationToken>._)).Returns(usuarios);

        return port;
    }

    private static IEnumerable<string> Ids(int primeiro, int quantidade) =>
        Enumerable.Range(primeiro, quantidade).Select(numero => $"{numero:00}");
}
