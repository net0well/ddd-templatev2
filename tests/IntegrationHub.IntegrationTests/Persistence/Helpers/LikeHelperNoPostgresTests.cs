using IntegrationHub.IntegrationTests.Persistence.Exemplos;
using IntegrationHub.Persistence.Helpers;
using Microsoft.EntityFrameworkCore;

namespace IntegrationHub.IntegrationTests.Persistence.Helpers;

public sealed class LikeHelperNoPostgresTests(Infraestrutura infraestrutura)
{
    [Fact]
    public async Task DeveTrazerSoOsQueComecamLiteralmente_QuandoBuscarNoPostgres()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var opcoes = new DbContextOptionsBuilder<BuscaDbContext>()
            .UseNpgsql(await infraestrutura.CriarBancoAsync(cancellationToken))
            .Options;
        await using var contexto = new BuscaDbContext(opcoes);
        await contexto.Database.EnsureCreatedAsync(cancellationToken);
        contexto.Textos.AddRange(
            new[] { "50%_a", "50%_abc", "50%_A maiúsculo", "50xya", "50%Xa", "50_%a", "5%_a", "x50%_a" }
                .Select(texto => new TextoBusca { Texto = texto }));
        await contexto.SaveChangesAsync(cancellationToken);

        var encontrados = await contexto.Textos
            .Where(t => EF.Functions.ILike(t.Texto, LikeHelper.ComecaCom("50%_a"), LikeHelper.Escape))
            .Select(t => t.Texto)
            .ToListAsync(cancellationToken);

        encontrados.ShouldBe(["50%_a", "50%_abc", "50%_A maiúsculo"], ignoreOrder: true);
    }
}
