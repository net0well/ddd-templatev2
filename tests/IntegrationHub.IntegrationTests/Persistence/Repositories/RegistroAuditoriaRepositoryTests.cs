using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.Persistence.Context;
using IntegrationHub.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace IntegrationHub.IntegrationTests.Persistence.Repositories;

public sealed class RegistroAuditoriaRepositoryTests(Infraestrutura infraestrutura)
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 11, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DeveGravarComOsEnumsEmTextoEOsCamposAlterados_QuandoAdicionarESalvar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var banco = await infraestrutura.CriarBancoComMigrationsAsync(cancellationToken);
        var edicao = RegistroAuditoria.Registrar(AcaoAuditoria.Editar, ObjetoAuditoria.Usuario, "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f",
            "Admin Teste", "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77", "Ana Teste", "ana.teste@exemplo.com", ResultadoAuditoria.Sucesso,
            ["nome", "email"], null, "0af7651916cd43dd8448eb211c80319c", Agora);
        var trocaPerfil = RegistroAuditoria.Registrar(AcaoAuditoria.TrocarPerfil, ObjetoAuditoria.Usuario, null, "Sistema (subida)",
            "9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d", "Bruno Lima", "bruno.lima@exemplo.com", ResultadoAuditoria.Falha, [],
            PerfilUsuario.Administrador, null, Agora.AddMinutes(1));

        await using (var contexto = Contexto(banco))
        {
            var repositorio = new RegistroAuditoriaRepository(contexto);
            repositorio.Adicionar(edicao);
            repositorio.Adicionar(trocaPerfil);
            await contexto.SaveChangesAsync(cancellationToken);
        }

        var gravadas = await LinhasAsync(banco, cancellationToken);
        await using var leitura = Contexto(banco);
        var lidos = await leitura.RegistrosAuditoria.AsNoTracking().OrderBy(registro => registro.Quando).ToListAsync(cancellationToken);

        gravadas.ShouldBe(
        [
            "Editar|Usuario|Sucesso|-|nome,email",
            "TrocarPerfil|Usuario|Falha|Administrador|",
        ]);
        lidos.Select(Resumo).ShouldBe([Resumo(edicao), Resumo(trocaPerfil)]);
    }

    private static IntegrationHubDbContext Contexto(string banco)
    {
        var opcoes = new DbContextOptionsBuilder<IntegrationHubDbContext>();
        IntegrationHubDbContextOptions.Configurar(opcoes, banco);

        return new IntegrationHubDbContext(opcoes.Options);
    }

    // As colunas como o banco guardou: os enums em texto e os campos alterados no array.
    private static async Task<List<string>> LinhasAsync(string banco, CancellationToken cancellationToken)
    {
        await using var conexao = new NpgsqlConnection(banco);
        await conexao.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT acao || '|' || objeto || '|' || resultado || '|' || coalesce(perfil, '-') || '|' || array_to_string(campos_alterados, ',')
            FROM integrationhub.registros_auditoria
            ORDER BY quando
            """, conexao);
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        var linhas = new List<string>();
        while (await leitor.ReadAsync(cancellationToken))
            linhas.Add(leitor.GetString(0));

        return linhas;
    }

    private static string Resumo(RegistroAuditoria registro) =>
        string.Join('|', registro.Id, registro.Quando.ToString("O"), registro.Acao, registro.Objeto, registro.AutorId, registro.AutorNome,
            registro.AlvoId, registro.AlvoNome, registro.AlvoEmail, registro.Resultado, string.Join(',', registro.CamposAlterados),
            registro.Perfil, registro.TraceId);
}
