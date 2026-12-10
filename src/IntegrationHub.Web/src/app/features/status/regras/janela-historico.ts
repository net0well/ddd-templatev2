import { HistoricoSessao } from './historico-sessao';

// O tempo que as verificações guardadas cobrem, para os títulos do gráfico e do histórico: "últimos 30 min desta aba",
// "última hora desta aba", "últimas 10 h desta aba".
export function janelaHistorico(intervaloSegundos: number): string {
  const minutos = Math.floor((HistoricoSessao.limite * intervaloSegundos) / 60);
  const horas = Math.floor(minutos / 60);
  const resto = minutos % 60;

  const janela =
    horas === 0 || (horas === 1 && resto > 0)
      ? `últimos ${minutos} min`
      : horas === 1
        ? 'última hora'
        : resto === 0
          ? `últimas ${horas} h`
          : `últimas ${horas} h ${resto} min`;

  return `${janela} desta aba`;
}
