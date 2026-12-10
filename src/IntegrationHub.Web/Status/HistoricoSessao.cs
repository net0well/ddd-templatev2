using System.Globalization;

namespace IntegrationHub.Web.Status;

// Últimas verificações de uma aba da /rest (a página cria um por circuito), para os gráficos e o Resumo. Horas em UTC;
// os valores que não dá para calcular (nenhuma verificação ou nenhuma resposta da Api) voltam nulos.
public sealed class HistoricoSessao
{
    public const int Limite = 60;

    private const int PosicoesEntreHoras = 20;
    private const int PosicoesLivresAntesDeAgora = 12;
    private static readonly NumberFormatInfo VirgulaDecimal = new() { NumberDecimalSeparator = "," };

    private readonly Queue<ResultadoConsulta> _verificacoes = new();

    public int Quantidade => _verificacoes.Count;

    // Alguma verificação guardada teve resposta da Api; sem nenhuma, o gráfico e o histórico não têm o que mostrar.
    public bool ApiRespondeu => Respondidas.Any();

    // Na ordem em que cada uma apareceu pela primeira vez.
    public IReadOnlyList<string> Dependencias
    {
        get
        {
            var nomes = new List<string>();
            foreach (var dependencia in Respondidas.SelectMany(status => status.Dependencias))
            {
                if (!nomes.Contains(dependencia.Nome))
                    nomes.Add(dependencia.Nome);
            }

            return nomes;
        }
    }

    // Hora (HH:mm) de cada verificação em que a Api respondeu, alinhada com os tempos das séries.
    public IReadOnlyList<string> RotulosDasSeries =>
        _verificacoes.Where(verificacao => verificacao.Status is not null)
            .Select(verificacao => Hora(verificacao.VerificadoEm, "HH:mm"))
            .ToList();

    public IReadOnlyList<SerieTempo> Series =>
        Dependencias.Select(nome => new SerieTempo(
                nome,
                Respondidas.Select(status => Dependencia(status, nome)?.TempoDeRespostaEmMs).ToList()))
            .ToList();

    // "96,7% (58 de 60 verificações)": a Api respondeu e todas as dependências estavam conectadas.
    public string? DisponibilidadeGeral
    {
        get
        {
            if (Quantidade == 0)
                return null;

            var semFalha = _verificacoes.Count(verificacao =>
                verificacao.Status is { } status && status.Dependencias.All(dependencia => dependencia.Conectada));
            var verificacoes = Quantidade == 1 ? "verificação" : "verificações";

            return $"{Percentual(semFalha, Quantidade)} ({semFalha} de {Quantidade} {verificacoes})";
        }
    }

    // Média dos tempos de todas as dependências nas verificações em que a Api respondeu, em ms inteiros.
    public string? TempoMedio
    {
        get
        {
            var tempos = Respondidas.SelectMany(status => status.Dependencias).Select(dependencia => dependencia.TempoDeRespostaEmMs).ToList();
            if (tempos.Count == 0)
                return null;

            var media = Math.Round((decimal)tempos.Sum() / tempos.Count, MidpointRounding.AwayFromZero);

            return media.ToString(CultureInfo.InvariantCulture) + " ms";
        }
    }

    // "60 (desde 23:10:30 UTC)", com a hora da verificação mais antiga guardada.
    public string? VerificacoesNaSessao =>
        Quantidade == 0 ? null : $"{Quantidade} (desde {Hora(_verificacoes.Peek().VerificadoEm, "HH:mm:ss")} UTC)";

    // Eixo das células do histórico: a hora (HH:mm) da verificação a cada 20 posições (23:10, 23:20 e 23:30 numa sessão
    // cheia de 30 s) e "agora" na mais recente; a hora que ficaria em cima de "agora" sai.
    public IReadOnlyList<MarcaEixo> MarcasDoEixo
    {
        get
        {
            var verificacoes = _verificacoes.ToList();
            var marcas = new List<MarcaEixo>();
            for (var posicao = 0; posicao < verificacoes.Count - PosicoesLivresAntesDeAgora; posicao += PosicoesEntreHoras)
                marcas.Add(new MarcaEixo(posicao, Hora(verificacoes[posicao].VerificadoEm, "HH:mm")));
            if (verificacoes.Count > 0)
                marcas.Add(new MarcaEixo(verificacoes.Count - 1, "agora"));

            return marcas;
        }
    }

    // A sessão encerrada não é uma verificação: a página vai para o login.
    public void Registrar(ResultadoConsulta resultado)
    {
        if (resultado.Situacao == SituacaoConsulta.SessaoEncerrada)
            return;

        _verificacoes.Enqueue(resultado);
        if (_verificacoes.Count > Limite)
            _verificacoes.Dequeue();
    }

    // Uma célula por verificação guardada; sem a dependência na resposta, a célula fica sem resposta.
    public IReadOnlyList<SituacaoCelula> Celulas(string dependencia) =>
        _verificacoes.Select(verificacao => Celula(verificacao, dependencia)).ToList();

    // Conectado ÷ verificações em que a Api respondeu com a dependência, com até uma casa decimal ("96,7%", "100%").
    public string? DisponibilidadeDe(string dependencia)
    {
        var respondidas = Celulas(dependencia).Where(celula => celula != SituacaoCelula.SemResposta).ToList();

        return respondidas.Count == 0
            ? null
            : Percentual(respondidas.Count(celula => celula == SituacaoCelula.Conectado), respondidas.Count);
    }

    private IEnumerable<StatusDto> Respondidas => _verificacoes.Select(verificacao => verificacao.Status).OfType<StatusDto>();

    private static SituacaoCelula Celula(ResultadoConsulta verificacao, string dependencia)
    {
        var encontrada = verificacao.Status is null ? null : Dependencia(verificacao.Status, dependencia);
        if (encontrada is null)
            return SituacaoCelula.SemResposta;

        return encontrada.Conectada ? SituacaoCelula.Conectado : SituacaoCelula.Erro;
    }

    private static DependenciaDto? Dependencia(StatusDto status, string nome) =>
        status.Dependencias.FirstOrDefault(dependencia => dependencia.Nome == nome);

    private static string Percentual(int parte, int total) =>
        Math.Round(100m * parte / total, 1, MidpointRounding.AwayFromZero).ToString("0.#", VirgulaDecimal) + "%";

    private static string Hora(DateTimeOffset data, string formato) =>
        data.ToUniversalTime().ToString(formato, CultureInfo.InvariantCulture);
}
