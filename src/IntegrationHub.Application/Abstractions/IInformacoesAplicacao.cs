namespace IntegrationHub.Application.Abstractions;

public interface IInformacoesAplicacao
{
    string Aplicacao { get; }
    string Ambiente { get; }
    string Versao { get; }
    DateTimeOffset? DataDaVersao { get; }
    IReadOnlyList<string> Conectores { get; }
}
