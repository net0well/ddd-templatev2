import { formatarHoraComSegundosUtc, formatarHoraUtc, formatarPercentual } from '../../../shared/formatos/formatos';
import { Dependencia, ResultadoConsulta, Status } from '../dados/status';

export type SituacaoCelula = 'conectado' | 'erro' | 'sem-resposta';

// Um tempo por verificação em que a Api respondeu; nulo quando a dependência não veio naquela verificação.
export interface SerieTempo {
  dependencia: string;
  temposEmMs: (number | null)[];
}

// Texto do eixo do histórico na posição (0 = verificação mais antiga guardada) da célula que ele marca.
export interface MarcaEixo {
  posicao: number;
  texto: string;
}

const limite = 60;
const posicoesEntreHoras = 20;
const posicoesLivresAntesDeAgora = 12;
const traco = '—';

// Últimas verificações de uma aba da /rest, só na memória: a página recarregada começa do zero. Registrar devolve um
// histórico novo, para a página guardá-lo num signal. Horas em UTC.
export class HistoricoSessao {
  static readonly limite = limite;

  constructor(private readonly verificacoes: readonly ResultadoConsulta[] = []) {}

  get quantidade(): number {
    return this.verificacoes.length;
  }

  // Alguma verificação guardada teve resposta da Api; sem nenhuma, o gráfico e o histórico não têm o que mostrar.
  get apiRespondeu(): boolean {
    return this.respondidas.length > 0;
  }

  // Na ordem em que cada uma apareceu pela primeira vez.
  get dependencias(): string[] {
    return [...new Set(this.respondidas.flatMap((status) => status.dependencias.map((dependencia) => dependencia.nome)))];
  }

  // Hora (HH:mm) de cada verificação em que a Api respondeu, alinhada com os tempos das séries.
  get rotulosDasSeries(): string[] {
    return this.verificacoes
      .filter((verificacao) => verificacao.situacao === 'ok')
      .map((verificacao) => formatarHoraUtc(verificacao.verificadoEm));
  }

  get series(): SerieTempo[] {
    return this.dependencias.map((nome) => ({
      dependencia: nome,
      temposEmMs: this.respondidas.map((status) => dependencia(status, nome)?.tempoDeRespostaEmMs ?? null),
    }));
  }

  // "96,7% (58 de 60 verificações)": a Api respondeu e todas as dependências estavam conectadas.
  get disponibilidadeGeral(): string {
    if (this.quantidade === 0) return traco;

    const semFalha = this.verificacoes.filter(
      (verificacao) =>
        verificacao.situacao === 'ok' &&
        verificacao.status.dependencias.every((item) => item.situacao === 'Conectado'),
    ).length;
    const verificacoes = this.quantidade === 1 ? 'verificação' : 'verificações';

    return `${formatarPercentual(semFalha, this.quantidade)} (${semFalha} de ${this.quantidade} ${verificacoes})`;
  }

  // Média dos tempos de todas as dependências nas verificações em que a Api respondeu, em ms inteiros. Sem resposta na
  // verificação atual, fica com traço, como os outros campos da Api.
  get tempoMedio(): string {
    const tempos = this.respondidas.flatMap((status) => status.dependencias.map((item) => item.tempoDeRespostaEmMs));
    if (tempos.length === 0 || this.verificacoes.at(-1)?.situacao !== 'ok') return traco;

    return `${Math.round(tempos.reduce((soma, tempo) => soma + tempo, 0) / tempos.length)} ms`;
  }

  // "60 (desde 23:10:30 UTC)", com a hora da verificação mais antiga guardada.
  get verificacoesNaSessao(): string {
    const primeira = this.verificacoes.at(0);

    return primeira
      ? `${this.quantidade} (desde ${formatarHoraComSegundosUtc(primeira.verificadoEm)} UTC)`
      : traco;
  }

  // Eixo das células do histórico: a hora (HH:mm) da verificação a cada 20 posições (23:10, 23:20 e 23:30 numa sessão
  // cheia de 30 s) e "agora" na mais recente; a hora que ficaria em cima de "agora" sai.
  get marcasDoEixo(): MarcaEixo[] {
    const marcas: MarcaEixo[] = [];
    for (let posicao = 0; posicao < this.quantidade - posicoesLivresAntesDeAgora; posicao += posicoesEntreHoras)
      marcas.push({ posicao, texto: formatarHoraUtc(this.verificacoes[posicao].verificadoEm) });
    if (this.quantidade > 0) marcas.push({ posicao: this.quantidade - 1, texto: 'agora' });

    return marcas;
  }

  // A tabela de dependências mostra o aviso quando a última verificação não teve resposta da Api.
  get semDadosNaTabela(): string | null {
    return this.verificacoes.at(-1)?.situacao === 'api-indisponivel'
      ? 'Sem dados: a Api não respondeu na última verificação.'
      : null;
  }

  // O gráfico e o histórico mostram o aviso enquanto a Api não respondeu nenhuma verificação da aba.
  get semDadosNosGraficos(): string | null {
    return this.apiRespondeu ? null : 'Sem dados: a Api ainda não respondeu nesta aba.';
  }

  // A mais antiga sai quando passa do limite.
  registrar(resultado: ResultadoConsulta): HistoricoSessao {
    return new HistoricoSessao([...this.verificacoes, resultado].slice(-limite));
  }

  // Uma célula por verificação guardada; sem a dependência na resposta, a célula fica sem resposta.
  celulas(nome: string): SituacaoCelula[] {
    return this.verificacoes.map((verificacao) => {
      const encontrada = verificacao.situacao === 'ok' ? dependencia(verificacao.status, nome) : undefined;
      if (!encontrada) return 'sem-resposta';

      return encontrada.situacao === 'Conectado' ? 'conectado' : 'erro';
    });
  }

  // Conectado ÷ verificações em que a Api respondeu com a dependência, com até uma casa decimal ("96,7%", "100%").
  disponibilidadeDe(nome: string): string {
    const respondidas = this.celulas(nome).filter((celula) => celula !== 'sem-resposta');
    if (respondidas.length === 0) return traco;

    return formatarPercentual(respondidas.filter((celula) => celula === 'conectado').length, respondidas.length);
  }

  private get respondidas(): Status[] {
    return this.verificacoes.flatMap((verificacao) => (verificacao.situacao === 'ok' ? [verificacao.status] : []));
  }
}

function dependencia(status: Status, nome: string): Dependencia | undefined {
  return status.dependencias.find((item) => item.nome === nome);
}
