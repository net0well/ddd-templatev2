using System.Globalization;
using IntegrationHub.Web.Navigation;

namespace IntegrationHub.Web.Status;

// O que a /rest mostra de uma consulta. Datas em UTC no formato dd/MM/yyyy HH:mm:ss UTC; sem status (a Api não
// respondeu), os campos que vêm dela mostram um traço.
public sealed class PainelStatus(ResultadoConsulta resultado, TimeSpan intervaloDeAtualizacao)
{
    private const string Traco = "—";
    private const string NaoInformada = "não informada";

    private readonly StatusDto? _status = resultado.Status;

    public string VerificadoEm { get; } = FormatarData(resultado.VerificadoEm);

    public string IntervaloDeAtualizacao { get; } = FormatarIntervalo(intervaloDeAtualizacao);

    public string JanelaDoHistorico { get; } = FormatarJanela(intervaloDeAtualizacao * HistoricoSessao.Limite);

    public IReadOnlyList<LinhaDependencia> Dependencias { get; } = resultado.Status?.Dependencias
        .Select(dependencia => new LinhaDependencia(
            dependencia.Nome,
            dependencia.Conectada ? "Conectado" : "Erro",
            dependencia.TempoDeRespostaEmMs.ToString(CultureInfo.InvariantCulture) + " ms",
            dependencia.Conectada))
        .ToList() ?? [];

    public string Aplicacao => _status?.Aplicacao ?? Traco;

    public string Ambiente => _status is null ? Traco : ComRotulo(_status.Ambiente);

    public string Versao => _status is null ? Traco
        : string.IsNullOrWhiteSpace(_status.Versao) ? NaoInformada
        : AbreviarCommit(_status.Versao);

    // A versão inteira, para quem passar o mouse no campo; nula quando não há versão.
    public string? VersaoCompleta => _status?.Versao is { } versao && !string.IsNullOrWhiteSpace(versao) ? versao : null;

    public string DataDaVersao => _status is null ? Traco
        : _status.DataDaVersao is { } data ? FormatarData(data)
        : NaoInformada;

    public string Conectores => _status is null ? Traco
        : _status.Conectores.Count == 0 ? "Nenhum"
        : string.Join(", ", _status.Conectores);

    public string DependenciasConectadas => _status is null ? Traco
        : $"{Dependencias.Count(linha => linha.Conectada)} de {Dependencias.Count} conectadas";

    public SituacaoGeral SituacaoGeral => _status is null ? SituacaoGeral.Indisponivel
        : Dependencias.All(linha => linha.Conectada) ? SituacaoGeral.Operacional
        : SituacaoGeral.Degradado;

    public string TextoDaSituacaoGeral => SituacaoGeral switch
    {
        SituacaoGeral.Operacional => "Operacional",
        SituacaoGeral.Degradado => "Degradado",
        _ => "Indisponível",
    };

    // Nulo quando a Api respondeu e todas as dependências estão conectadas.
    public string? Aviso
    {
        get
        {
            if (_status is null)
                return $"Não foi possível consultar a Api. Nova tentativa em {IntervaloDeAtualizacao}.";

            var comErro = Dependencias.Where(linha => !linha.Conectada).Select(linha => linha.Nome).ToList();

            return comErro.Count switch
            {
                0 => null,
                1 => $"1 dependência com erro: {comErro[0]}.",
                _ => $"{comErro.Count} dependências com erro: {string.Join(", ", comErro)}.",
            };
        }
    }

    // "1.0.0+5a613dc786a3..." vira "1.0.0+5a613dc": o commit completo quebraria a linha do campo.
    private static string AbreviarCommit(string versao)
    {
        var separador = versao.IndexOf('+', StringComparison.Ordinal);

        return separador >= 0 && versao.Length - separador - 1 > 7 ? versao[..(separador + 8)] : versao;
    }

    private static string FormatarData(DateTimeOffset data) =>
        data.ToUniversalTime().ToString("dd/MM/yyyy HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);

    // "30 s" abaixo de 1 min, "2 min" em minutos inteiros e "1 min 30 s" no resto.
    private static string FormatarIntervalo(TimeSpan intervalo)
    {
        var minutos = (int)intervalo.TotalMinutes;
        if (minutos == 0)
            return $"{intervalo.Seconds} s";

        return intervalo.Seconds == 0 ? $"{minutos} min" : $"{minutos} min {intervalo.Seconds} s";
    }

    // O tempo que as verificações guardadas cobrem: "últimos 30 min", "última hora", "últimos 90 min", "últimas 10 h".
    private static string FormatarJanela(TimeSpan janela)
    {
        var minutos = (int)janela.TotalMinutes;
        var horas = minutos / 60;

        return (horas, minutos % 60) switch
        {
            (0, _) or (1, > 0) => $"últimos {minutos} min",
            (1, 0) => "última hora",
            (_, 0) => $"últimas {horas} h",
            _ => $"últimas {horas} h {minutos % 60} min",
        };
    }

    // "Produção (Production)"; sem rótulo em português, só o nome.
    private static string ComRotulo(string ambiente)
    {
        var rotulo = RotulosAmbiente.Rotulo(ambiente);

        return rotulo == ambiente ? ambiente : $"{rotulo} ({ambiente})";
    }
}
