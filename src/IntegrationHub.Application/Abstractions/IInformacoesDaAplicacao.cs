namespace IntegrationHub.Application.Abstractions;

public interface IInformacoesDaAplicacao
{
    string Aplicacao { get; }
    string Ambiente { get; }
    string Versao { get; }
    DateTimeOffset? DataDaVersao { get; }
    IReadOnlyList<string> Conectores { get; }
}
