using Microsoft.AspNetCore.Hosting;
using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

// Keycloak falso da gestão de usuários: o token da conta de serviço e a Admin API do realm, com cada chamada guardada.
// Um por teste, para contar só as chamadas daquele teste.
public sealed class KeycloakFalso : IDisposable
{
    public const string CaminhoDoToken = "/realms/integrationhub/protocol/openid-connect/token";
    public const string CaminhoAdmin = "/admin/realms/integrationhub/";
    public const string PapelAdministrador = "hub.admin";
    public const string PapelAnalista = "hub.analista";

    private const string IdContaDeServico = "id-conta-de-servico";
    private const string IdClientAdministracao = "id-realm-management";

    private readonly WireMockServer _servidor = WireMockServer.Start();

    public KeycloakFalso()
    {
        _servidor.Given(Request.Create().WithPath(CaminhoDoToken).UsingPost())
            .RespondWith(Json(200, new { access_token = "token-da-conta-de-servico", token_type = "Bearer", expires_in = 300 }));
        // A conta de serviço e os papéis diretos dela, de onde sai o id do client realm-management. A busca pelo username
        // tem prioridade sobre a lista de usuários.
        _servidor.Given(Request.Create().WithPath($"{CaminhoAdmin}users").UsingGet()
                .WithParam("username", "service-account-integrationhub-gestao-usuarios").WithParam("exact", "true"))
            .AtPriority(-1)
            .RespondWith(Json(200, new[] { new { id = IdContaDeServico, username = "service-account-integrationhub-gestao-usuarios" } }));
        Responder("GET", $"users/{IdContaDeServico}/role-mappings", 200, new
        {
            realmMappings = Array.Empty<object>(),
            clientMappings = new Dictionary<string, object>
            {
                ["realm-management"] = new
                {
                    id = IdClientAdministracao,
                    client = "realm-management",
                    mappings = new[] { new { id = "id-manage-users", name = "manage-users" }, new { id = "id-view-realm", name = "view-realm" } }
                }
            }
        });
    }

    public string Url => _servidor.Url ?? throw new InvalidOperationException("O Keycloak falso não subiu.");

    // Aponta a gestão de usuários do host de teste para este Keycloak falso.
    public void Configurar(IWebHostBuilder builder) => builder.UseSetting("Identidade:Keycloak:UrlBase", Url);

    // A lista, os papéis e o detalhe de cada usuário, como o realm teria.
    public void Cadastrar(params UsuarioFalso[] usuarios)
    {
        ResponderLista(null, usuarios);
        ResponderPapeis(usuarios);
        foreach (var usuario in usuarios)
            ResponderUsuario(usuario);
    }

    // A lista de usuários; com busca, só o pedido com search=*busca* recebe a lista.
    public void ResponderLista(string? busca, params UsuarioFalso[] usuarios)
    {
        var requisicao = Request.Create().WithPath($"{CaminhoAdmin}users").UsingGet();
        if (busca is not null)
            requisicao = requisicao.WithParam("search", $"*{busca}*");

        _servidor.Given(requisicao).RespondWith(Json(200, usuarios.Select(usuario => usuario.Representacao()).ToArray()));
    }

    // Os dois papéis do hub (id e nome) e quem tem cada um, ativo ou não.
    public void ResponderPapeis(params UsuarioFalso[] usuarios)
    {
        foreach (var papel in new[] { PapelAdministrador, PapelAnalista })
        {
            Responder("GET", $"roles/{papel}", 200, new { id = $"id-{papel}", name = papel });
            Responder("GET", $"roles/{papel}/users", 200,
                usuarios.Where(usuario => usuario.Papeis.Contains(papel)).Select(usuario => usuario.Representacao()).ToArray());
        }
    }

