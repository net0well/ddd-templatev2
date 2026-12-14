using IntegrationHub.Connectors.Salesforce.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Connectors.Salesforce.Tests.Options;

public sealed class SalesforceOptionsTests
{
    private const string UrlComHttps = "https://org-de-teste.my.salesforce.com";
    private const string UrlComHttp = "http://org-de-teste.my.salesforce.com";
    private const string ClientId = "client-id-de-teste";
    private const string ClientSecret = "segredo-de-teste";

    [Theory]
    [InlineData("UrlDoDominio")]
    [InlineData("ClientId")]
    [InlineData("ClientSecret")]
    public async Task DeveRecusarCitandoAChaveSemOValorDasOutras_QuandoFaltarUmaChaveObrigatoria(string chave)
    {
        var configuracao = Obrigatorias().Where(item => item.Chave != chave).ToArray();

        var falha = await FalhaNaSubidaAsync(Environments.Development, configuracao);

        falha.OptionsType.ShouldBe(typeof(SalesforceOptions));
        falha.Message.ShouldContain($"Conectores:Salesforce:{chave}");
        configuracao.ShouldAllBe(item => !falha.Message.Contains(item.Valor));
    }

    [Fact]
    public async Task DeveUsarOsPadroes_QuandoSoAsObrigatoriasEstiveremPreenchidas()
    {
        var opcoes = await OpcoesAsync(Environments.Development, Obrigatorias());

        opcoes.UrlDoDominio.ShouldBe(UrlComHttps);
        opcoes.ClientId.ShouldBe(ClientId);
        opcoes.ClientSecret.ShouldBe(ClientSecret);
        opcoes.VersaoApi.ShouldBe("v68.0");
        opcoes.DuracaoDoToken.ShouldBe(TimeSpan.FromMinutes(50));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/salesforce")]
    [InlineData("ftp://org-de-teste.my.salesforce.com")]
    public async Task DeveRecusarAUrlDoDominio_QuandoFaltarOuNaoForHttpAbsoluta(string url)
    {
        var falha = await FalhaNaSubidaAsync(
            Environments.Development, ("UrlDoDominio", url), ("ClientId", ClientId), ("ClientSecret", ClientSecret));

        falha.Message.ShouldContain("Conectores:Salesforce:UrlDoDominio");
    }

    [Fact]
    public async Task DeveExigirHttps_QuandoNaoForDevelopment()
    {
        var producaoComHttp = await FalhaNaSubidaAsync(
            Environments.Production, ("UrlDoDominio", UrlComHttp), ("ClientId", ClientId), ("ClientSecret", ClientSecret));
        var producaoComHttps = await OpcoesAsync(Environments.Production, Obrigatorias());
        var desenvolvimentoComHttp = await OpcoesAsync(
            Environments.Development, ("UrlDoDominio", UrlComHttp), ("ClientId", ClientId), ("ClientSecret", ClientSecret));

        producaoComHttp.Message.ShouldContain("Conectores:Salesforce:UrlDoDominio deve usar https fora do Development.");
        producaoComHttp.Message.ShouldNotContain("org-de-teste");
        producaoComHttps.UrlDoDominio.ShouldBe(UrlComHttps);
        desenvolvimentoComHttp.UrlDoDominio.ShouldBe(UrlComHttp);
    }

    [Theory]
    [InlineData("68.0")]
    [InlineData("v68")]
    [InlineData("V68.0")]
    [InlineData("v68.0.1")]
    public async Task DeveRecusarAVersaoApi_QuandoNaoSeguirOFormato(string versao)
    {
        var falha = await FalhaNaSubidaAsync(Environments.Development, [.. Obrigatorias(), ("VersaoApi", versao)]);

        falha.Message.ShouldContain("Conectores:Salesforce:VersaoApi");
    }

    [Theory]
    [InlineData("00:00:59")]
    [InlineData("23:00:01")]
    public async Task DeveRecusarADuracaoDoToken_QuandoFicarForaDosLimites(string duracao)
    {
        var falha = await FalhaNaSubidaAsync(Environments.Development, [.. Obrigatorias(), ("DuracaoDoToken", duracao)]);

        falha.Message.ShouldContain(nameof(SalesforceOptions.DuracaoDoToken));
    }

    [Theory]
    [InlineData("00:01:00")]
    [InlineData("23:00:00")]
    public async Task DeveAceitarADuracaoDoToken_QuandoFicarNosLimites(string duracao)
    {
        var opcoes = await OpcoesAsync(Environments.Development, [.. Obrigatorias(), ("DuracaoDoToken", duracao)]);

        opcoes.DuracaoDoToken.ShouldBe(TimeSpan.Parse(duracao, null));
    }

    private static (string Chave, string Valor)[] Obrigatorias() =>
        [("UrlDoDominio", UrlComHttps), ("ClientId", ClientId), ("ClientSecret", ClientSecret)];

    private static async Task<SalesforceOptions> OpcoesAsync(string ambiente, params (string Chave, string Valor)[] configuracao)
    {
        using var host = CriarHost(ambiente, configuracao);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var opcoes = host.Services.GetRequiredService<IOptions<SalesforceOptions>>().Value;
        await host.StopAsync(TestContext.Current.CancellationToken);

        return opcoes;
    }

    private static async Task<OptionsValidationException> FalhaNaSubidaAsync(string ambiente, params (string Chave, string Valor)[] configuracao)
    {
        using var host = CriarHost(ambiente, configuracao);

        return await Should.ThrowAsync<OptionsValidationException>(() => host.StartAsync(TestContext.Current.CancellationToken));
    }

    private static IHost CriarHost(string ambiente, (string Chave, string Valor)[] configuracao)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = ambiente });
        builder.Configuration.AddInMemoryCollection(
            configuracao.Select(item => KeyValuePair.Create<string, string?>($"{SalesforceOptions.Secao}:{item.Chave}", item.Valor)));
        builder.Services.AddSalesforceConnector(builder.Configuration);

        return builder.Build();
    }
}
