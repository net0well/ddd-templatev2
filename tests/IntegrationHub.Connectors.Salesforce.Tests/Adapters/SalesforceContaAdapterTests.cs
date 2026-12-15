using System.Text.Json;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Contas;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Connectors.Salesforce.Tests.Adapters;

public sealed class SalesforceContaAdapterTests
{
    private const string IdConta = "001gL00002ICAD7QAP";
    private const string Caminho = $"sobjects/Account/{IdConta}";

    // Só os campos preenchidos vão no corpo, com o nome exato da API; os outros não mudam no Salesforce.
    [Fact]
    public async Task DeveEnviarUmPatchSoComOsCamposPreenchidos_QuandoAtualizarAConta()
    {
        using var salesforce = SalesforceRespondendo(204);
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var resultado = await escopo.ServiceProvider.GetRequiredService<ICrmContaPort>().AtualizarAsync(
            IdConta, new CamposContaDto("Conta Teste 01 Ltda", null, "https://conta-teste.example.com", null), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.Atualizado);
        var chamada = salesforce.ChamadasApi().ShouldHaveSingleItem();
        chamada.Method.ShouldBe("PATCH");
        chamada.Path.ShouldBe(SalesforceFalso.CaminhoDaApi + Caminho);
        var corpo = chamada.Body.ShouldNotBeNull();
        Propriedades(corpo).ShouldBe([("Name", "Conta Teste 01 Ltda"), ("Website", "https://conta-teste.example.com")]);
        corpo.ShouldNotContain("null");
    }

    [Fact]
    public async Task DeveEnviarOsQuatroCamposComONomeDaApi_QuandoTodosVieremPreenchidos()
    {
        using var salesforce = SalesforceRespondendo(204);
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        await escopo.ServiceProvider.GetRequiredService<ICrmContaPort>().AtualizarAsync(
            IdConta, new CamposContaDto("Conta Teste 01 Ltda", "+55 11 5555-0100", "https://conta-teste.example.com", "Technology"),
            TestContext.Current.CancellationToken);

        Propriedades(salesforce.ChamadasApi().ShouldHaveSingleItem().Body.ShouldNotBeNull()).ShouldBe(
        [
            ("Name", "Conta Teste 01 Ltda"),
            ("Phone", "+55 11 5555-0100"),
            ("Website", "https://conta-teste.example.com"),
            ("Industry", "Technology")
        ]);
    }

    // Conta na lixeira (gravação da Fase 0), que não existe ou id de outro objeto: 404, sem outra chamada.
    [Fact]
    public async Task DeveDevolverNaoEncontrado_QuandoOSalesforceResponder404()
    {
        using var salesforce = SalesforceRespondendo(404, new[] { new { errorCode = "ENTITY_IS_DELETED", message = "entity is deleted", fields = Array.Empty<string>() } });
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var resultado = await escopo.ServiceProvider.GetRequiredService<ICrmContaPort>().AtualizarAsync(
            IdConta, new CamposContaDto(null, "+55 11 5555-0100", null, null), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.NaoEncontrado);
        salesforce.ChamadasApi().ShouldHaveSingleItem().Method.ShouldBe("PATCH");
    }

    [Fact]
    public async Task DeveDevolverARecusa_QuandoOSalesforceResponder400()
    {
        using var salesforce = SalesforceRespondendo(400, new[]
        {
            new { message = "O setor precisa ser um valor da lista.", errorCode = "FIELD_CUSTOM_VALIDATION_EXCEPTION", fields = new[] { "Industry" } }
        });
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var resultado = await escopo.ServiceProvider.GetRequiredService<ICrmContaPort>().AtualizarAsync(
            IdConta, new CamposContaDto(null, null, null, "Setor Inventado"), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.Recusado("FIELD_CUSTOM_VALIDATION_EXCEPTION: O setor precisa ser um valor da lista."));
        salesforce.ChamadasApi().Count.ShouldBe(1);
    }

    private static SalesforceFalso SalesforceRespondendo(int status, object? corpo = null)
    {
        var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("PATCH", Caminho, status, corpo);

        return salesforce;
    }

    // Nome e texto de cada propriedade do JSON, na ordem em que vieram.
    private static List<(string Nome, string? Valor)> Propriedades(string json) =>
        JsonDocument.Parse(json).RootElement.EnumerateObject().Select(propriedade => (propriedade.Name, propriedade.Value.GetString())).ToList();
}
