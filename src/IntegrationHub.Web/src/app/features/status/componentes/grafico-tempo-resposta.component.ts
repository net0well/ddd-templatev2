import { Component, computed, input } from '@angular/core';
import { escalaGrafico } from '../regras/escala-grafico';
import { HistoricoSessao } from '../regras/historico-sessao';

// Cores das séries, na ordem das dependências: as mesmas do gráfico aprovado.
const cores = ['#2979ff', '#1de9b6', '#ffc400', '#ff9100', '#651fff', '#00e676', '#00b0ff', '#26a69a'];

@Component({
  selector: 'ih-grafico-tempo-resposta',
  styleUrl: './grafico-tempo-resposta.component.scss',
  templateUrl: './grafico-tempo-resposta.component.html',
})
export class GraficoTempoRespostaComponent {
  readonly historico = input.required<HistoricoSessao>();
  // "últimos 30 min desta aba": o tempo que as verificações guardadas cobrem.
  readonly janela = input.required<string>();

  // A área das linhas vai de 0 a 100 nos dois eixos e estica com o painel; as marcas são posicionadas em percentual.
  protected readonly escala = computed(() =>
    escalaGrafico(this.historico().rotulosDasSeries, this.historico().series, 100, 100),
  );

  protected readonly linhas = computed(() =>
    this.escala().linhas.map((linha, indice) => ({ ...linha, cor: cores[indice % cores.length] })),
  );
}
