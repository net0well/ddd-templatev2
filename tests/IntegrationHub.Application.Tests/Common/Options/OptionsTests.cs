using IntegrationHub.Application.Common.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Application.Tests.Common.Options;

public sealed class OptionsTests
{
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
