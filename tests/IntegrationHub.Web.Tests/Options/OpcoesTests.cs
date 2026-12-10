using Alba;
using IntegrationHub.Web.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Web.Tests.Options;

public sealed class OpcoesTests(Infraestrutura infraestrutura)
{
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
        await using var desenvolvimento = await WebDeTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Development"));
        await using var producao = await WebDeTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Production"));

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
    public async Task DeveUsarSoAVersaoV1_QuandoNaoConfigurarAsVersoesDoSwagger()
    {
        await using var padrao = await IniciarAsync();
        await using var configurado = await IniciarAsync(("Swagger:Versoes:0", "v1"), ("Swagger:Versoes:1", "v2"));

        var versoesPadrao = Opcoes<SwaggerOptions>(padrao).Versoes;
        var versoesConfiguradas = Opcoes<SwaggerOptions>(configurado).Versoes;

        versoesPadrao.ShouldBe(["v1"]);
        versoesConfiguradas.ShouldBe(["v1", "v2"]);
    }

    private Task<IAlbaHost> IniciarAsync(params (string Chave, string Valor)[] configuracao) =>
        WebDeTeste.IniciarAsync(infraestrutura, builder =>
        {
            foreach (var (chave, valor) in configuracao)
                builder.UseSetting(chave, valor);
        });

    private async Task<string> FalhaNaSubidaAsync(params (string Chave, string Valor)[] configuracao)
    {
        var falha = await Should.ThrowAsync<OptionsValidationException>(() => IniciarAsync(configuracao));

        return falha.Message;
    }

    private static TOpcoes Opcoes<TOpcoes>(IAlbaHost host) where TOpcoes : class =>
        host.Services.GetRequiredService<IOptions<TOpcoes>>().Value;
}
