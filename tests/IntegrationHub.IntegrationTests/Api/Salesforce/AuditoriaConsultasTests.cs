using System.Text.Json;
using Alba;
using IntegrationHub.IntegrationTests.Api.Usuarios;
using Microsoft.AspNetCore.Hosting;
using static IntegrationHub.IntegrationTests.Api.Salesforce.ConsultasSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

// Toda consulta que chega ao Salesforce grava a operação e o resultado; o que a Api recusa antes não grava.
public sealed class AuditoriaConsultasTests(Infraestrutura infraestrutura)
{
    [Fact]
    public async Task DeveGravarConsultarComSucesso_QuandoUmaConsultaResponder200()
    {
        using var salesforce = new SalesforceFalso();
        ResponderComRegistros(salesforce);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        foreach (var consulta in Todas)
            await ChamarAsync(host, consulta.Url, 200);
        // A lista vazia também é uma consulta com sucesso.
        using var vazio = new SalesforceFalso();
        vazio.ResponderConsulta(".", 200, Registros());
        await using var hostVazio = await AppTeste.IniciarAsync(infraestrutura, vazio.Configurar);
        await ChamarAsync(hostVazio, "/api/v1/leads", 200);

        (await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).ShouldBe(
            Todas.Select(consulta => $"Consultar|{consulta.Objeto}|Sucesso|{AutorId}|{AutorNome}|{consulta.AlvoId}|||||{TraceId}"));
        (await RegistrosAuditoriaTeste.LinhasComObjetoAsync(hostVazio)).ShouldBe([$"Consultar|Lead|Sucesso|{AutorId}|{AutorNome}||||||{TraceId}"]);
    }

    // 404 nas rotas com {idCrm}; 503 quando o Salesforce avisa que a cota acabou; 500 quando ele recusa a consulta.
    [Fact]
    public async Task DeveGravarFalha_QuandoUmaConsultaTerminarEm404503Ou500()
    {
        var esperadas = new List<string>();
        var gravadas = new List<string>();
        var falhas = new (int Status, object Corpo, int StatusDaApi)[]
        {
            (200, Registros(), 404),
            (403, Erro("REQUEST_LIMIT_EXCEEDED", "TotalRequests Limit exceeded."), 503),
            (400, Erro("INVALID_FIELD", "No such column 'Name' on entity 'Lead'."), 500),
        };
        foreach (var (status, corpo, statusDaApi) in falhas)
        {
            using var salesforce = new SalesforceFalso();
            ResponderATodas(salesforce, status, corpo);
            await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

            // A lista não responde 404: zero registros é uma lista vazia.
            foreach (var consulta in Todas.Where(consulta => statusDaApi != 404 || consulta.AlvoId is not null))
            {
                await ChamarAsync(host, consulta.Url, statusDaApi);
                esperadas.Add($"{statusDaApi}: Consultar|{consulta.Objeto}|Falha|{AutorId}|{AutorNome}|{consulta.AlvoId}|||||{TraceId}");
            }

            gravadas.AddRange((await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).Select(linha => $"{statusDaApi}: {linha}"));
        }

        gravadas.ShouldBe(esperadas);
    }

    [Fact]
    public async Task DeveNaoGravar_QuandoAConsultaForRecusadaCom400401403Ou429()
    {
        using var salesforce = new SalesforceFalso();
        ResponderComRegistros(salesforce);
        // Uma consulta por minuto: o 400 gasta a vez de cada usuário, e a consulta seguinte dele recebe 429.
        await using var host = await AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            salesforce.Configurar(builder);
            builder.UseSetting("Seguranca:RateLimit:Salesforce:Limite", "1");
        });

        var resultados = new List<string>();
        for (var indice = 0; indice < Todas.Length; indice++)
        {
            var consulta = Todas[indice];
            var usuario = $"usuario-{indice}";
            resultados.Add($"{await StatusAsync(host, consulta.UrlInvalida, TokenAnalista(usuario))}");
            resultados.Add($"{await StatusAsync(host, consulta.Url, token: null)}");
            resultados.Add($"{await StatusAsync(host, consulta.Url, TokenTeste.Gerar(usuario, []))}");
            resultados.Add($"{await StatusAsync(host, consulta.Url, TokenAnalista(usuario))}");
        }

        resultados.ShouldBe(Todas.SelectMany(_ => new[] { "400", "401", "403", "429" }));
        salesforce.Chamadas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveNaoGuardarFiltrosPaginacaoSoqlNemValores_QuandoGravarAConsulta()
    {
        using var salesforce = new SalesforceFalso();
        ResponderComRegistros(salesforce);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        await ChamarAsync(host, "/api/v1/leads?nome=Lara%20Filtro&status=Status%20Filtrado&pagina=7&tamanhoPagina=13", 200);
        foreach (var consulta in Todas.Skip(1))
            await ChamarAsync(host, consulta.Url, 200);

        // Campos alterados vazios e alvo sem nome nem e-mail: só o idCrm, quando a rota tem um.
        (await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).ShouldBe(
            Todas.Select(consulta => $"Consultar|{consulta.Objeto}|Sucesso|{AutorId}|{AutorNome}|{consulta.AlvoId}|||||{TraceId}"));
        var texto = await RegistrosAuditoriaTeste.TextoDeTodasAsColunasAsync(host);
        string[] proibidos =
        [
            "Lara Filtro", "Status Filtrado", "SELECT", "LIMIT", "OFFSET", "Lara Teste", "Empresa Teste A", "lara.teste@example.com",
            "5555-0300", "Open - Not Contacted", "Caso Teste 06 - Pedido de treinamento", "Escalated"
        ];
        proibidos.Where(texto.Contains).ShouldBeEmpty();
    }

    private static Task<IScenarioResult> ChamarAsync(IAlbaHost host, string url, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenAnalista());
            cenario.WithRequestHeader("traceparent", Traceparent);
            cenario.StatusCodeShouldBe(status);
        });

    private static async Task<int> StatusAsync(IAlbaHost host, string url, string? token)
    {
        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            if (token is not null)
                cenario.WithBearerToken(token);
            cenario.IgnoreStatusCode();
        });
        // Toda recusa sai como ProblemDetails com o código.
        (await resultado.ReadAsJsonAsync<JsonElement>()).GetProperty("codigo").GetString().ShouldNotBeNullOrWhiteSpace();

        return resultado.Context.Response.StatusCode;
    }
}
