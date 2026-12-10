import { Component, input } from '@angular/core';

// "erro" (vermelho) ou "atencao" (amarelo).
export type TipoAviso = 'erro' | 'atencao';

// Quadro das páginas de aviso, com a borda e o ícone da cor do tipo; os estilos ficam no styles.scss, porque valem
// também para o conteúdo que a página põe dentro dele.
@Component({
  selector: 'ih-cartao-aviso',
  template: `
    <section class="painel painel-aviso" [class]="'painel-aviso-' + tipo()">
      <div class="painel-corpo">
        <ng-content />
      </div>
    </section>
  `,
})
export class CartaoAvisoComponent {
  readonly tipo = input.required<TipoAviso>();
}
