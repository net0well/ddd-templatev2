using System.ComponentModel.DataAnnotations;

namespace IntegrationHub.Application.Common.Options;

public sealed class AtualizacoesEmLoteOptions
{
    public const string Secao = "AtualizacoesEmLote";

    [Range(1, 2000)]
    public int MaximoDeRegistrosCollections { get; set; } = 2000;

    [Range(1, 10000)]
    public int MaximoDeRegistrosBulk { get; set; } = 10000;

    [Range(typeof(TimeSpan), "00:01:00", "1.00:00:00")]
    public TimeSpan TempoMaximoParaEnvio { get; set; } = TimeSpan.FromHours(1);
}
