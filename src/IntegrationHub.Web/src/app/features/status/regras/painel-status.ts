import { rotuloAmbiente } from '../../../core/sessao/regras/rotulos-ambiente';
import { formatarDataHoraUtc, formatarMs } from '../../../shared/formatos/formatos';
import { Dependencia, ResultadoConsulta, Status } from '../dados/status';
import { dataDaVersao, versaoCompleta, versaoCurta } from './versao';

export type SituacaoGeral = 'operacional' | 'degradado' | 'indisponivel';

// Uma linha da tabela de dependências: situação em texto e tempo em "{n} ms".
export interface LinhaDependencia {
  nome: string;
  situacao: Dependencia['situacao'];
  tempo: string;
  conectada: boolean;
}

const traco = '—';

const textosDaSituacao: Record<SituacaoGeral, string> = {
  operacional: 'Operacional',
  degradado: 'Degradado',
  indisponivel: 'Indisponível',
};

// O que a /rest mostra de uma consulta. Sem status (a Api não respondeu), os campos que vêm dela mostram um traço.
export class PainelStatus {
  readonly verificadoEm: string;
  readonly intervaloDeAtualizacao: string;
  readonly dependencias: LinhaDependencia[];
  private readonly status: Status | null;

  constructor(resultado: ResultadoConsulta, intervaloSegundos: number) {
    this.status = resultado.situacao === 'ok' ? resultado.status : null;
    this.verificadoEm = formatarDataHoraUtc(resultado.verificadoEm);
    this.intervaloDeAtualizacao = formatarIntervalo(intervaloSegundos);
    this.dependencias = (this.status?.dependencias ?? []).map((dependencia) => ({
      nome: dependencia.nome,
      situacao: dependencia.situacao,
      tempo: formatarMs(dependencia.tempoDeRespostaEmMs),
      conectada: dependencia.situacao === 'Conectado',
    }));
  }

  get aplicacao(): string {
    return this.status?.aplicacao ?? traco;
  }

  get ambiente(): string {
    return this.status ? comRotulo(this.status.ambiente) : traco;
  }

  get versao(): string {
    return this.status ? versaoCurta(this.status.versao) : traco;
  }

  get versaoCompleta(): string | null {
    return this.status ? versaoCompleta(this.status.versao) : null;
  }

  get dataDaVersao(): string {
    return this.status ? dataDaVersao(this.status.dataDaVersao) : traco;
  }

  get conectores(): string {
    if (!this.status) return traco;

    return this.status.conectores.length === 0 ? 'Nenhum' : this.status.conectores.join(', ');
  }

  get dependenciasConectadas(): string {
    if (!this.status) return traco;

    const conectadas = this.dependencias.filter((linha) => linha.conectada).length;

    return `${conectadas} de ${this.dependencias.length} conectadas`;
  }

  get situacaoGeral(): SituacaoGeral {
    if (!this.status) return 'indisponivel';

    return this.dependencias.every((linha) => linha.conectada) ? 'operacional' : 'degradado';
  }

  get textoDaSituacaoGeral(): string {
    return textosDaSituacao[this.situacaoGeral];
  }

  // Nulo quando a Api respondeu e todas as dependências estão conectadas.
  get aviso(): string | null {
    if (!this.status) return `Não foi possível consultar a Api. Nova tentativa em ${this.intervaloDeAtualizacao}.`;

    const comErro = this.dependencias.filter((linha) => !linha.conectada).map((linha) => linha.nome);
    if (comErro.length === 0) return null;

    return comErro.length === 1
      ? `1 dependência com erro: ${comErro[0]}.`
      : `${comErro.length} dependências com erro: ${comErro.join(', ')}.`;
  }
}

// "30 s" abaixo de 1 min, "2 min" em minutos inteiros e "1 min 30 s" no resto.
function formatarIntervalo(segundos: number): string {
  const minutos = Math.floor(segundos / 60);
  const resto = segundos % 60;
  if (minutos === 0) return `${resto} s`;

  return resto === 0 ? `${minutos} min` : `${minutos} min ${resto} s`;
}

// "Produção (Production)"; sem rótulo em português, só o nome.
function comRotulo(ambiente: string): string {
  const rotulo = rotuloAmbiente(ambiente);

  return rotulo === ambiente ? ambiente : `${rotulo} (${ambiente})`;
}
