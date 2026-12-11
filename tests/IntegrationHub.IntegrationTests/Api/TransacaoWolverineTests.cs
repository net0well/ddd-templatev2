using Alba;
using IntegrationHub.IntegrationTests.Api.Exemplos;
using IntegrationHub.Persistence.Context;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace IntegrationHub.IntegrationTests.Api;

// O handler que depende do DbContext entra na transação do Wolverine: grava sem chamar SaveChanges e desfaz se lançar.
public sealed class TransacaoWolverineTests(Infraestrutura infraestrutura)
{
    private static readonly Guid IdDaLinha = Guid.Parse("0193b3a0-7c2e-7000-8000-000000000001");

    [Fact]
    public async Task DeveGravarALinha_QuandoOHandlerComTransacaoTerminar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await IniciarAsync(cancellationToken);

        await InvocarAsync(host, new GravarLinhaExemploRequest(IdDaLinha, Lancar: false), cancellationToken);

        (await LinhasGravadasAsync(host, cancellationToken)).ShouldBe([IdDaLinha]);
    }

    [Fact]
    public async Task DeveDesfazerALinha_QuandoOHandlerComTransacaoLancar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await IniciarAsync(cancellationToken);

        var erro = await Should.ThrowAsync<InvalidOperationException>(
            () => InvocarAsync(host, new GravarLinhaExemploRequest(IdDaLinha, Lancar: true), cancellationToken));

        erro.Message.ShouldBe(GravarLinhaExemploHandler.MensagemFalha);
        (await LinhasGravadasAsync(host, cancellationToken)).ShouldBeEmpty();
    }

    // Host com a LinhaExemplo no modelo e a tabela dela criada no banco próprio do host. Sem as migrations: as tabelas do
    // modelo inteiro, com a LinhaExemplo, saem do CreateTablesAsync.
    private async Task<IAlbaHost> IniciarAsync(CancellationToken cancellationToken)
    {
        var host = await AppTeste.IniciarAsync(infraestrutura, builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<IntegrationHubDbContext>(opcoes =>
                opcoes.ReplaceService<IModelCustomizer, ModeloExemploCustomizer>())), aplicarMigrations: false);

        using var escopo = host.Services.CreateScope();
        await escopo.ServiceProvider.GetRequiredService<IntegrationHubDbContext>()
            .GetService<IRelationalDatabaseCreator>()
            .CreateTablesAsync(cancellationToken);

        return host;
    }

    private static async Task InvocarAsync(IAlbaHost host, GravarLinhaExemploRequest request, CancellationToken cancellationToken)
    {
        using var escopo = host.Services.CreateScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(request, cancellationToken);
    }

    private static async Task<List<Guid>> LinhasGravadasAsync(IAlbaHost host, CancellationToken cancellationToken)
    {
        using var escopo = host.Services.CreateScope();

        return await escopo.ServiceProvider.GetRequiredService<IntegrationHubDbContext>()
            .Set<LinhaExemplo>()
            .AsNoTracking()
            .Select(linha => linha.Id)
            .ToListAsync(cancellationToken);
    }
}
