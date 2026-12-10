import { SerieTempo } from './historico-sessao';

export interface MarcaEixoY {
  valor: number;
  y: number;
}

export interface MarcaEixoX {
  texto: string;
  x: number;
}

// Os pontos de cada trecho no formato do atributo points da polyline do SVG: "x,y x,y".
export interface LinhaGrafico {
  dependencia: string;
  trechos: string[];
}

export interface EscalaGrafico {
  marcasY: MarcaEixoY[];
  marcasX: MarcaEixoX[];
  linhas: LinhaGrafico[];
}

const intervalosNoEixoY = 5;
const posicoesEntreHoras = 10;

// Escala do gráfico de linha numa área de largura × altura, com o y do SVG crescendo para baixo. Os rótulos são as horas
// (HH:mm) das verificações das séries.
export function escalaGrafico(rotulos: string[], series: SerieTempo[], largura: number, altura: number): EscalaGrafico {
  const tempos = series.flatMap((serie) => serie.temposEmMs.filter((tempo) => tempo !== null));
  const maiorTempo = Math.max(0, ...tempos);
  const passo = passoRedondo(maiorTempo / intervalosNoEixoY);
  const maximo = Math.max(passo, Math.ceil(maiorTempo / passo) * passo);
  const x = (posicao: number): number => (rotulos.length > 1 ? arredondar((posicao * largura) / (rotulos.length - 1)) : 0);
  const y = (valor: number): number => arredondar(altura - (valor * altura) / maximo);

  const marcasY: MarcaEixoY[] = [];
  for (let valor = 0; valor <= maximo; valor += passo) marcasY.push({ valor, y: y(valor) });

  const marcasX: MarcaEixoX[] = [];
  for (let posicao = 0; posicao < rotulos.length; posicao += posicoesEntreHoras)
    marcasX.push({ texto: rotulos[posicao], x: x(posicao) });

  const linhas = series.map((serie) => ({
    dependencia: serie.dependencia,
    trechos: trechos(serie.temposEmMs).map((trecho) =>
      trecho.map(({ posicao, tempo }) => `${x(posicao)},${y(tempo)}`).join(' '),
    ),
  }));

  return { marcasY, marcasX, linhas };
}

// 1, 2 ou 5 vezes uma potência de 10: o menor que cobre o passo pedido, de pelo menos 1 ms.
function passoRedondo(minimo: number): number {
  for (let potencia = 1; ; potencia *= 10) {
    const passo = [1, 2, 5].map((fator) => fator * potencia).find((candidato) => candidato >= minimo);
    if (passo !== undefined) return passo;
  }
}

// Sem o tempo numa verificação (a dependência não veio na resposta), a linha para ali e recomeça na próxima.
function trechos(temposEmMs: (number | null)[]): { posicao: number; tempo: number }[][] {
  const resultado: { posicao: number; tempo: number }[][] = [];
  let atual: { posicao: number; tempo: number }[] = [];
  temposEmMs.forEach((tempo, posicao) => {
    if (tempo === null) {
      if (atual.length > 0) resultado.push(atual);
      atual = [];
    } else {
      atual.push({ posicao, tempo });
    }
  });
  if (atual.length > 0) resultado.push(atual);

  return resultado;
}

function arredondar(valor: number): number {
  return Math.round(valor * 10) / 10;
}
