import { Component, computed, input } from '@angular/core';
import { HistoricoSessao, SituacaoCelula } from '../regras/historico-sessao';

const classesDaCelula: Record<SituacaoCelula, string> = {
  conectado: 'celula-ok',
  erro: 'celula-erro',
  'sem-resposta': 'celula-sem',
};

@Component({
  selector: 'ih-historico-verificacoes',
  styleUrl: './historico-verificacoes.component.scss',
  templateUrl: './historico-verificacoes.component.html',
})
export class HistoricoVerificacoesComponent {
  readonly historico = input.required<HistoricoSessao>();
  // "últimos 30 min desta aba": o tempo que as verificações guardadas cobrem.
  readonly janela = input.required<string>();

  protected readonly linhas = computed(() =>
    this.historico().dependencias.map((dependencia) => ({
      dependencia,
      celulas: this.historico()
        .celulas(dependencia)
        .map((celula) => classesDaCelula[celula]),
    })),
  );

  // O eixo tem as mesmas colunas das células: cada hora fica sob a sua verificação, e "agora" vai da primeira coluna até
  // a mais recente, para terminar sob ela e, quando não cabe à esquerda, começar na borda do painel.
  protected readonly marcas = computed(() => {
    const ultima = this.historico().quantidade - 1;

    return this.historico().marcasDoEixo.map((marca) => ({
      ...marca,
      coluna: marca.posicao === ultima ? `1 / ${marca.posicao + 2}` : `${marca.posicao + 1}`,
    }));
  });
}
