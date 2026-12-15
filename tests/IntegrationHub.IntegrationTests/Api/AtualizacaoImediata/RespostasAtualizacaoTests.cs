using System.Collections.Concurrent;
using System.Text.Json;
using Alba;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using IntegrationHub.IntegrationTests.Api.Usuarios;
using static IntegrationHub.IntegrationTests.Api.Salesforce.AtualizacoesSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.AtualizacaoImediata;

// O que a Api responde para cada resposta do Salesforce ao PATCH.
public sealed class RespostasAtualizacaoTests(Infraestrutura infraestrutura)
{
    // O Salesforce responde 404 com códigos diferentes para o registro que não existe, o que está na lixeira e o id de outro
    // objeto.
    [Fact]
    public async Task DeveResponder404ComOCodigoDoObjeto_QuandoORegistroNaoExistirEstiverNaLixeiraOuForDeOutroObjeto()
    {
        var respostas = new List<string>();
        foreach (var codigoDoSalesforce in new[] { "NOT_FOUND", "ENTITY_IS_DELETED", "INVALID_CROSS_REFERENCE_KEY" })
        {
            using var salesforce = new SalesforceFalso();
            foreach (var atualizacao in Todas)
                salesforce.Responder("PATCH", atualizacao.Caminho, 404, ConsultasSalesforceTeste.Erro(codigoDoSalesforce, "Registro de teste sem acesso."));
            await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

            foreach (var atualizacao in Todas)
            {
                var problema = await ProblemaAsync(host, atualizacao.Url, atualizacao.Corpo, 404);
                respostas.Add($"{codigoDoSalesforce} {atualizacao.Objeto}: " +
                    $"{problema.GetProperty("codigo").GetString()}|{problema.GetProperty("detail").GetString()}");
            }
        }

        respostas.ShouldBe(new[] { "NOT_FOUND", "ENTITY_IS_DELETED", "INVALID_CROSS_REFERENCE_KEY" }.SelectMany(codigoDoSalesforce =>
            Todas.Select(atualizacao =>
                $"{codigoDoSalesforce} {atualizacao.Objeto}: {atualizacao.CodigoNaoEncontrado}|{atualizacao.MensagemNaoEncontrado}")));
    }

    [Fact]
    public async Task DeveResponder422RecusadoPeloCrmComCadaErro_QuandoOSalesforceRecusarAAlteracao()
    {
        using var salesforce = new SalesforceFalso();
        object[] erros =
        [
            new { message = "A etapa não aceita este valor de teste.", errorCode = "FIELD_CUSTOM_VALIDATION_EXCEPTION", fields = Array.Empty<string>() },
            new { message = "Campo obrigatório de teste ausente.", errorCode = "REQUIRED_FIELD_MISSING", fields = new[] { "Name" } },
        ];
        foreach (var atualizacao in Todas)
            salesforce.Responder("PATCH", atualizacao.Caminho, 400, erros);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var respostas = new List<string>();
        foreach (var atualizacao in Todas)
        {
            var problema = await ProblemaAsync(host, atualizacao.Url, atualizacao.Corpo, 422);
            respostas.Add($"{atualizacao.Objeto}: {problema.GetProperty("title").GetString()}|{problema.GetProperty("codigo").GetString()}|" +
                $"{problema.GetProperty("detail").GetString()}");
        }

        respostas.ShouldBe(Todas.Select(atualizacao => $"{atualizacao.Objeto}: Recusado pelo CRM|comum.rejeitado_pelo_crm|" +
            "FIELD_CUSTOM_VALIDATION_EXCEPTION: A etapa não aceita este valor de teste.; REQUIRED_FIELD_MISSING: Campo obrigatório de teste ausente."));
    }

    // O Salesforce aceita os mesmos valores de novo com 204: repetir o PATCH é seguro.
    [Fact]
    public async Task DeveResponder204DeNovoComOsMesmosValores_QuandoRepetirOMesmoPatch()
    {
        using var salesforce = new SalesforceFalso();
        ResponderAtualizado(salesforce);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var status = new List<string>();
        foreach (var atualizacao in Todas)
        {
            status.Add($"{atualizacao.Objeto}: {(await AtualizarAsync(host, atualizacao.Url, atualizacao.Corpo)).Context.Response.StatusCode}");
            status.Add($"{atualizacao.Objeto}: {(await AtualizarAsync(host, atualizacao.Url, atualizacao.Corpo)).Context.Response.StatusCode}");
        }

        status.ShouldBe(Todas.SelectMany(atualizacao => Enumerable.Repeat($"{atualizacao.Objeto}: 204", 2)));
        salesforce.ChamadasApi().Select(chamada => $"{chamada.Method} {chamada.Path} {CorpoJson(chamada.Body)}").ShouldBe(Todas.SelectMany(atualizacao =>
            Enumerable.Repeat($"PATCH {SalesforceFalso.CaminhoDaApi}{atualizacao.Caminho} {atualizacao.CorpoNoSalesforce}", 2)));
    }

    // A tentativa tem 10 s: o Salesforce que demora 11 s não responde a tempo, e o PATCH não é repetido. Cada chamada é
    // contada quando chega ao Salesforce, antes da espera.
    [Fact]
    public async Task DeveResponder503EGravarFalha_QuandoOPatchPassarDoTempoLimite()
    {
        using var salesforce = new SalesforceFalso();
        var chegadas = new ConcurrentQueue<string>();
        foreach (var atualizacao in Todas)
            salesforce.ResponderDepoisDeAvisar("PATCH", atualizacao.Caminho, 204, TimeSpan.FromSeconds(11), () => chegadas.Enqueue(atualizacao.Objeto));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var respostas = new List<string>();
        foreach (var atualizacao in Todas)
        {
            var problema = await ProblemaAsync(host, atualizacao.Url, atualizacao.Corpo, 503);
            respostas.Add($"{atualizacao.Objeto}: {problema.GetProperty("codigo").GetString()}");
        }

        respostas.ShouldBe(Todas.Select(atualizacao => $"{atualizacao.Objeto}: comum.salesforce_indisponivel"));
        chegadas.ShouldBe(Todas.Select(atualizacao => atualizacao.Objeto));
        (await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).Select(linha => string.Join('|', linha.Split('|')[..3]))
            .ShouldBe(Todas.Select(atualizacao => $"Atualizar|{atualizacao.Objeto}|Falha"));
    }

    private static async Task<JsonElement> ProblemaAsync(IAlbaHost host, string url, object corpo, int status)
    {
        var resultado = await AtualizarAsync(host, url, corpo);
        resultado.Context.Response.StatusCode.ShouldBe(status);

        return await resultado.ReadAsJsonAsync<JsonElement>();
    }

    private static Task<IScenarioResult> AtualizarAsync(IAlbaHost host, string url, object corpo) =>
        host.Scenario(cenario =>
        {
            cenario.Post.Json(corpo).ToUrl(url);
            cenario.ConfigureHttpContext(contexto => contexto.Request.Method = "PATCH");
            cenario.WithBearerToken(TokenAdmin());
            cenario.IgnoreStatusCode();
        });
}
