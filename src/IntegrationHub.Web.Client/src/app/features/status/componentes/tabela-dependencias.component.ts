import { Component, computed, input } from '@angular/core';
import { HistoricoSessao } from '../regras/historico-sessao';
import { PainelStatus } from '../regras/painel-status';

@Component({
  selector: 'ih-tabela-dependencias',
  styleUrl: './tabela-dependencias.component.scss',
  templateUrl: './tabela-dependencias.component.html',
})
export class TabelaDependenciasComponent {
  readonly painel = input.required<PainelStatus>();
  readonly historico = input.required<HistoricoSessao>();

  // Cada linha da verificação atual com a disponibilidade da dependência na sessão.
  protected readonly linhas = computed(() =>
    this.painel().dependencias.map((linha) => ({
      ...linha,
      disponibilidade: this.historico().disponibilidadeDe(linha.nome),
    })),
  );
}
