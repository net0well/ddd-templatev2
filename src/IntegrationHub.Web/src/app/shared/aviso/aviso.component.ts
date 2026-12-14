import { Component, input } from '@angular/core';
import { MatIcon } from '@angular/material/icon';

// "erro" (vermelho) ou "atencao" (amarelo).
export type TipoAvisoLinha = 'erro' | 'atencao';

// Faixa de aviso com borda, ícone e texto da cor do tipo, no alto de uma página ou de um diálogo.
@Component({
  imports: [MatIcon],
  selector: 'ih-aviso',
  host: { role: 'alert', '[class]': "'aviso-' + tipo()" },
  styles: `
    :host {
      display: flex;
      align-items: flex-start;
      gap: 14px;
      padding: 7px 12px 8px;
      border: 1px solid currentColor;
    }

    :host(.aviso-erro) {
      color: var(--ih-erro);
    }

    :host(.aviso-atencao) {
      color: var(--ih-atencao);
    }

    mat-icon {
      flex: none;
      width: 22px;
      height: 22px;
      font-size: 22px;
    }

    span {
      padding-top: 2px;
      line-height: 1.25;
    }
  `,
  template: `
    <mat-icon fontSet="material-icons-outlined">{{ tipo() === 'erro' ? 'error_outline' : 'report_problem' }}</mat-icon>
    <span><ng-content /></span>
  `,
})
export class AvisoComponent {
  readonly tipo = input.required<TipoAvisoLinha>();
}
