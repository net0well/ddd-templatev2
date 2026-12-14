using Alba;
using IntegrationHub.Persistence.Context;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

// Lê os registros de auditoria gravados no banco do host, do mais antigo ao mais novo.
public static class RegistrosAuditoriaTeste
{
    // Cada linha como "acao|resultado|autor_id|autor_nome|alvo_id|alvo_nome|alvo_email|campos_alterados|perfil".
    public static async Task<List<string>> LinhasAsync(IAlbaHost host)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var conexao = new NpgsqlConnection(Banco(host));
        await conexao.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT concat_ws('|', acao, resultado, coalesce(autor_id, ''), autor_nome, coalesce(alvo_id, ''), coalesce(alvo_nome, ''),
                             coalesce(alvo_email, ''), array_to_string(campos_alterados, ','), coalesce(perfil, ''))
            FROM integrationhub.registros_auditoria
            ORDER BY quando, id
            """, conexao);
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        var linhas = new List<string>();
        while (await leitor.ReadAsync(cancellationToken))
            linhas.Add(leitor.GetString(0));

        return linhas;
    }

    // Cada linha como "acao|objeto|resultado|autor_id|autor_nome|alvo_id|alvo_nome|alvo_email|campos_alterados|perfil|trace_id",
    // para os registros do Salesforce, que guardam o objeto.
    public static async Task<List<string>> LinhasComObjetoAsync(IAlbaHost host)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var conexao = new NpgsqlConnection(Banco(host));
        await conexao.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT concat_ws('|', acao, objeto, resultado, coalesce(autor_id, ''), autor_nome, coalesce(alvo_id, ''), coalesce(alvo_nome, ''),
                             coalesce(alvo_email, ''), array_to_string(campos_alterados, ','), coalesce(perfil, ''), coalesce(trace_id, ''))
            FROM integrationhub.registros_auditoria
            ORDER BY quando, id
            """, conexao);
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        var linhas = new List<string>();
        while (await leitor.ReadAsync(cancellationToken))
            linhas.Add(leitor.GetString(0));

        return linhas;
    }

    // O quando de cada registro, como o banco devolve, do mais antigo ao mais novo.
    public static async Task<List<DateTimeOffset>> QuandosAsync(IAlbaHost host)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var conexao = new NpgsqlConnection(Banco(host));
        await conexao.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("SELECT quando FROM integrationhub.registros_auditoria ORDER BY quando, id", conexao);
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        var quandos = new List<DateTimeOffset>();
        while (await leitor.ReadAsync(cancellationToken))
            quandos.Add(leitor.GetFieldValue<DateTimeOffset>(0));

        return quandos;
    }

    // O texto de todas as colunas de todos os registros, para procurar um valor que não pode estar lá.
    public static async Task<string> TextoDeTodasAsColunasAsync(IAlbaHost host)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var conexao = new NpgsqlConnection(Banco(host));
        await conexao.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand(
            "SELECT coalesce(string_agg(r::text, ' '), '') FROM integrationhub.registros_auditoria r", conexao);

        return (string)(await comando.ExecuteScalarAsync(cancellationToken))!;
    }

    private static string Banco(IAlbaHost host) =>
        host.Services.GetRequiredService<IConfiguration>().GetConnectionString(IntegrationHubDbContextOptions.NomeDaConnectionString)!;
}
