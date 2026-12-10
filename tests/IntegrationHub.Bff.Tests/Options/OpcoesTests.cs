using Alba;
using IntegrationHub.Bff.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Bff.Tests.Options;

public sealed class OpcoesTests(Infraestrutura infraestrutura)
{
    private const string KeycloakComHttps = "https://keycloak.exemplo.com/realms/integrationhub";
    private const string KeycloakComHttp = "http://keycloak.exemplo.com/realms/integrationhub";
    private const string ApiComHttps = "https://api.exemplo.com";
    private const string ApiComHttp = "http://api.exemplo.com";

    [Fact]
    public async Task DeveFalharNaSubida_QuandoUmLinkDeObservabilidadeForInvalido()
    {
        var semNome = await FalhaNaSubidaAsync(("Observabilidade:Links:1:Url", "https://grafana.exemplo.com"));
        var relativa = await FalhaNaSubidaAsync(("Observabilidade:Links:1:Nome", "Grafana"), ("Observabilidade:Links:1:Url", "/grafana"));
        var ftp = await FalhaNaSubidaAsync(("Observabilidade:Links:1:Nome", "Grafana"), ("Observabilidade:Links:1:Url", "ftp://grafana.exemplo.com"));
        await using var http = await IniciarAsync(("Observabilidade:Links:1:Nome", "Grafana"), ("Observabilidade:Links:1:Url", "http://grafana.exemplo.com"));

        semNome.ShouldContain("Observabilidade:Links:1:Nome");
        relativa.ShouldContain("Observabilidade:Links:1:Url");
        ftp.ShouldContain("Observabilidade:Links:1:Url");
        Opcoes<ObservabilidadeOptions>(http).Links.Select(link => (link.Nome, link.Url))
            .ShouldBe([("Painel do Aspire", "https://localhost:17044"), ("Grafana", "http://grafana.exemplo.com")]);
    }

