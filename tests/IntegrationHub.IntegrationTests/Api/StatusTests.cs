using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Alba;
using IntegrationHub.Api.Status;
using Microsoft.AspNetCore.Hosting;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class StatusTests(AppDeTeste app, Infraestrutura infraestrutura) : IClassFixture<AppDeTeste>
{
    private const string Url = "/api/v1/status";
    private const string SenhaErrada = "senha-errada-que-nao-pode-vazar";

    private static readonly Assembly AssemblyDaApi = typeof(InformacoesDaAplicacao).Assembly;

    [Fact]
    public async Task DeveAtenderNaVersao1_QuandoChamarApiV1Status()
    {
        var naVersao1 = await ChamarAsync(app.Host, Url, ["hub.admin"], 200);
        await ChamarAsync(app.Host, "/api/status", ["hub.admin"], 404);

        naVersao1.Context.Response.Headers["api-supported-versions"].ToString().ShouldBe("1.0");
    }

    [Fact]
    public async Task DeveResponderODiagnostico_QuandoUmHubAdminChamar()
    {
        var resultado = await ChamarAsync(app.Host, Url, ["hub.admin"], 200);

        var status = await resultado.ReadAsJsonAsync<JsonElement>();
        status.EnumerateObject().Select(propriedade => propriedade.Name)
            .ShouldBe(["aplicacao", "ambiente", "versao", "dataDaVersao", "dependencias"]);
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
        await using var host = await AppDeTeste.IniciarAsync(infraestrutura, builder =>
            builder.UseSetting("ConnectionStrings:rabbitmq", connectionString));

        var resultado = await ChamarAsync(host, Url, ["hub.admin"], 200);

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
    public async Task DeveResponder403_QuandoFaltarHubAdmin()
    {
        var resultado = await ChamarAsync(app.Host, Url, ["crm.leitura", "crm.atualizacao", "crm.sincronizacao", "crm.exportacao"], 403);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.acesso_negado");
    }

    [Fact]
    public async Task DeveTrazerVersaoComCommitEDataDoBuild_QuandoLerOStatus()
    {
        var resultado = await ChamarAsync(app.Host, Url, ["hub.admin"], 200);

        var status = await resultado.ReadAsJsonAsync<JsonElement>();
        var versaoDoAssembly = AssemblyDaApi.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var dataDoBuild = AssemblyDaApi.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(metadado => metadado.Key == InformacoesDaAplicacao.ChaveDaDataDaVersao).Value!;
        var dataDaVersao = status.GetProperty("dataDaVersao").GetString()!;
        status.GetProperty("versao").GetString().ShouldBe(versaoDoAssembly);
        versaoDoAssembly.ShouldMatch(@"\+[0-9a-f]{40}$");
        dataDaVersao.ShouldEndWith("+00:00");
        DateTimeOffset.Parse(dataDaVersao, CultureInfo.InvariantCulture)
            .ShouldBe(DateTimeOffset.Parse(dataDoBuild, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal));
    }

    private static List<(string Nome, string Situacao)> Dependencias(JsonElement status) =>
        status.GetProperty("dependencias").EnumerateArray()
            .Select(dependencia => (dependencia.GetProperty("nome").GetString()!, dependencia.GetProperty("situacao").GetString()!))
            .ToList();

    private static Task<IScenarioResult> ChamarAsync(IAlbaHost host, string url, string[] papeis, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenDeTeste.Gerar("admin.teste", papeis));
            cenario.StatusCodeShouldBe(status);
        });
}
