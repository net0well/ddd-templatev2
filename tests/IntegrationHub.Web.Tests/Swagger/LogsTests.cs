using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Web.Tests.Swagger;

public sealed class LogsTests(Infraestrutura infraestrutura)
{
    [Fact]
    public async Task DeveNaoLogarTokenNemCaminho_QuandoRepassarUmaChamada()
    {
        const string CaminhoComQuery = "/api/v1/contas?email=maria.silva%40exemplo.com.br&nome=Maria%20Silva";
        const string TokenDoNavegador = "token-falso-do-navegador";
        var logs = new LogsDeTeste();
        using var api = new ApiFalsa(200, """{"total":1}""");
        await using var host = await WebDeTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Api:UrlBase", api.Url);
            builder.ConfigureTestServices(servicos => servicos.AddSingleton<ILoggerProvider>(logs));
        });
        var sessao = SessaoDeTeste.Cookie(host, "admin.teste", SessaoDeTeste.SoHubAdmin);
        using var cliente = host.Server.CreateClient();
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, CaminhoComQuery);
        requisicao.Headers.Add(HeaderNames.Cookie, sessao);
        requisicao.Headers.Add("X-CSRF", "1");
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TokenDoNavegador);

        using var resposta = await cliente.SendAsync(requisicao, TestContext.Current.CancellationToken);

        // A chamada foi repassada: há o que o log poderia ter registrado.
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        api.Chamadas.ShouldHaveSingleItem().Headers!["Authorization"].ShouldBe(["Bearer " + SessaoDeTeste.AccessToken]);
        var visiveis = logs.Registros.Where(registro => registro.Nivel >= LogLevel.Information).Select(registro => registro.Texto).ToList();
        string[] proibidos =
        [
            SessaoDeTeste.AccessToken, SessaoDeTeste.RefreshToken, SessaoDeTeste.IdToken, TokenDoNavegador, sessao.Split('=', 2)[1],
            "/api/v1/contas?", "maria.silva", "Maria%20Silva", "Maria Silva",
        ];
        foreach (var proibido in proibidos)
            visiveis.ShouldAllBe(texto => !texto.Contains(proibido), $"Um log Information ou acima trouxe \"{proibido}\".");
    }
}
