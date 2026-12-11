using IntegrationHub.Application.Common.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Application.Tests.Common.Options;

public sealed class OptionsTests
{
    [Fact]
    public void DeveLerOsPadroes_QuandoAsSecoesExistirem()
    {
        using var host = CriarHost(new()
        {
            ["Sincronismo:TamanhoPagina"] = "1000",
            ["AtualizacoesEmLote:MaximoDeRegistrosBulk"] = "5000",
            ["Exportacoes:Validade"] = "12:00:00"
        });

        var sincronismo = host.Services.GetRequiredService<IOptions<SincronismoOptions>>().Value;
        var lote = host.Services.GetRequiredService<IOptions<AtualizacoesEmLoteOptions>>().Value;
        var exportacoes = host.Services.GetRequiredService<IOptions<ExportacoesOptions>>().Value;

        sincronismo.TamanhoPagina.ShouldBe(1000);
        sincronismo.MargemDeSeguranca.ShouldBe(TimeSpan.FromMinutes(5));
        sincronismo.TempoMaximoSemProgresso.ShouldBe(TimeSpan.FromMinutes(30));
        lote.MaximoDeRegistrosCollections.ShouldBe(2000);
        lote.MaximoDeRegistrosBulk.ShouldBe(5000);
        lote.TempoMaximoParaEnvio.ShouldBe(TimeSpan.FromHours(1));
        exportacoes.MaximoDeLinhas.ShouldBe(200000);
        exportacoes.Validade.ShouldBe(TimeSpan.FromHours(12));
        new SincronismoOptions().TamanhoPagina.ShouldBe(2000);
        new AtualizacoesEmLoteOptions().MaximoDeRegistrosBulk.ShouldBe(10000);
        new ExportacoesOptions().Validade.ShouldBe(TimeSpan.FromDays(1));
    }

    [Fact]
    public async Task DeveFalharNaSubida_QuandoUmValorEstiverForaDaFaixa()
    {
        using var sincronismo = CriarHost(new() { ["Sincronismo:TamanhoPagina"] = "2001" });
        using var lote = CriarHost(new() { ["AtualizacoesEmLote:MaximoDeRegistrosBulk"] = "10001" });
        using var exportacoes = CriarHost(new() { ["Exportacoes:Validade"] = "00:00:00" });

        var falhaDoSincronismo = await Should.ThrowAsync<OptionsValidationException>(
            () => sincronismo.StartAsync(TestContext.Current.CancellationToken));
        var falhaDoLote = await Should.ThrowAsync<OptionsValidationException>(
            () => lote.StartAsync(TestContext.Current.CancellationToken));
        var falhaDasExportacoes = await Should.ThrowAsync<OptionsValidationException>(
            () => exportacoes.StartAsync(TestContext.Current.CancellationToken));

        falhaDoSincronismo.OptionsType.ShouldBe(typeof(SincronismoOptions));
        falhaDoLote.OptionsType.ShouldBe(typeof(AtualizacoesEmLoteOptions));
        falhaDasExportacoes.OptionsType.ShouldBe(typeof(ExportacoesOptions));
    }

    [Fact]
    public async Task DeveSubirSemExigirOBootstrap_QuandoASecaoNaoExistir()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var semBootstrap = CriarHost(new());
        using var comBootstrap = CriarHost(new()
        {
            ["Bootstrap:EmailAdministrador"] = "primeiro.admin@exemplo.com",
            ["Bootstrap:SenhaTemporaria"] = "senha-do-segredo"
        });

        await semBootstrap.StartAsync(cancellationToken);

        var vazio = semBootstrap.Services.GetRequiredService<IOptions<BootstrapOptions>>().Value;
        var lido = comBootstrap.Services.GetRequiredService<IOptions<BootstrapOptions>>().Value;
        vazio.EmailAdministrador.ShouldBeNull();
        vazio.SenhaTemporaria.ShouldBeNull();
        lido.EmailAdministrador.ShouldBe("primeiro.admin@exemplo.com");
        lido.SenhaTemporaria.ShouldBe("senha-do-segredo");
        await semBootstrap.StopAsync(cancellationToken);
    }

    private static IHost CriarHost(Dictionary<string, string?> configuracao)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(configuracao);
        builder.Services.AddApplication(builder.Configuration);

        return builder.Build();
    }
}
