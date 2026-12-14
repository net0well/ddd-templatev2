using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using Alba;
using IntegrationHub.Api.Status;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using Microsoft.AspNetCore.Hosting;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class StatusTests(AppTeste app, Infraestrutura infraestrutura) : IClassFixture<AppTeste>
{
    private const string Url = "/api/v1/status";
    private const string SenhaErrada = "senha-errada-que-nao-pode-vazar";
    private const string PrefixoDosConectores = "IntegrationHub.Connectors.";

    private static readonly Assembly AssemblyDaApi = typeof(InformacoesAplicacao).Assembly;

    [Fact]
    public async Task DeveAtenderNaVersao1_QuandoChamarApiV1Status()
    {
        var naVersao1 = await ChamarAsync(app.Host, Url, ["hub.analista"], 200);
        await ChamarAsync(app.Host, "/api/status", ["hub.analista"], 404);

        naVersao1.Context.Response.Headers["api-supported-versions"].ToString().ShouldBe("1.0");
    }

    [Fact]
    public async Task DeveResponderOStatus_QuandoUmHubAnalistaChamar()
    {
        var resultado = await ChamarAsync(app.Host, Url, ["hub.analista"], 200);

        var status = await resultado.ReadAsJsonAsync<JsonElement>();
        status.EnumerateObject().Select(propriedade => propriedade.Name)
            .ShouldBe(["aplicacao", "ambiente", "versao", "dataDaVersao", "dependencias", "conectores"]);
        status.GetProperty("aplicacao").GetString().ShouldBe("IntegrationHub");
        status.GetProperty("ambiente").GetString().ShouldBe("Development");
        status.GetProperty("versao").GetString().ShouldNotBeNullOrWhiteSpace();
        status.GetProperty("dataDaVersao").GetString().ShouldNotBeNullOrWhiteSpace();
        Dependencias(status).ShouldBe([("PostgreSQL", "Conectado"), ("RabbitMQ", "Conectado"), ("Keycloak", "Conectado")]);
        status.GetProperty("dependencias").EnumerateArray()
            .ShouldAllBe(dependencia => dependencia.GetProperty("tempoDeRespostaEmMs").GetInt64() >= 0);
    }

    [Fact]
    public async Task DeveMarcarErroSemMensagem_QuandoUmaDependenciaFalhar()
    {
        var connectionString = new UriBuilder(infraestrutura.ConnectionStringDoRabbitMq) { Password = SenhaErrada }.Uri.ToString();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, builder =>
            builder.UseSetting("ConnectionStrings:rabbitmq", connectionString));

        var resultado = await ChamarAsync(host, Url, ["hub.analista"], 200);

        var corpo = await resultado.ReadAsTextAsync();
        var status = JsonDocument.Parse(corpo).RootElement;
        Dependencias(status).ShouldBe([("PostgreSQL", "Conectado"), ("RabbitMQ", "Erro"), ("Keycloak", "Conectado")]);
        status.GetProperty("dependencias").EnumerateArray()
            .ShouldAllBe(dependencia => dependencia.EnumerateObject().Count() == 3);
        corpo.ShouldNotContain(SenhaErrada);
        corpo.ShouldNotContain(connectionString);
        corpo.ShouldNotContain("ACCESS_REFUSED");
        corpo.ShouldNotContain("Exception");
    }

    [Fact]
    public async Task DeveResponder403_QuandoOTokenNaoTiverPapel()
    {
        var resultado = await ChamarAsync(app.Host, Url, [], 403);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.acesso_negado");
    }

    [Fact]
    public async Task DeveTrazerVersaoComCommitEDataDoBuild_QuandoLerOStatus()
    {
        var resultado = await ChamarAsync(app.Host, Url, ["hub.analista"], 200);

        var status = await resultado.ReadAsJsonAsync<JsonElement>();
        var versaoDoAssembly = AssemblyDaApi.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var dataDoBuild = AssemblyDaApi.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(metadado => metadado.Key == InformacoesAplicacao.ChaveDaDataDaVersao).Value!;
        var dataDaVersao = status.GetProperty("dataDaVersao").GetString()!;
        status.GetProperty("versao").GetString().ShouldBe(versaoDoAssembly);
        versaoDoAssembly.ShouldMatch(@"\+[0-9a-f]{40}$");
        dataDaVersao.ShouldEndWith("+00:00");
        DateTimeOffset.Parse(dataDaVersao, CultureInfo.InvariantCulture)
            .ShouldBe(DateTimeOffset.Parse(dataDoBuild, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal));
    }

    [Fact]
    public async Task DeveListarOsConectoresInstalados_QuandoChamarOStatus()
    {
        var resultado = await ChamarAsync(app.Host, Url, ["hub.analista"], 200);

        var status = await resultado.ReadAsJsonAsync<JsonElement>();
        Conectores(status).ShouldBe(["Salesforce"]);
    }

    [Fact]
    public async Task DeveListarTodoConectorReferenciadoPelaApi_QuandoCompararComOCsproj()
    {
        var csproj = XDocument.Load(Path.Combine(PastaDaSolucao(), "src", "IntegrationHub.Api", "IntegrationHub.Api.csproj"));
        var referenciados = csproj.Descendants("ProjectReference")
            .Select(referencia => (referencia.Attribute("Include")?.Value ?? string.Empty).Replace('\\', '/'))
            .Where(caminho => caminho.Contains($"/Connectors/{PrefixoDosConectores}", StringComparison.Ordinal))
            .Select(caminho => Path.GetFileNameWithoutExtension(caminho)[PrefixoDosConectores.Length..])
            .Order(StringComparer.Ordinal)
            .ToList();

        var resultado = await ChamarAsync(app.Host, Url, ["hub.analista"], 200);

        var status = await resultado.ReadAsJsonAsync<JsonElement>();
        referenciados.ShouldNotBeEmpty();
        Conectores(status).ShouldBe(referenciados);
    }

    [Fact]
    public async Task DeveMontarOStatusSemChamarOSalesforce_QuandoChamarOStatus()
    {
        using var salesforce = WireMockServer.Start();
        salesforce.Given(Request.Create().UsingAnyMethod()).RespondWith(Response.Create().WithStatusCode(200));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Conectores:Salesforce:UrlDoDominio", salesforce.Url);
            builder.UseSetting("Conectores:Salesforce:ClientId", "client-de-teste");
            builder.UseSetting("Conectores:Salesforce:ClientSecret", "segredo-de-teste");
        });

        var resultado = await ChamarAsync(host, Url, ["hub.analista"], 200);

        var status = await resultado.ReadAsJsonAsync<JsonElement>();
        Conectores(status).ShouldBe(["Salesforce"]);
        salesforce.LogEntries.ShouldBeEmpty();
    }

    // Com o conector apontado para um Salesforce que responde, ele continua só em conectores, e o status não o chama.
    [Fact]
    public async Task DeveListarOSalesforceEmConectoresForaDasDependencias_QuandoOConectorEstiverLigado()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, Url, ["hub.analista"], 200);

        var status = await resultado.ReadAsJsonAsync<JsonElement>();
        Conectores(status).ShouldBe(["Salesforce"]);
        Dependencias(status).Select(dependencia => dependencia.Nome).ShouldBe(["PostgreSQL", "RabbitMQ", "Keycloak"]);
        salesforce.Chamadas().ShouldBeEmpty();
    }

    private static List<string> Conectores(JsonElement status) =>
        status.GetProperty("conectores").EnumerateArray().Select(conector => conector.GetString() ?? string.Empty).ToList();

    private static string PastaDaSolucao()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "IntegrationHub.slnx")))
            pasta = pasta.Parent;

        return pasta?.FullName ?? throw new InvalidOperationException("IntegrationHub.slnx não encontrado acima da pasta dos testes.");
    }

    private static List<(string Nome, string Situacao)> Dependencias(JsonElement status) =>
        status.GetProperty("dependencias").EnumerateArray()
            .Select(dependencia => (dependencia.GetProperty("nome").GetString()!, dependencia.GetProperty("situacao").GetString()!))
            .ToList();

    private static Task<IScenarioResult> ChamarAsync(IAlbaHost host, string url, string[] papeis, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenTeste.Gerar("admin.teste", papeis));
            cenario.StatusCodeShouldBe(status);
        });
}
