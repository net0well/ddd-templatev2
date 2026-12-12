using IntegrationHub.Domain.Usuarios;
using IntegrationHub.SharedKernel.Primitives;

namespace IntegrationHub.Domain.Auditoria;

// Só de inserção: nada muda um registro depois de criado. O alvo fica como estava na hora da ação, para continuar
// legível depois de alterado ou excluído; da edição ficam só os nomes dos campos, nunca os valores.
public sealed class RegistroAuditoria : Entity
{
    private RegistroAuditoria() { }

    public DateTimeOffset Quando { get; private set; }
    public AcaoAuditoria Acao { get; private set; }
    public ObjetoAuditoria Objeto { get; private set; }
    public string? AutorId { get; private set; }
    public string AutorNome { get; private set; } = string.Empty;
    public string? AlvoId { get; private set; }
    public string? AlvoNome { get; private set; }
    public string? AlvoEmail { get; private set; }
    public ResultadoAuditoria Resultado { get; private set; }
    public string[] CamposAlterados { get; private set; } = [];
    public PerfilUsuario? Perfil { get; private set; }
    public string? TraceId { get; private set; }

    public static RegistroAuditoria Registrar(
        AcaoAuditoria acao,
        ObjetoAuditoria objeto,
        string? autorId,
        string autorNome,
        string? alvoId,
        string? alvoNome,
        string? alvoEmail,
        ResultadoAuditoria resultado,
        IReadOnlyCollection<string> camposAlterados,
        PerfilUsuario? perfil,
        string? traceId,
        DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(agora),
        Quando = agora.ToUniversalTime(),
        Acao = acao,
        Objeto = objeto,
        AutorId = autorId,
        AutorNome = autorNome,
        AlvoId = alvoId,
        AlvoNome = alvoNome,
        AlvoEmail = alvoEmail,
        Resultado = resultado,
        CamposAlterados = [.. camposAlterados],
        Perfil = perfil,
        TraceId = traceId
    };
}
