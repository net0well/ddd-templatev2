import { Component, input, output } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';

// Páginas sem total: a Api diz só se há uma próxima.
@Component({
  imports: [MatButton, MatIcon],
  selector: 'ih-paginador',
  styleUrl: './paginador.component.scss',
  templateUrl: './paginador.component.html',
})
export class PaginadorComponent {
  readonly pagina = input.required<number>();
  readonly temProximaPagina = input.required<boolean>();
  readonly paginaMudou = output<number>();
}
