using System.Linq.Expressions;
using IntegrationHub.Application.Abstractions;
using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Persistence.Context;
using IntegrationHub.Persistence.Helpers;
using Microsoft.EntityFrameworkCore;

namespace IntegrationHub.Persistence.Queries;

public sealed class RegistroAuditoriaQueries(IntegrationHubDbContext contexto) : IRegistroAuditoriaQueries, IInjectScoped
{
    private static readonly Expression<Func<RegistroAuditoria, RegistroAuditoriaDto>> ParaDto = r => new RegistroAuditoriaDto(
        r.Id, r.Quando, r.Acao, r.Objeto, r.AutorNome, r.AlvoId, r.AlvoNome, r.AlvoEmail, r.Resultado, r.CamposAlterados, r.Perfil, r.TraceId);

    // Do mais recente ao mais antigo; o id desempata registros da mesma hora, para a página não repetir nem pular linhas.
    public async Task<PagedResponse<RegistroAuditoriaDto>> ListarAsync(
        FiltroAuditoriaDto filtro, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        // O timestamptz do Npgsql só aceita DateTimeOffset em UTC.
        var de = filtro.De.ToUniversalTime();
        var ate = filtro.Ate.ToUniversalTime();
        var consulta = contexto.RegistrosAuditoria.AsNoTracking().Where(r => r.Quando >= de && r.Quando < ate);

        if (filtro.Acao is { } acao)
            consulta = consulta.Where(r => r.Acao == acao);
        if (!string.IsNullOrWhiteSpace(filtro.Autor))
            consulta = consulta.Where(r => EF.Functions.ILike(r.AutorNome, LikeHelper.ComecaCom(filtro.Autor), LikeHelper.Escape));

        // Conta em long para uma página muito alta não estourar o int e virar um deslocamento negativo.
        var pular = (int)Math.Min((long)(pagina - 1) * tamanhoPagina, int.MaxValue);
        var registros = await consulta
            .OrderByDescending(r => r.Quando).ThenByDescending(r => r.Id)
            .Skip(pular)
            .Take(tamanhoPagina + 1)
            .Select(ParaDto)
            .ToListAsync(cancellationToken);

        return PagedResponse<RegistroAuditoriaDto>.Criar(registros, pagina, tamanhoPagina);
    }
}
