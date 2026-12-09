using System.Text.Json;
using Alba;
using Microsoft.AspNetCore.Hosting;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class SwaggerTests(AppDeTeste app, Infraestrutura infraestrutura) : IClassFixture<AppDeTeste>
{
    private const string Documento = "/swagger/v1/swagger.json";
    private const string Tela = "/swagger/index.html";

    [Fact]
    public async Task DeveTerOResumoEBearer_QuandoOAmbienteForDevelopment()
    {
        var documento = await LerDocumentoAsync(app.Host);

        var bearer = documento.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Status(documento).GetProperty("summary").GetString().ShouldBe("Mostra a versão da aplicação e a situação das dependências");
        bearer.GetProperty("type").GetString().ShouldBe("http");
        bearer.GetProperty("scheme").GetString().ShouldBe("bearer");
        bearer.GetProperty("bearerFormat").GetString().ShouldBe("JWT");
        documento.GetProperty("security").EnumerateArray().SelectMany(requisito => requisito.EnumerateObject())
            .Select(esquema => esquema.Name).ShouldBe(["Bearer"]);
    }

    [Fact]
    public async Task DeveAbrirATelaSemLogin_QuandoOAmbienteForDevelopment()
    {
        var raiz = await ChamarAsync(app.Host, "/swagger", token: null);
        var tela = await ChamarAsync(app.Host, Tela, token: null);

        raiz.Status.ShouldBe(301);
        raiz.Location.ShouldBe("swagger/index.html");
        tela.Status.ShouldBe(200);
        tela.Corpo.ShouldContain("swagger-ui");
    }

    [Fact]
    public async Task DeveExigirLoginNoJsonESemTela_QuandoOAmbienteForStaging()
    {
        await using var homologacao = await AppDeTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Staging"));
        var token = TokenDeTeste.Gerar("usuario-1", ["hub.admin"]);
        var tokenSemPapel = TokenDeTeste.Gerar("usuario-2", ["crm.leitura"]);

        var documentoSemLogin = await ChamarAsync(homologacao, Documento, token: null);
        var documentoSemPapel = await ChamarAsync(homologacao, Documento, tokenSemPapel);
        var documentoComLogin = await ChamarAsync(homologacao, Documento, token);
        var raiz = await ChamarAsync(homologacao, "/swagger", token);
        var tela = await ChamarAsync(homologacao, Tela, token);

        documentoSemLogin.Status.ShouldBe(401);
        documentoSemPapel.Status.ShouldBe(403);
        documentoComLogin.Status.ShouldBe(200);
        documentoComLogin.Corpo.ShouldContain("/api/v1/status");
        raiz.Status.ShouldBe(404);
        tela.Status.ShouldBe(404);
    }

    [Fact]
    public async Task DeveResponder404_QuandoOAmbienteForProduction()
    {
        await using var producao = await AppDeTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Production"));
        var token = TokenDeTeste.Gerar("usuario-1", ["hub.admin"]);

        var respostas = new List<int>();
        foreach (var url in new[] { "/swagger", Tela, Documento })
            respostas.Add((await ChamarAsync(producao, url, token)).Status);

        respostas.ShouldBe([404, 404, 404]);
    }

    [Fact]
    public async Task DeveDeclararOsErrosComuns_QuandoLerOStatusNoDocumento()
    {
        var documento = await LerDocumentoAsync(app.Host);

        var respostas = Status(documento).GetProperty("responses");
        string[] erros = ["400", "401", "403", "404", "409", "422", "429", "500", "503"];
        respostas.EnumerateObject().Select(resposta => resposta.Name).Order().ShouldBe(["200", .. erros]);
        erros.Select(erro => respostas.GetProperty(erro).GetProperty("content").GetProperty("application/problem+json")
                .GetProperty("schema").GetProperty("$ref").GetString())
            .ShouldAllBe(esquema => esquema == "#/components/schemas/ProblemDetails");
    }

    private static JsonElement Status(JsonElement documento) =>
        documento.GetProperty("paths").GetProperty("/api/v1/status").GetProperty("get");

    private static async Task<JsonElement> LerDocumentoAsync(IAlbaHost host)
    {
        var (status, _, corpo) = await ChamarAsync(host, Documento, token: null);
        status.ShouldBe(200);
        return JsonDocument.Parse(corpo).RootElement;
    }

    private static async Task<(int Status, string? Location, string Corpo)> ChamarAsync(IAlbaHost host, string url, string? token)
    {
        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            if (token is not null)
                cenario.WithBearerToken(token);
            cenario.IgnoreStatusCode();
        });

        var resposta = resultado.Context.Response;
        return (resposta.StatusCode, resposta.Headers.Location.ToString(), await resultado.ReadAsTextAsync());
    }
}
