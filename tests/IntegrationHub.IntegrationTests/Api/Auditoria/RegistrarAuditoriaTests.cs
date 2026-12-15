using System.Diagnostics;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Wolverine;

namespace IntegrationHub.IntegrationTests.Api.Auditoria;

// O handler só adiciona o registro: a linha no banco prova que a transação do Wolverine gravou.
public sealed class RegistrarAuditoriaTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string AlvoId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string IdCrm = "003gL00000Lw5S3QAJ";

    // Um microssegundo de folga: o PostgreSQL guarda a hora em microssegundos.
    private static readonly TimeSpan Folga = TimeSpan.FromMicroseconds(1);

    [Fact]
    public async Task DeveGravarORegistroNoBanco_QuandoInvocarPeloMediator()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppTeste.IniciarAsync(infraestrutura);
        var request = new RegistrarAuditoriaRequest(AcaoAuditoria.TrocarPerfil, ObjetoAuditoria.Usuario,
            new AutorDto(AutorId, "Admin Teste"), new AlvoAuditoriaDto(AlvoId, "Ana Teste", "ana.teste@exemplo.com"),
            ResultadoAuditoria.Sucesso, [], PerfilUsuario.Administrador);
        using var atividade = new Activity("acao-auditada").SetIdFormat(ActivityIdFormat.W3C).Start();

        var antes = TimeProvider.System.GetUtcNow();
        using (var escopo = host.Services.CreateScope())
            await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(request, cancellationToken);
        var depois = TimeProvider.System.GetUtcNow();

        var banco = host.Services.GetRequiredService<IConfiguration>()
            .GetConnectionString(IntegrationHubDbContextOptions.NomeDaConnectionString)!;
        var linha = (await LinhasAsync(banco, cancellationToken)).ShouldHaveSingleItem();
        linha.Quando.Offset.ShouldBe(TimeSpan.Zero);
        linha.Quando.ShouldBeInRange(antes - Folga, depois + Folga);
        linha.Colunas.ShouldBe(
            $"{AutorId}|Admin Teste|TrocarPerfil|Usuario|{AlvoId}|Ana Teste|ana.teste@exemplo.com|Sucesso||Administrador|{atividade.TraceId.ToHexString()}");
    }

    // O Keycloak aceita nome e sobrenome com até 255 caracteres cada e e-mail com até 255.
    [Fact]
    public async Task DeveGravar_QuandoNomeEEmailTiveremOTamanhoMaximoDoKeycloak()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppTeste.IniciarAsync(infraestrutura);
        var autorNome = $"{new string('a', 255)} {new string('b', 255)}";
        var alvoNome = $"{new string('c', 255)} {new string('d', 255)}";
        var alvoEmail = $"{new string('e', 243)}@exemplo.com";
        var request = new RegistrarAuditoriaRequest(AcaoAuditoria.Desativar, ObjetoAuditoria.Usuario,
            new AutorDto(AutorId, autorNome), new AlvoAuditoriaDto(AlvoId, alvoNome, alvoEmail), ResultadoAuditoria.Sucesso, [], null);
        using var atividade = new Activity("acao-auditada").SetIdFormat(ActivityIdFormat.W3C).Start();

        using (var escopo = host.Services.CreateScope())
            await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(request, cancellationToken);

        var banco = host.Services.GetRequiredService<IConfiguration>()
            .GetConnectionString(IntegrationHubDbContextOptions.NomeDaConnectionString)!;
        var linha = (await LinhasAsync(banco, cancellationToken)).ShouldHaveSingleItem();
        (autorNome.Length, alvoNome.Length, alvoEmail.Length).ShouldBe((511, 511, 255));
        linha.Colunas.ShouldBe(
            $"{AutorId}|{autorNome}|Desativar|Usuario|{AlvoId}|{alvoNome}|{alvoEmail}|Sucesso||{atividade.TraceId.ToHexString()}");
    }

    // Os valores novos dos enums cabem nas colunas de texto de hoje: grava e lê sem migration nova.
    [Fact]
    public async Task DeveGravarELerAsAcoesEOsObjetosDoSalesforce_QuandoInvocarPeloMediator()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppTeste.IniciarAsync(infraestrutura);
        var autor = new AutorDto(AutorId, "Analista Teste");
        (AcaoAuditoria Acao, ObjetoAuditoria Objeto, string? AlvoId)[] registros =
        [
            (AcaoAuditoria.Atualizar, ObjetoAuditoria.Conta, IdCrm),
            (AcaoAuditoria.Atualizar, ObjetoAuditoria.Contato, IdCrm),
            (AcaoAuditoria.Atualizar, ObjetoAuditoria.Oportunidade, IdCrm),
            (AcaoAuditoria.Consultar, ObjetoAuditoria.Lead, null),
            (AcaoAuditoria.Consultar, ObjetoAuditoria.Caso, IdCrm),
            (AcaoAuditoria.Consultar, ObjetoAuditoria.Produto, IdCrm),
            (AcaoAuditoria.Consultar, ObjetoAuditoria.PrecoProduto, IdCrm),
        ];
        using var atividade = new Activity("acao-auditada").SetIdFormat(ActivityIdFormat.W3C).Start();
        var traceId = atividade.TraceId.ToHexString();

        foreach (var (acao, objeto, alvoId) in registros)
        {
            using var escopo = host.Services.CreateScope();
            var request = RegistrarAuditoriaRequest.Iniciar(acao, objeto, autor, new AlvoAuditoriaDto(alvoId, null, null))
                with { Resultado = ResultadoAuditoria.Sucesso };
            await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(request, cancellationToken);
        }

        var banco = host.Services.GetRequiredService<IConfiguration>()
            .GetConnectionString(IntegrationHubDbContextOptions.NomeDaConnectionString)!;
        var gravadas = (await LinhasAsync(banco, cancellationToken)).Select(linha => linha.Colunas).ToList();
        List<string> lidos;
        using (var escopo = host.Services.CreateScope())
        {
            lidos = (await escopo.ServiceProvider.GetRequiredService<IntegrationHubDbContext>().RegistrosAuditoria.AsNoTracking()
                    .ToListAsync(cancellationToken))
                .Select(registro => $"{registro.Acao}|{registro.Objeto}|{registro.AlvoId}|{registro.Resultado}")
                .ToList();
        }

        gravadas.ShouldBe(
        [
            $"{AutorId}|Analista Teste|Atualizar|Conta|{IdCrm}|Sucesso||{traceId}",
            $"{AutorId}|Analista Teste|Atualizar|Contato|{IdCrm}|Sucesso||{traceId}",
            $"{AutorId}|Analista Teste|Atualizar|Oportunidade|{IdCrm}|Sucesso||{traceId}",
            $"{AutorId}|Analista Teste|Consultar|Lead|Sucesso||{traceId}",
            $"{AutorId}|Analista Teste|Consultar|Caso|{IdCrm}|Sucesso||{traceId}",
            $"{AutorId}|Analista Teste|Consultar|Produto|{IdCrm}|Sucesso||{traceId}",
            $"{AutorId}|Analista Teste|Consultar|PrecoProduto|{IdCrm}|Sucesso||{traceId}",
        ], ignoreOrder: true);
        lidos.ShouldBe(registros.Select(registro => $"{registro.Acao}|{registro.Objeto}|{registro.AlvoId}|Sucesso"), ignoreOrder: true);
    }

    private static async Task<List<(DateTimeOffset Quando, string Colunas)>> LinhasAsync(string banco, CancellationToken cancellationToken)
    {
        await using var conexao = new NpgsqlConnection(banco);
        await conexao.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT quando,
                   concat_ws('|', autor_id, autor_nome, acao, objeto, alvo_id, alvo_nome, alvo_email, resultado,
                             array_to_string(campos_alterados, ','), perfil, trace_id)
            FROM integrationhub.registros_auditoria
            """, conexao);
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        var linhas = new List<(DateTimeOffset, string)>();
        while (await leitor.ReadAsync(cancellationToken))
            linhas.Add((leitor.GetFieldValue<DateTimeOffset>(0), leitor.GetString(1)));

        return linhas;
    }
}
