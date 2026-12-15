using IntegrationHub.Connectors.Salesforce.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

public sealed class ConfiguracaoSalesforceTests(Infraestrutura infraestrutura)
{
    // Os valores que o AppTeste põe nas três chaves obrigatórias.
    private static readonly string[] ValoresDoAppTeste = ["https://salesforce.teste", "client-id-de-teste", "segredo-de-teste"];

    // A falha da subida vai para o log: a mensagem diz a chave que falta e não traz o valor de nenhuma.
    [Fact]
    public async Task DeveNaoSubirEDizerAChaveSemOValor_QuandoFaltarUmaChaveDoSalesforce()
    {
        var falhas = new Dictionary<string, OptionsValidationException>();
        foreach (var chave in new[] { "UrlDoDominio", "ClientId", "ClientSecret" })
            falhas[chave] = await Should.ThrowAsync<OptionsValidationException>(() =>
                AppTeste.IniciarAsync(infraestrutura, builder => builder.UseSetting($"Conectores:Salesforce:{chave}", ""), aplicarMigrations: false));

        falhas.Keys.ShouldBe(["UrlDoDominio", "ClientId", "ClientSecret"]);
        foreach (var (chave, falha) in falhas)
        {
            falha.OptionsType.ShouldBe(typeof(SalesforceOptions));
            falha.Message.ShouldContain($"Informe Conectores:Salesforce:{chave}.");
            ValoresDoAppTeste.ShouldAllBe(valor => !falha.Message.Contains(valor));
        }
    }
}
