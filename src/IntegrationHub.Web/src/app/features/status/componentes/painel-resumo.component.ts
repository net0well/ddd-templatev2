import { Component, computed, input } from '@angular/core';
import { HistoricoSessao } from '../regras/historico-sessao';
import { PainelStatus, SituacaoGeral } from '../regras/painel-status';

const classesDaSituacao: Record<SituacaoGeral, string> = {
  operacional: 'situacao-ok',
  degradado: 'situacao-atencao',
  indisponivel: 'situacao-erro',
};

@Component({
  selector: 'ih-painel-resumo',
  styleUrl: './painel-resumo.component.scss',
  templateUrl: './painel-resumo.component.html',
})
export class PainelResumoComponent {
  readonly painel = input.required<PainelStatus>();
  readonly historico = input.required<HistoricoSessao>();

  protected readonly classeDaSituacao = computed(() => classesDaSituacao[this.painel().situacaoGeral]);
}
