using System.Text.Json;
using Alba;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using IntegrationHub.IntegrationTests.Api.Usuarios;
using Microsoft.AspNetCore.Hosting;
using static IntegrationHub.IntegrationTests.Api.Salesforce.AtualizacoesSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.AtualizacaoImediata;

// Todo PATCH que chega ao Salesforce grava a ação e o resultado; o que a Api recusa antes não grava.
public sealed class AuditoriaAtualizacaoTests(Infraestrutura infraestrutura)
{
    [Fact]
    public async Task DeveGravarSucessoComAutorObjetoAlvoCamposETraceId_QuandoOPatchResponder204()
    {
        using var salesforce = new SalesforceFalso();
        ResponderAtualizado(salesforce);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var antes = TimeProvider.System.GetUtcNow();
        foreach (var atualizacao in Todas)
            (await AtualizarAsync(host, atualizacao.Url, atualizacao.Corpo, TokenAdmin())).Context.Response.StatusCode.ShouldBe(204);
        var depois = TimeProvider.System.GetUtcNow();

        (await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).ShouldBe(Todas.Select(atualizacao =>
            $"Atualizar|{atualizacao.Objeto}|Sucesso|{AutorId}|{AutorNome}|{atualizacao.IdCrm}|||{atualizacao.Campos}||{ConsultasSalesforceTeste.TraceId}"));
        var quandos = await RegistrosAuditoriaTeste.QuandosAsync(host);
        quandos.Count.ShouldBe(Todas.Length);
        quandos.ShouldAllBe(quando => quando.Offset == TimeSpan.Zero && quando >= antes && quando <= depois);
    }

    // 404 do registro que não existe; 422 da recusa do Salesforce; 503 quando ele está fora; 500 quando ele nega o acesso.
    [Fact]
    public async Task DeveGravarFalhaEResponderOMesmoErro_QuandoOPatchTerminarEm404422503Ou500()
    {
        var falhas = new (int Status, object? Corpo, int StatusDaApi, string Codigo)[]
        {
            (404, ConsultasSalesforceTeste.Erro("ENTITY_IS_DELETED", "entity is deleted"), 404, ""),
            (400, ConsultasSalesforceTeste.Erro("FIELD_CUSTOM_VALIDATION_EXCEPTION", "Recusa de teste."), 422, "comum.rejeitado_pelo_crm"),
            (503, null, 503, "comum.salesforce_indisponivel"),
            (403, ConsultasSalesforceTeste.Erro("INSUFFICIENT_ACCESS_OR_READONLY", "Acesso de teste negado."), 500, "comum.erro_interno"),
        };
        var esperadas = new List<string>();
        var obtidas = new List<string>();
        foreach (var (status, corpo, statusDaApi, codigo) in falhas)
        {
            using var salesforce = new SalesforceFalso();
            foreach (var atualizacao in Todas)
                salesforce.Responder("PATCH", atualizacao.Caminho, status, corpo);
            await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

            foreach (var atualizacao in Todas)
            {
                var resultado = await AtualizarAsync(host, atualizacao.Url, atualizacao.Corpo, TokenAdmin());
                var problema = await resultado.ReadAsJsonAsync<JsonElement>();
                obtidas.Add($"{atualizacao.Objeto}: {resultado.Context.Response.StatusCode} {problema.GetProperty("codigo").GetString()}");
                esperadas.Add($"{atualizacao.Objeto}: {statusDaApi} {(statusDaApi == 404 ? atualizacao.CodigoNaoEncontrado : codigo)}");
            }

            obtidas.AddRange((await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).Select(linha => $"{statusDaApi}: {linha}"));
            esperadas.AddRange(Todas.Select(atualizacao =>
                $"{statusDaApi}: Atualizar|{atualizacao.Objeto}|Falha|{AutorId}|{AutorNome}|{atualizacao.IdCrm}|||{atualizacao.Campos}||{ConsultasSalesforceTeste.TraceId}"));
        }

        obtidas.ShouldBe(esperadas);
    }

