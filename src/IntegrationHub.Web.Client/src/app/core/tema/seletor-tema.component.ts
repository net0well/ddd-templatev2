import { Component, computed, inject } from '@angular/core';
import { MatIconButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatTooltip } from '@angular/material/tooltip';
import { TemaService } from './tema.service';

@Component({
  imports: [MatIconButton, MatIcon, MatTooltip],
  selector: 'ih-seletor-tema',
  template: `
    <button
      matIconButton
      type="button"
      aria-label="Trocar tema"
      [matTooltip]="escuro() ? 'Usar tema claro' : 'Usar tema escuro'"
      (click)="temaService.alternar()"
    >
      <mat-icon fontSet="material-symbols-outlined">{{ escuro() ? 'light_mode' : 'dark_mode' }}</mat-icon>
    </button>
  `,
})
export class SeletorTemaComponent {
  protected readonly temaService = inject(TemaService);
  protected readonly escuro = computed(() => this.temaService.tema() === 'escuro');
}
