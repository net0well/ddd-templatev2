using System.ComponentModel.DataAnnotations;

namespace IntegrationHub.Bff.Options;

public sealed class StatusOptions
{
    public const string Secao = "Status";

    [Range(typeof(TimeSpan), "00:00:05", "00:10:00",
        ErrorMessage = "Status:IntervaloDeAtualizacao deve ficar entre 00:00:05 e 00:10:00.")]
    public TimeSpan IntervaloDeAtualizacao { get; set; } = TimeSpan.FromSeconds(30);
}
