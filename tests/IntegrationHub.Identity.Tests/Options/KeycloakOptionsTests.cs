using IntegrationHub.Identity.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Identity.Tests.Options;

public sealed class KeycloakOptionsTests
{
    private const string UrlComHttps = "https://keycloak.exemplo.com";
    private const string UrlComHttp = "http://keycloak.exemplo.com";

    [Fact]
    public async Task DeveRecusarSemClientSecret_QuandoValidarAsOpcoes()
    {
        var falha = await FalhaNaSubidaAsync(Environments.Development, ("UrlBase", UrlComHttp));

        falha.OptionsType.ShouldBe(typeof(KeycloakOptions));
        falha.Message.ShouldContain(nameof(KeycloakOptions.ClientSecret));
    }

    [Fact]
    public async Task DeveUsarOsPadroes_QuandoSoAsObrigatoriasEstiveremPreenchidas()
    {
        var opcoes = await OpcoesAsync(Environments.Development, ("UrlBase", UrlComHttp), ("ClientSecret", "segredo-de-teste"));

        opcoes.Realm.ShouldBe("integrationhub");
        opcoes.ClientId.ShouldBe("integrationhub-gestao-usuarios");
        opcoes.DuracaoDoToken.ShouldBe(TimeSpan.FromMinutes(4));
        opcoes.MaximoUsuarios.ShouldBe(1000);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/keycloak")]
    [InlineData("ftp://keycloak.exemplo.com")]
    public async Task DeveRecusarAUrlBase_QuandoFaltarOuNaoForHttpAbsoluta(string url)
    {
        var falha = await FalhaNaSubidaAsync(Environments.Development, ("UrlBase", url), ("ClientSecret", "segredo-de-teste"));

        falha.Message.ShouldContain(nameof(KeycloakOptions.UrlBase));
    }

    [Fact]
    public async Task DeveExigirHttps_QuandoNaoForDevelopment()
    {
        var producaoComHttp = await FalhaNaSubidaAsync(Environments.Production, ("UrlBase", UrlComHttp), ("ClientSecret", "segredo-de-teste"));
        var producaoComHttps = await OpcoesAsync(Environments.Production, ("UrlBase", UrlComHttps), ("ClientSecret", "segredo-de-teste"));
        var desenvolvimentoComHttp = await OpcoesAsync(Environments.Development, ("UrlBase", UrlComHttp), ("ClientSecret", "segredo-de-teste"));

        producaoComHttp.Message.ShouldContain("Identidade:Keycloak:UrlBase deve usar https fora do Development.");
        producaoComHttps.UrlBase.ShouldBe(UrlComHttps);
        desenvolvimentoComHttp.UrlBase.ShouldBe(UrlComHttp);
    }

    [Theory]
    [InlineData("00:00:59")]
    [InlineData("00:04:01")]
    public async Task DeveRecusarADuracaoDoToken_QuandoFicarForaDosLimites(string duracao)
    {
        var falha = await FalhaNaSubidaAsync(
            Environments.Development, ("UrlBase", UrlComHttp), ("ClientSecret", "segredo-de-teste"), ("DuracaoDoToken", duracao));

        falha.Message.ShouldContain(nameof(KeycloakOptions.DuracaoDoToken));
    }

    [Theory]
    [InlineData("00:01:00")]
    [InlineData("00:04:00")]
    public async Task DeveAceitarADuracaoDoToken_QuandoFicarNosLimites(string duracao)
    {
        var opcoes = await OpcoesAsync(
            Environments.Development, ("UrlBase", UrlComHttp), ("ClientSecret", "segredo-de-teste"), ("DuracaoDoToken", duracao));

        opcoes.DuracaoDoToken.ShouldBe(TimeSpan.Parse(duracao, null));
    }

    [Theory]
    [InlineData(99)]
    [InlineData(5001)]
    public async Task DeveRecusarOMaximoUsuarios_QuandoFicarForaDosLimites(int maximo)
    {
        var falha = await FalhaNaSubidaAsync(
            Environments.Development, ("UrlBase", UrlComHttp), ("ClientSecret", "segredo-de-teste"), ("MaximoUsuarios", $"{maximo}"));

        falha.Message.ShouldContain(nameof(KeycloakOptions.MaximoUsuarios));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(5000)]
    public async Task DeveAceitarOMaximoUsuarios_QuandoFicarNosLimites(int maximo)
    {
        var opcoes = await OpcoesAsync(
            Environments.Development, ("UrlBase", UrlComHttp), ("ClientSecret", "segredo-de-teste"), ("MaximoUsuarios", $"{maximo}"));

        opcoes.MaximoUsuarios.ShouldBe(maximo);
    }

    private static async Task<KeycloakOptions> OpcoesAsync(string ambiente, params (string Chave, string Valor)[] configuracao)
    {
        using var host = CriarHost(ambiente, configuracao);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var opcoes = host.Services.GetRequiredService<IOptions<KeycloakOptions>>().Value;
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
            configuracao.Select(item => KeyValuePair.Create<string, string?>($"{KeycloakOptions.Secao}:{item.Chave}", item.Valor)));
        builder.Services.AddKeycloakIdentity(builder.Configuration);

        return builder.Build();
    }
}
