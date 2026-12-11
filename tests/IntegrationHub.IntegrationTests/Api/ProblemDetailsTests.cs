using System.Text.Json;
using Alba;
using IntegrationHub.IntegrationTests.Api.Exemplos;
using Microsoft.AspNetCore.Hosting;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class ProblemDetailsTests(AppTeste app, Infraestrutura infraestrutura) : IClassFixture<AppTeste>
{
    private const string TraceIdW3C = "^00-[0-9a-f]{32}-[0-9a-f]{16}-[0-9a-f]{2}$";

    [Fact]
    public async Task DeveResponder404ComOCodigo_QuandoLancarNotFoundException()
    {
        var problema = await ProblemaAsync(app.Host, "/teste/erros/NaoEncontrado", 404);

        problema.GetProperty("status").GetInt32().ShouldBe(404);
        problema.GetProperty("codigo").GetString().ShouldBe("exemplos.exemplo_nao_encontrado");
        problema.GetProperty("title").GetString().ShouldBe("Recurso não encontrado");
        problema.GetProperty("detail").GetString().ShouldBe("Exemplo 001Xx000003DGb2AAG não encontrado.");
        problema.GetProperty("traceId").GetString().ShouldNotBeNull().ShouldMatch(TraceIdW3C);
    }

    [Fact]
    public async Task DeveResponder409ComOCodigo_QuandoLancarConflictException()
    {
        var problema = await ProblemaAsync(app.Host, "/teste/erros/Conflito", 409);

        problema.GetProperty("codigo").GetString().ShouldBe("exemplos.exemplo_em_andamento");
        problema.GetProperty("title").GetString().ShouldBe("Conflito");
        problema.GetProperty("detail").GetString().ShouldBe("Já existe um exemplo em andamento.");
    }

    [Fact]
    public async Task DeveResponder422ComOCodigoDaRegra_QuandoLancarBusinessRuleViolationException()
    {
        var problema = await ProblemaAsync(app.Host, "/teste/erros/RegraDeNegocio", 422);

        problema.GetProperty("codigo").GetString().ShouldBe(RegraExemplo.Codigo);
        problema.GetProperty("title").GetString().ShouldBe("Regra de negócio violada");
        problema.GetProperty("detail").GetString().ShouldBe(RegraExemplo.Mensagem);
    }

    [Fact]
    public async Task DeveResponder422RejeitadoPeloCrm_QuandoLancarRejeitadoPeloCrmException()
    {
        var problema = await ProblemaAsync(app.Host, "/teste/erros/RejeitadoPeloCrm", 422);

        problema.GetProperty("codigo").GetString().ShouldBe("comum.rejeitado_pelo_crm");
        problema.GetProperty("title").GetString().ShouldBe("Recusado pelo CRM");
        problema.GetProperty("detail").GetString().ShouldBe("FIELD_CUSTOM_VALIDATION_EXCEPTION: O telefone deve ter DDD.");
    }

    [Fact]
    public async Task DeveResponder409Concorrencia_QuandoLancarDbUpdateConcurrencyException()
    {
        var problema = await ProblemaAsync(app.Host, "/teste/erros/Concorrencia", 409);

        problema.GetProperty("codigo").GetString().ShouldBe("comum.concorrencia");
        problema.GetProperty("title").GetString().ShouldBe("Conflito");
    }

    [Fact]
    public async Task DeveResponder503_QuandoOSistemaExternoFalhar()
    {
        var falhaHttp = await ProblemaAsync(app.Host, "/teste/erros/FalhaHttp", 503);
        var execucaoRecusada = await ProblemaAsync(app.Host, "/teste/erros/ExecucaoRecusada", 503);

        foreach (var problema in new[] { falhaHttp, execucaoRecusada })
        {
            problema.GetProperty("codigo").GetString().ShouldBe("comum.sistema_externo_indisponivel");
            problema.GetProperty("title").GetString().ShouldBe("Sistema externo indisponível");
            problema.GetProperty("detail").GetString().ShouldBe("Não foi possível consultar o CRM no momento.");
        }
    }

    [Fact]
    public async Task DeveResponder503ComOCodigoEOTextoDoSistema_QuandoOSistemaEstiverIndisponivel()
    {
        var problema = await ProblemaAsync(app.Host, "/teste/erros/SistemaIndisponivel", 503);

        problema.GetProperty("status").GetInt32().ShouldBe(503);
        problema.GetProperty("codigo").GetString().ShouldBe(LancarErroHandler.CodigoSistemaIndisponivel);
        problema.GetProperty("title").GetString().ShouldBe("Sistema externo indisponível");
        problema.GetProperty("detail").GetString().ShouldBe(LancarErroHandler.MensagemSistemaIndisponivel);
        problema.GetProperty("traceId").GetString().ShouldNotBeNull().ShouldMatch(TraceIdW3C);
    }

    [Fact]
    public async Task DeveResponder500SemDetalhe_QuandoOutraExcecaoEscaparForaDoDev()
    {
        await using var producao = await AppTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Production"));

        var resultado = await producao.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/erros/Inesperado");
            cenario.WithBearerToken(TokenTeste.Gerar("usuario-1", []));
            cenario.StatusCodeShouldBe(500);
        });

        var corpo = await resultado.ReadAsTextAsync();
        var problema = JsonDocument.Parse(corpo).RootElement;
        problema.GetProperty("codigo").GetString().ShouldBe("comum.erro_interno");
        problema.GetProperty("title").GetString().ShouldBe("Erro interno");
        problema.TryGetProperty("detail", out _).ShouldBeFalse();
        problema.GetProperty("traceId").GetString().ShouldNotBeNull().ShouldMatch(TraceIdW3C);
        corpo.ShouldNotContain("segredo-do-banco");
        corpo.ShouldNotContain(nameof(InvalidOperationException));
        corpo.ShouldNotContain(nameof(LancarErroHandler));
    }

    [Fact]
    public async Task DeveOmitirAMensagemInterna_QuandoOCorpoNaoPuderSerLidoForaDoDev()
    {
        await using var producao = await AppTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Production"));
        string[] corposIlegiveis = ["{\"registros\":[{\"idCrm\":123}]}", "{\"registros\":\"x\"}"];

        foreach (var corpoIlegivel in corposIlegiveis)
        {
            var resultado = await producao.Scenario(cenario =>
            {
                cenario.Post.Url("/teste/validacao");
                cenario.WithBearerToken(TokenTeste.Gerar("usuario-1", []));
                cenario.ConfigureHttpContext(contexto =>
                {
                    contexto.Request.ContentType = "application/json";
                    contexto.Request.Body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(corpoIlegivel));
                });
                cenario.StatusCodeShouldBe(400);
            });

            var corpo = await resultado.ReadAsTextAsync();
            var problema = JsonDocument.Parse(corpo).RootElement;
            problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
            problema.GetProperty("title").GetString().ShouldBe("Dados inválidos");
            problema.GetProperty("errors").EnumerateObject()
                .SelectMany(campo => campo.Value.EnumerateArray().Select(mensagem => mensagem.GetString()))
                .ShouldAllBe(mensagem => mensagem == "Valor ausente ou em formato inválido.");
            corpo.ShouldNotContain("IntegrationHub.");
            corpo.ShouldNotContain("System.");
            corpo.ShouldNotContain("Path:");
            corpo.ShouldNotContain("is required");
        }
    }

    [Fact]
    public async Task DeveResponderRequisicaoInvalida_QuandoOMetodoOuOFormatoNaoForemAceitos()
    {
        var metodoNaoPermitido = await app.Host.Scenario(cenario =>
        {
            cenario.Post.Url("/teste/sem-politica");
            cenario.WithBearerToken(TokenTeste.Gerar("usuario-1", []));
            cenario.StatusCodeShouldBe(405);
        });
        var formatoNaoAceito = await app.Host.Scenario(cenario =>
        {
            cenario.Post.Text("registros").ToUrl("/teste/validacao");
            cenario.WithBearerToken(TokenTeste.Gerar("usuario-1", []));
            cenario.StatusCodeShouldBe(415);
        });

        foreach (var resultado in new[] { metodoNaoPermitido, formatoNaoAceito })
        {
            var problema = await resultado.ReadAsJsonAsync<JsonElement>();
            problema.GetProperty("codigo").GetString().ShouldBe("comum.requisicao_invalida");
            problema.GetProperty("title").GetString().ShouldBe("Requisição inválida");
            problema.GetProperty("traceId").GetString().ShouldNotBeNull().ShouldMatch(TraceIdW3C);
        }
    }

    [Fact]
    public async Task DeveResponder404NaoEncontrado_QuandoARotaNaoExistir()
    {
        var problema = await ProblemaAsync(app.Host, "/teste/rota-que-nao-existe", 404);

        problema.GetProperty("codigo").GetString().ShouldBe("comum.nao_encontrado");
        problema.GetProperty("title").GetString().ShouldBe("Recurso não encontrado");
        problema.GetProperty("traceId").GetString().ShouldNotBeNull().ShouldMatch(TraceIdW3C);
    }

    private static async Task<JsonElement> ProblemaAsync(IAlbaHost host, string url, int status)
    {
        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenTeste.Gerar("usuario-1", []));
            cenario.StatusCodeShouldBe(status);
            cenario.ContentTypeShouldBe("application/problem+json");
        });

        return await resultado.ReadAsJsonAsync<JsonElement>();
    }
}
