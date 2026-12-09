using IntegrationHub.IntegrationTests.Persistence.Exemplos;
using IntegrationHub.Persistence;
using IntegrationHub.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.IntegrationTests.Persistence.Context;

public sealed class DbContextTests(Infraestrutura infraestrutura)
{
    [Fact]
    public void DeveTerAsMesmasOpcoes_QuandoMontadoPelaApiEPelaFactory()
    {
        using var provedor = ProvedorDaApi(new() { ["ConnectionStrings:integrationhub-db"] = infraestrutura.ConnectionStringDoPostgres });
        using var escopo = provedor.CreateScope();
        var daApi = escopo.ServiceProvider.GetRequiredService<IntegrationHubDbContext>();
        using var daFactory = new IntegrationHubDbContextFactory().CreateDbContext([]);

        var opcoes = new[] { daApi, daFactory }.Select(Opcoes).ToList();

        opcoes.ShouldAllBe(o => o == new OpcoesDoContexto("integrationhub", "__ef_migrations_history", "integrationhub", "texto_de_busca", "texto"));
    }

    [Fact]
    public async Task DeveUsarAConnectionStringIntegrationhubDb_QuandoRegistradoNaApi()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var banco = await infraestrutura.CriarBancoAsync(cancellationToken);
        using var provedor = ProvedorDaApi(new()
        {
            ["ConnectionStrings:integrationhub"] = "Host=nao-usar;Database=nao_usar",
            ["ConnectionStrings:integrationhub-db"] = banco,
            ["ConnectionStrings:postgres"] = "Host=nao-usar;Database=nao_usar"
        });
        using var escopo = provedor.CreateScope();
        var contexto = escopo.ServiceProvider.GetRequiredService<IntegrationHubDbContext>();

        var conectou = await contexto.Database.CanConnectAsync(cancellationToken);

        contexto.Database.GetConnectionString().ShouldBe(banco);
        conectou.ShouldBeTrue();
    }

    private static ServiceProvider ProvedorDaApi(Dictionary<string, string?> configuracao) =>
        new ServiceCollection()
            .AddPersistence(new ConfigurationBuilder().AddInMemoryCollection(configuracao).Build())
            .BuildServiceProvider();

    private static OpcoesDoContexto Opcoes(DbContext contexto)
    {
        var relacional = RelationalOptionsExtension.Extract(contexto.GetService<IDbContextOptions>());
        var modeloDeExemplo = new ModelBuilder(ConventionSet.CreateConventionSet(contexto), contexto.GetService<ModelDependencies>());
        modeloDeExemplo.Entity<TextoDeBusca>();
        var entidade = modeloDeExemplo.FinalizeModel().FindEntityType(typeof(TextoDeBusca)).ShouldNotBeNull();

        return new OpcoesDoContexto(
            contexto.GetService<IDesignTimeModel>().Model.GetDefaultSchema(),
            relacional.MigrationsHistoryTableName,
            relacional.MigrationsHistoryTableSchema,
            entidade.GetTableName(),
            entidade.FindProperty(nameof(TextoDeBusca.Texto)).ShouldNotBeNull().GetColumnName());
    }
}