    [Fact]
    public async Task DeveNaoGravar_QuandoOPatchForRecusadoCom400401403Ou429()
    {
        using var salesforce = new SalesforceFalso();
        ResponderAtualizado(salesforce);
        // Uma chamada por minuto: o 400 gasta a vez de cada usuário, e o PATCH seguinte dele recebe 429.
        await using var host = await AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            salesforce.Configurar(builder);
            builder.UseSetting("Seguranca:RateLimit:Salesforce:Limite", "1");
        });

        var resultados = new List<string>();
        for (var indice = 0; indice < Todas.Length; indice++)
        {
            var atualizacao = Todas[indice];
            var usuario = $"usuario-{indice}";
            resultados.Add(await StatusAsync(host, atualizacao.Url, new { }, TokenAdmin(usuario)));
            resultados.Add(await StatusAsync(host, atualizacao.Url, atualizacao.Corpo, token: null));
            resultados.Add(await StatusAsync(host, atualizacao.Url, atualizacao.Corpo, TokenTeste.Gerar(usuario, ["hub.analista"])));
            resultados.Add(await StatusAsync(host, atualizacao.Url, atualizacao.Corpo, TokenAdmin(usuario)));
        }

        resultados.ShouldBe(Todas.SelectMany(_ => new[] { "400", "401", "403", "429" }));
        salesforce.Chamadas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveGravarOsNomesDosCamposEnviadosSemOsValores_QuandoAtualizarCadaObjeto()
    {
        using var salesforce = new SalesforceFalso();
        ResponderAtualizado(salesforce);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);
        var envios = new (string Url, object Corpo, string Campos)[]
        {
            ($"/api/v1/contas/{IdConta}",
                new { nome = "Conta Valor Secreto", telefone = "+55 11 5555-0999", site = "https://valor-secreto.example.com", setor = "Setor Secreto" },
                "nome,telefone,site,setor"),
            ($"/api/v1/contas/{IdConta}", new { setor = "Setor Secreto" }, "setor"),
            ($"/api/v1/contatos/{IdContato}", new { email = "valor.secreto@example.com", telefone = "+55 11 5555-0888", cargo = "Cargo Secreto" },
                "email,telefone,cargo"),
            ($"/api/v1/contatos/{IdContato}", new { cargo = "Cargo Secreto" }, "cargo"),
            ($"/api/v1/oportunidades/{IdOportunidade}", new { etapa = "Etapa Secreta", valor = 98765.43m, dataFechamento = "2031-07-19" },
                "etapa,valor,dataFechamento"),
            ($"/api/v1/oportunidades/{IdOportunidade}", new { dataFechamento = "2031-07-19" }, "dataFechamento"),
        };

        foreach (var (url, corpo, _) in envios)
            (await AtualizarAsync(host, url, corpo, TokenAdmin())).Context.Response.StatusCode.ShouldBe(204);

        (await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).Select(linha => linha.Split('|')[8])
            .ShouldBe(envios.Select(envio => envio.Campos));
        var texto = await RegistrosAuditoriaTeste.TextoDeTodasAsColunasAsync(host);
        string[] valores =
        [
            "Conta Valor Secreto", "5555-0999", "valor-secreto.example.com", "Setor Secreto", "valor.secreto@example.com", "5555-0888",
            "Cargo Secreto", "Etapa Secreta", "98765", "2031"
        ];
        valores.Where(texto.Contains).ShouldBeEmpty();
    }

    // Sem detecção de conflito: cada PATCH vai ao Salesforce e grava o próprio registro.
    [Fact]
    public async Task DeveResponder204EGravarDoisRegistros_QuandoDoisPatchDoMesmoRegistroChegaremJuntos()
    {
        using var salesforce = new SalesforceFalso();
        // A resposta demora um pouco, para os dois PATCH ficarem no Salesforce ao mesmo tempo.
        salesforce.Responder("PATCH", $"sobjects/Contact/{IdContato}", 204, espera: TimeSpan.FromMilliseconds(500));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultados = await Task.WhenAll(
            AtualizarAsync(host, $"/api/v1/contatos/{IdContato}", new { cargo = "Comprador" }, TokenAdmin()),
            AtualizarAsync(host, $"/api/v1/contatos/{IdContato}", new { cargo = "Gerente de Compras" }, TokenAdmin()));

        resultados.Select(resultado => resultado.Context.Response.StatusCode).ShouldBe([204, 204]);
        salesforce.ChamadasApi().Select(chamada => CorpoJson(chamada.Body))
            .ShouldBe(["""{"Title":"Comprador"}""", """{"Title":"Gerente de Compras"}"""], ignoreOrder: true);
        (await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).ShouldBe(Enumerable.Repeat(
            $"Atualizar|Contato|Sucesso|{AutorId}|{AutorNome}|{IdContato}|||cargo||{ConsultasSalesforceTeste.TraceId}", 2));
    }

    // O hub não lê o registro antes: os mesmos valores vão ao Salesforce, que responde 204, e o registro sai com Sucesso.
    [Fact]
    public async Task DeveEnviarEGravarSucesso_QuandoOPatchTrouxerOsValoresQueORegistroJaTem()
    {
        using var salesforce = new SalesforceFalso();
        ResponderAtualizado(salesforce);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        foreach (var atualizacao in Todas)
            (await AtualizarAsync(host, atualizacao.Url, atualizacao.Corpo, TokenAdmin())).Context.Response.StatusCode.ShouldBe(204);

        salesforce.ChamadasApi().Select(chamada => $"{chamada.Method} {chamada.Path} {CorpoJson(chamada.Body)}").ShouldBe(Todas.Select(atualizacao =>
            $"PATCH {SalesforceFalso.CaminhoDaApi}{atualizacao.Caminho} {atualizacao.CorpoNoSalesforce}"));
        (await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).Select(linha => string.Join('|', linha.Split('|')[..3]))
            .ShouldBe(Todas.Select(atualizacao => $"Atualizar|{atualizacao.Objeto}|Sucesso"));
    }

    private static Task<IScenarioResult> AtualizarAsync(IAlbaHost host, string url, object corpo, string? token) =>
        host.Scenario(cenario =>
        {
            cenario.Post.Json(corpo).ToUrl(url);
            cenario.ConfigureHttpContext(contexto => contexto.Request.Method = "PATCH");
            if (token is not null)
                cenario.WithBearerToken(token);
            cenario.WithRequestHeader("traceparent", ConsultasSalesforceTeste.Traceparent);
            cenario.IgnoreStatusCode();
        });

    private static async Task<string> StatusAsync(IAlbaHost host, string url, object corpo, string? token)
    {
        var resultado = await AtualizarAsync(host, url, corpo, token);
        // Toda recusa sai como ProblemDetails com o código.
        (await resultado.ReadAsJsonAsync<JsonElement>()).GetProperty("codigo").GetString().ShouldNotBeNullOrWhiteSpace();

        return resultado.Context.Response.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
