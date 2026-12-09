using System.ComponentModel.DataAnnotations;

namespace IntegrationHub.Application.Common.Options;

public sealed class SincronismoOptions
{
    public const string Secao = "Sincronismo";

    [Range(1, 2000)]
    public int TamanhoPagina { get; set; } = 2000;

    [Range(typeof(TimeSpan), "00:00:00", "1.00:00:00")]
    public TimeSpan MargemDeSeguranca { get; set; } = TimeSpan.FromMinutes(5);

    [Range(typeof(TimeSpan), "00:01:00", "1.00:00:00")]
    public TimeSpan TempoMaximoSemProgresso { get; set; } = TimeSpan.FromMinutes(30);
}
