using System.Text.Json;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Contatos;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Connectors.Salesforce.Tests.Adapters;

public sealed class SalesforceContatoAdapterTests
{
    private const string IdContato = "003gL00001MkfZHQAZ";

    // Só os campos preenchidos vão no corpo, com o nome exato da API; os outros não mudam no Salesforce.
    [Fact]
    public async Task DeveEnviarUmPatchSoComOsCamposPreenchidos_QuandoAtualizarOContato()
    {
        using var salesforce = SalesforceRespondendo(IdContato, 204);
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var resultado = await escopo.ServiceProvider.GetRequiredService<ICrmContatoPort>().AtualizarAsync(
            IdContato, new CamposContatoDto("contato.teste@example.com", null, "Comprador"), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.Atualizado);
        var chamada = salesforce.ChamadasApi().ShouldHaveSingleItem();
        chamada.Method.ShouldBe("PATCH");
        chamada.Path.ShouldBe($"{SalesforceFalso.CaminhoDaApi}sobjects/Contact/{IdContato}");
        var corpo = chamada.Body.ShouldNotBeNull();
        Propriedades(corpo).ShouldBe([("Email", "contato.teste@example.com"), ("Title", "Comprador")]);
        corpo.ShouldNotContain("null");
    }

    [Fact]
    public async Task DeveEnviarSoOTelefone_QuandoSoOTelefoneVierPreenchido()
    {
        using var salesforce = SalesforceRespondendo(IdContato, 204);
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        await escopo.ServiceProvider.GetRequiredService<ICrmContatoPort>().AtualizarAsync(
            IdContato, new CamposContatoDto(null, "+55 11 5555-0200", null), TestContext.Current.CancellationToken);

        Propriedades(salesforce.ChamadasApi().ShouldHaveSingleItem().Body.ShouldNotBeNull()).ShouldBe([("Phone", "+55 11 5555-0200")]);
    }

    // Gravação da org de dev: a mensagem repete o e-mail enviado, e o código vai junto para o detail do 422.
    [Fact]
    public async Task DeveDevolverARecusaComOCodigo_QuandoOSalesforceRecusarOEmail()
    {
        using var salesforce = SalesforceRespondendo(IdContato, 400, new[]
        {
            new { message = "Email: invalid email address: nao-e-um-email", errorCode = "INVALID_EMAIL_ADDRESS", fields = new[] { "Email" } }
        });
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var resultado = await escopo.ServiceProvider.GetRequiredService<ICrmContatoPort>().AtualizarAsync(
            IdContato, new CamposContatoDto("nao-e-um-email", null, null), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.Recusado("INVALID_EMAIL_ADDRESS: Email: invalid email address: nao-e-um-email"));
        salesforce.ChamadasApi().Count.ShouldBe(1);
    }

    // Gravação da org de dev: PATCH de contato com o id de uma conta responde 404 NOT_FOUND.
    [Fact]
    public async Task DeveDevolverNaoEncontrado_QuandoOIdForDeOutroObjeto()
    {
        const string idConta = "001gL00002ICAD8QAP";
        using var salesforce = SalesforceRespondendo(idConta, 404, new[] { new { errorCode = "NOT_FOUND", message = "The requested resource does not exist" } });
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var resultado = await escopo.ServiceProvider.GetRequiredService<ICrmContatoPort>().AtualizarAsync(
            idConta, new CamposContatoDto(null, null, "Comprador"), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.NaoEncontrado);
        salesforce.ChamadasApi().ShouldHaveSingleItem().Path.ShouldBe($"{SalesforceFalso.CaminhoDaApi}sobjects/Contact/{idConta}");
    }

    private static SalesforceFalso SalesforceRespondendo(string idCrm, int status, object? corpo = null)
    {
        var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("PATCH", $"sobjects/Contact/{idCrm}", status, corpo);

        return salesforce;
    }

    // Nome e texto de cada propriedade do JSON, na ordem em que vieram.
    private static List<(string Nome, string? Valor)> Propriedades(string json) =>
        JsonDocument.Parse(json).RootElement.EnumerateObject().Select(propriedade => (propriedade.Name, propriedade.Value.GetString())).ToList();
}
