using System.Text.Json;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Oportunidades;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Connectors.Salesforce.Tests.Adapters;

public sealed class SalesforceOportunidadeAdapterTests
{
    private const string IdOportunidade = "006gL00000aqXzFQAU";
    private const string Caminho = $"sobjects/Opportunity/{IdOportunidade}";

    // O valor vai como número e a data de fechamento como yyyy-MM-dd, como na gravação da org de dev.
    [Fact]
    public async Task DeveEnviarOValorComoNumeroEADataSemHora_QuandoAtualizarAOportunidade()
    {
        using var salesforce = SalesforceRespondendo(204);
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var resultado = await escopo.ServiceProvider.GetRequiredService<ICrmOportunidadePort>().AtualizarAsync(
            IdOportunidade, new CamposOportunidadeDto("Prospecting", 1500.5m, new DateOnly(2027, 1, 5)), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.Atualizado);
        var chamada = salesforce.ChamadasApi().ShouldHaveSingleItem();
        chamada.Method.ShouldBe("PATCH");
        chamada.Path.ShouldBe(SalesforceFalso.CaminhoDaApi + Caminho);
        Propriedades(chamada.Body.ShouldNotBeNull()).ShouldBe(
        [
            ("StageName", "\"Prospecting\""),
            ("Amount", "1500.5"),
            ("CloseDate", "\"2027-01-05\"")
        ]);
    }

    [Fact]
    public async Task DeveEnviarSoOsCamposPreenchidos_QuandoFaltarEtapaOuData()
    {
        using var salesforce = SalesforceRespondendo(204);
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();
        var crm = escopo.ServiceProvider.GetRequiredService<ICrmOportunidadePort>();

        await crm.AtualizarAsync(IdOportunidade, new CamposOportunidadeDto(null, 1500.5m, null), TestContext.Current.CancellationToken);
        await crm.AtualizarAsync(IdOportunidade, new CamposOportunidadeDto(null, null, new DateOnly(2027, 1, 5)), TestContext.Current.CancellationToken);

        var corpos = salesforce.ChamadasApi().Select(chamada => chamada.Body.ShouldNotBeNull()).ToList();
        corpos.Count.ShouldBe(2);
        Propriedades(corpos[0]).ShouldBe([("Amount", "1500.5")]);
        Propriedades(corpos[1]).ShouldBe([("CloseDate", "\"2027-01-05\"")]);
        corpos.ShouldAllBe(corpo => !corpo.Contains("null"));
    }

    [Fact]
    public async Task DeveDevolverARecusa_QuandoOSalesforceResponder400()
    {
        using var salesforce = SalesforceRespondendo(400, new[]
        {
            new { message = "A data de fechamento não pode ficar no passado.", errorCode = "FIELD_CUSTOM_VALIDATION_EXCEPTION", fields = Array.Empty<string>() }
        });
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var resultado = await escopo.ServiceProvider.GetRequiredService<ICrmOportunidadePort>().AtualizarAsync(
            IdOportunidade, new CamposOportunidadeDto(null, null, new DateOnly(2020, 1, 1)), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.Recusado("FIELD_CUSTOM_VALIDATION_EXCEPTION: A data de fechamento não pode ficar no passado."));
        salesforce.ChamadasApi().Count.ShouldBe(1);
    }

    [Fact]
    public async Task DeveDevolverNaoEncontrado_QuandoOSalesforceResponder404()
    {
        using var salesforce = SalesforceRespondendo(404, new[] { new { errorCode = "NOT_FOUND", message = "The requested resource does not exist" } });
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var resultado = await escopo.ServiceProvider.GetRequiredService<ICrmOportunidadePort>().AtualizarAsync(
            IdOportunidade, new CamposOportunidadeDto("Closed Won", null, null), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.NaoEncontrado);
        salesforce.ChamadasApi().Count.ShouldBe(1);
    }

    private static SalesforceFalso SalesforceRespondendo(int status, object? corpo = null)
    {
        var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("PATCH", Caminho, status, corpo);

        return salesforce;
    }

    // Nome e texto cru (JSON) de cada propriedade, na ordem em que vieram: "1500.5" é número, "\"2027-01-05\"" é texto.
    private static List<(string Nome, string Json)> Propriedades(string json) =>
        JsonDocument.Parse(json).RootElement.EnumerateObject().Select(propriedade => (propriedade.Name, propriedade.Value.GetRawText())).ToList();
}
