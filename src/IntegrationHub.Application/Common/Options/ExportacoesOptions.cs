using System.ComponentModel.DataAnnotations;

namespace IntegrationHub.Application.Common.Options;

public sealed class ExportacoesOptions
{
    public const string Secao = "Exportacoes";

    [Range(1, 200000)]
    public int MaximoDeLinhas { get; set; } = 200000;

    [Range(typeof(TimeSpan), "00:01:00", "30.00:00:00")]
    public TimeSpan Validade { get; set; } = TimeSpan.FromDays(1);
}