    [Fact]
    public async Task DeveFalharNaSubida_QuandoOIntervaloEstiverForaDosLimites()
    {
        var abaixo = await FalhaNaSubidaAsync(("Status:IntervaloDeAtualizacao", "00:00:04"));
        var acima = await FalhaNaSubidaAsync(("Status:IntervaloDeAtualizacao", "00:10:01"));
        await using var minimo = await IniciarAsync(("Status:IntervaloDeAtualizacao", "00:00:05"));
        await using var maximo = await IniciarAsync(("Status:IntervaloDeAtualizacao", "00:10:00"));
        await using var padrao = await IniciarAsync();

        abaixo.ShouldContain("Status:IntervaloDeAtualizacao");
        acima.ShouldContain("Status:IntervaloDeAtualizacao");
        Opcoes<StatusOptions>(minimo).IntervaloDeAtualizacao.ShouldBe(TimeSpan.FromSeconds(5));
        Opcoes<StatusOptions>(maximo).IntervaloDeAtualizacao.ShouldBe(TimeSpan.FromMinutes(10));
        Opcoes<StatusOptions>(padrao).IntervaloDeAtualizacao.ShouldBe(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task DeveTerOPainelDoAspire_QuandoForDevelopment()
    {
        await using var desenvolvimento = await BffTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Development"));
        await using var producao = await IniciarAsync("Production", ("Autenticacao:Authority", KeycloakComHttps), ("Api:UrlBase", ApiComHttps));

        var linksDoDesenvolvimento = Opcoes<ObservabilidadeOptions>(desenvolvimento).Links;
        var linksDaProducao = Opcoes<ObservabilidadeOptions>(producao).Links;

        linksDoDesenvolvimento.Select(link => (link.Nome, link.Url)).ShouldBe([("Painel do Aspire", "https://localhost:17044")]);
        linksDaProducao.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveFalharNaSubida_QuandoFaltarAAutenticacaoOuAUrlDaApi()
    {
        var autenticacao = await FalhaNaSubidaAsync(("Autenticacao:Authority", ""), ("Autenticacao:ClientId", ""), ("Autenticacao:ClientSecret", ""));
        var semUrlDaApi = await FalhaNaSubidaAsync(("Api:UrlBase", ""));
        var urlDaApiRelativa = await FalhaNaSubidaAsync(("Api:UrlBase", "/api"));

        autenticacao.ShouldContain("Autenticacao:Authority");
        autenticacao.ShouldContain("Autenticacao:ClientId");
        autenticacao.ShouldContain("Autenticacao:ClientSecret");
        semUrlDaApi.ShouldContain("Api:UrlBase");
        urlDaApiRelativa.ShouldContain("Api:UrlBase");
    }

    [Fact]
    public async Task DeveExigirHttps_QuandoNaoForDevelopment()
    {
        var apiComHttp = await FalhaNaSubidaAsync("Production", ("Autenticacao:Authority", KeycloakComHttps), ("Api:UrlBase", ApiComHttp));
        var keycloakComHttp = await FalhaNaSubidaAsync("Production", ("Autenticacao:Authority", KeycloakComHttp), ("Api:UrlBase", ApiComHttps));
        await using var producaoComHttps = await IniciarAsync("Production", ("Autenticacao:Authority", KeycloakComHttps), ("Api:UrlBase", ApiComHttps));
        await using var desenvolvimentoComHttp = await IniciarAsync("Development", ("Autenticacao:Authority", KeycloakComHttp), ("Api:UrlBase", ApiComHttp));

        apiComHttp.ShouldContain("Api:UrlBase deve usar https fora do Development.");
        apiComHttp.ShouldNotContain("Autenticacao:Authority");
        keycloakComHttp.ShouldContain("Autenticacao:Authority deve usar https fora do Development.");
        keycloakComHttp.ShouldNotContain("Api:UrlBase");
        (Opcoes<AutenticacaoOptions>(producaoComHttps).Authority, Opcoes<ApiOptions>(producaoComHttps).UrlBase).ShouldBe((KeycloakComHttps, ApiComHttps));
        (Opcoes<AutenticacaoOptions>(desenvolvimentoComHttp).Authority, Opcoes<ApiOptions>(desenvolvimentoComHttp).UrlBase).ShouldBe((KeycloakComHttp, ApiComHttp));
    }

    [Fact]
    public async Task DeveUsarSoAVersaoV1_QuandoNaoConfigurarAsVersoesDoSwagger()
    {
        await using var padrao = await IniciarAsync();
        await using var configurado = await IniciarAsync(("Swagger:Versoes:0", "v1"), ("Swagger:Versoes:1", "v2"));

        var versoesPadrao = Opcoes<SwaggerOptions>(padrao).Versoes;
        var versoesConfiguradas = Opcoes<SwaggerOptions>(configurado).Versoes;

        versoesPadrao.ShouldBe(["v1"]);
        versoesConfiguradas.ShouldBe(["v1", "v2"]);
    }

    [Fact]
    public async Task DeveFalharNaSubida_QuandoAUrlDoServidorDeDesenvolvimentoForInvalidaOuForaDoDevelopment()
    {
        var naProducao = await FalhaNaSubidaAsync("Production", ("Autenticacao:Authority", KeycloakComHttps), ("Api:UrlBase", ApiComHttps),
            ("Spa:UrlDesenvolvimento", "http://localhost:4200"));
        var relativa = await FalhaNaSubidaAsync("Development", ("Spa:UrlDesenvolvimento", "/app"));
        var ftp = await FalhaNaSubidaAsync("Development", ("Spa:UrlDesenvolvimento", "ftp://localhost:4200"));
        await using var desenvolvimento = await IniciarAsync("Development", ("Spa:UrlDesenvolvimento", "http://localhost:4200"));
        await using var producaoSemUrl = await IniciarAsync("Production", ("Autenticacao:Authority", KeycloakComHttps), ("Api:UrlBase", ApiComHttps));

        naProducao.ShouldContain("Spa:UrlDesenvolvimento só é aceita no Development.");
        relativa.ShouldContain("Spa:UrlDesenvolvimento deve ser uma URL absoluta http ou https.");
        ftp.ShouldContain("Spa:UrlDesenvolvimento deve ser uma URL absoluta http ou https.");
        Opcoes<SpaOptions>(desenvolvimento).UrlDesenvolvimento.ShouldBe("http://localhost:4200");
        Opcoes<SpaOptions>(producaoSemUrl).UrlDesenvolvimento.ShouldBeNull();
    }

    private Task<IAlbaHost> IniciarAsync(params (string Chave, string Valor)[] configuracao) =>
        BffTeste.IniciarAsync(infraestrutura, builder =>
        {
            foreach (var (chave, valor) in configuracao)
                builder.UseSetting(chave, valor);
        });

    private Task<IAlbaHost> IniciarAsync(string ambiente, params (string Chave, string Valor)[] configuracao) =>
        BffTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseEnvironment(ambiente);
            foreach (var (chave, valor) in configuracao)
                builder.UseSetting(chave, valor);
        });

    private async Task<string> FalhaNaSubidaAsync(params (string Chave, string Valor)[] configuracao)
    {
        var falha = await Should.ThrowAsync<OptionsValidationException>(() => IniciarAsync(configuracao));

        return falha.Message;
    }

    private async Task<string> FalhaNaSubidaAsync(string ambiente, params (string Chave, string Valor)[] configuracao)
    {
        var falha = await Should.ThrowAsync<OptionsValidationException>(() => IniciarAsync(ambiente, configuracao));

        return falha.Message;
    }

    private static TOpcoes Opcoes<TOpcoes>(IAlbaHost host) where TOpcoes : class =>
        host.Services.GetRequiredService<IOptions<TOpcoes>>().Value;
}
