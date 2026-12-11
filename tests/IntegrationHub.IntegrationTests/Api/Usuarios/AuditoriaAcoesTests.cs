using Alba;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

// O que vale para todas as ações da gestão de usuários: só grava o que mudou ou o que falhou depois da validação e da
// autorização.
public sealed class AuditoriaAcoesTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string IdDesativado = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string IdAtivo = "1c2d3e4f-5a6b-4c7d-8e9f-0a1b2c3d4e5f";
    private const string IdInvalido = "nao-e-um-id";

    private static readonly string TokenAdmin = TokenTeste.Gerar(AutorId, ["hub.admin", "hub.analista"], nomeCompleto: "Admin Teste");
    private static readonly string TokenAnalista = TokenTeste.Gerar(IdAtivo, ["hub.analista"]);

    // Cada ação com um pedido válido e um recusado antes do handler: 400 da validação ou, com o id que não é GUID, 404 da
    // rota.
    private static readonly Acao[] Acoes =
    [
        new("POST", "/api/v1/usuarios", new { nome = "Ana", sobrenome = "Teste", email = "ana@exemplo.com", perfil = "Analista" },
            "/api/v1/usuarios", new { nome = "", sobrenome = "Teste", email = "ana@exemplo.com", perfil = "Analista" }, 400),
        new("PUT", $"/api/v1/usuarios/{IdAtivo}", new { nome = "Ana", sobrenome = "Teste", email = "ana@exemplo.com" },
            $"/api/v1/usuarios/{IdAtivo}", new { nome = "Ana", sobrenome = "Teste", email = "ana" }, 400),
        new("PUT", $"/api/v1/usuarios/{IdAtivo}/perfil", new { perfil = "Administrador" },
            $"/api/v1/usuarios/{IdAtivo}/perfil", new { perfil = "SemPerfil" }, 400),
        new("POST", $"/api/v1/usuarios/{IdAtivo}/desativacoes", null, $"/api/v1/usuarios/{IdInvalido}/desativacoes", null, 404),
        new("POST", $"/api/v1/usuarios/{IdDesativado}/reativacoes", null, $"/api/v1/usuarios/{IdInvalido}/reativacoes", null, 404),
        new("POST", $"/api/v1/usuarios/{IdAtivo}/senhas-temporarias", null, $"/api/v1/usuarios/{IdInvalido}/senhas-temporarias", null, 404),
        new("DELETE", $"/api/v1/usuarios/{IdAtivo}", null, $"/api/v1/usuarios/{IdInvalido}", null, 404),
    ];

    [Fact]
    public async Task DeveResponder204SemChamarOKeycloakNemGravar_QuandoAAcaoNaoMudarNada()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(
            new UsuarioFalso(IdDesativado, "Ana", "Teste", "ana.teste@exemplo.com", [KeycloakFalso.PapelAnalista], Ativo: false),
            new UsuarioFalso(IdAtivo, "Bruno", "Souza", "bruno@exemplo.com", [KeycloakFalso.PapelAnalista]));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultados = new List<string>
        {
            await StatusAsync(host, "POST", $"/api/v1/usuarios/{IdDesativado}/desativacoes", null, TokenAdmin),
            await StatusAsync(host, "POST", $"/api/v1/usuarios/{IdAtivo}/reativacoes", null, TokenAdmin),
            await StatusAsync(host, "PUT", $"/api/v1/usuarios/{IdAtivo}/perfil", new { perfil = "Analista" }, TokenAdmin),
            // O Keycloak guarda o e-mail em minúsculas: mudar só a caixa não é edição.
            await StatusAsync(host, "PUT", $"/api/v1/usuarios/{IdAtivo}", new { nome = "Bruno", sobrenome = "Souza", email = "Bruno@Exemplo.com" }, TokenAdmin),
        };

        resultados.ShouldBe(
        [
            $"POST /api/v1/usuarios/{IdDesativado}/desativacoes: 204",
            $"POST /api/v1/usuarios/{IdAtivo}/reativacoes: 204",
            $"PUT /api/v1/usuarios/{IdAtivo}/perfil: 204",
            $"PUT /api/v1/usuarios/{IdAtivo}: 204",
        ]);
        keycloak.Escritas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveNaoGravar_QuandoAValidacaoOuAAutorizacaoRecusar()
    {
        using var keycloak = new KeycloakFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultados = new List<string>();
        foreach (var acao in Acoes)
        {
            resultados.Add(await StatusAsync(host, acao.Metodo, acao.UrlInvalida, acao.CorpoInvalido, TokenAdmin));
            resultados.Add(await StatusAsync(host, acao.Metodo, acao.Url, acao.Corpo, token: null));
            resultados.Add(await StatusAsync(host, acao.Metodo, acao.Url, acao.Corpo, TokenAnalista));
        }

        resultados.ShouldBe(Acoes.SelectMany(acao => new[]
        {
            $"{acao.Metodo} {acao.UrlInvalida}: {acao.StatusInvalido}",
            $"{acao.Metodo} {acao.Url}: 401",
            $"{acao.Metodo} {acao.Url}: 403",
        }));
        keycloak.Chamadas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBeEmpty();
    }

    private static async Task<string> StatusAsync(IAlbaHost host, string metodo, string url, object? corpo, string? token)
    {
        var resultado = await host.Scenario(cenario =>
        {
            if (corpo is null)
                cenario.Post.Url(url);
            else
                cenario.Post.Json(corpo).ToUrl(url);
            cenario.ConfigureHttpContext(contexto => contexto.Request.Method = metodo);
            if (token is not null)
                cenario.WithBearerToken(token);
            cenario.IgnoreStatusCode();
        });

        return $"{metodo} {url}: {resultado.Context.Response.StatusCode}";
    }

    private sealed record Acao(string Metodo, string Url, object? Corpo, string UrlInvalida, object? CorpoInvalido, int StatusInvalido);
}