    // O detalhe, os papéis diretos, do realm e dos clients, no formato do GET users/{id}/role-mappings, e os papéis
    // efetivos do realm-management (os diretos e os que vêm por grupo).
    public void ResponderUsuario(UsuarioFalso usuario)
    {
        Responder("GET", $"users/{usuario.Id}", 200, usuario.Representacao());
        var dosClients = new Dictionary<string, object>();
        if (usuario.PapeisRealmManagement is { Length: > 0 } papeisAdministracao)
            dosClients["realm-management"] = new
            {
                id = IdClientAdministracao,
                client = "realm-management",
                mappings = papeisAdministracao.Select(papel => new { id = $"id-{papel}", name = papel }).ToArray()
            };
        Responder("GET", $"users/{usuario.Id}/role-mappings", 200, new
        {
            realmMappings = usuario.Papeis.Select(papel => new { id = $"id-{papel}", name = papel }).ToArray(),
            clientMappings = dosClients
        });
        Responder("GET", $"users/{usuario.Id}/role-mappings/clients/{IdClientAdministracao}/composite", 200,
            (usuario.PapeisRealmManagement ?? []).Concat(usuario.PapeisRealmManagementPorGrupo ?? [])
                .Select(papel => new { id = $"id-{papel}", name = papel }).ToArray());
    }

    // A conta de serviço sem o realm-management nos papéis diretos (todos por grupo, por exemplo): o client não é achado.
    public void TirarOClientAdministracaoDaContaDeServico() =>
        _servidor.Given(Request.Create().WithPath($"{CaminhoAdmin}users/{IdContaDeServico}/role-mappings").UsingGet())
            .AtPriority(-1)
            .RespondWith(Json(200, new { realmMappings = Array.Empty<object>(), clientMappings = new Dictionary<string, object>() }));

    // Responde na Admin API ao método e ao caminho (relativo a /admin/realms/integrationhub/).
    public void Responder(string metodo, string caminho, int status, object? corpo = null, string? location = null)
    {
        var resposta = corpo is null ? Response.Create().WithStatusCode(status) : Json(status, corpo);
        if (location is not null)
            resposta = resposta.WithHeader("Location", location);

        _servidor.Given(Request.Create().WithPath(CaminhoAdmin + caminho).UsingMethod(metodo)).RespondWith(resposta);
    }

    // Avisa que a chamada chegou e só responde um pouco depois: quem chamou tem tempo de desistir com ela em andamento.
    public void ResponderDepoisDeAvisar(string metodo, string caminho, int status, Action aoChegar) =>
        _servidor.Given(Request.Create().WithPath(CaminhoAdmin + caminho).UsingMethod(metodo))
            .RespondWith(Response.Create().WithCallback(async _ =>
            {
                aoChegar();
                await Task.Delay(TimeSpan.FromMilliseconds(300));
                return new ResponseMessage { StatusCode = status };
            }));

    // Toda chamada à Admin API recebe o mesmo status (o token continua saindo).
    public void ResponderTudoNaAdminApi(int status) =>
        _servidor.Given(Request.Create().WithPath($"{CaminhoAdmin}*").UsingAnyMethod())
            .RespondWith(Response.Create().WithStatusCode(status));

    public List<IRequestMessage> Chamadas() =>
        _servidor.LogEntries.Select(entrada => entrada.RequestMessage).OfType<IRequestMessage>().ToList();

    public List<IRequestMessage> ChamadasAdmin() =>
        Chamadas().Where(chamada => chamada.Path.StartsWith(CaminhoAdmin, StringComparison.Ordinal)).ToList();

    // As chamadas que mudam algo no Keycloak, como "PUT users/{id}".
    public List<string> Escritas() =>
        ChamadasAdmin()
            .Where(chamada => chamada.Method != "GET")
            .Select(chamada => $"{chamada.Method} {chamada.Path[CaminhoAdmin.Length..]}")
            .ToList();

    public void Dispose() => _servidor.Dispose();

    private static IResponseBuilder Json(int status, object corpo) =>
        Response.Create().WithStatusCode(status).WithHeader("Content-Type", "application/json").WithBodyAsJson(corpo);
}
