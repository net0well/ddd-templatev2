using System.Text.Json;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class RealmTests
{
    [Fact]
    public async Task DeveTerHubAdminSoNoAdminTeste_QuandoLerORealm()
    {
        var caminho = Path.Combine(PastaDaSolucao(), "src", "IntegrationHub.AppHost", "Realms", "integrationhub-realm.json");

        using var realm = JsonDocument.Parse(await File.ReadAllTextAsync(caminho, TestContext.Current.CancellationToken));

        var hubAdmin = realm.RootElement.GetProperty("roles").GetProperty("realm").EnumerateArray()
            .Where(papel => papel.GetProperty("name").GetString() == "hub.admin")
            .ShouldHaveSingleItem();
        hubAdmin.GetProperty("description").GetString().ShouldNotBeNullOrWhiteSpace();
        PapeisDoUsuario(realm, "admin.teste").ShouldContain("hub.admin");
        PapeisDoUsuario(realm, "consulta.teste").ShouldNotContain("hub.admin");
    }

    private static List<string?> PapeisDoUsuario(JsonDocument realm, string usuario) =>
        realm.RootElement.GetProperty("users").EnumerateArray()
            .Single(u => u.GetProperty("username").GetString() == usuario)
            .GetProperty("realmRoles").EnumerateArray()
            .Select(papel => papel.GetString())
            .ToList();

    private static string PastaDaSolucao()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "IntegrationHub.slnx")))
            pasta = pasta.Parent;

        return pasta?.FullName ?? throw new InvalidOperationException("IntegrationHub.slnx não encontrado acima da pasta dos testes.");
    }
}
