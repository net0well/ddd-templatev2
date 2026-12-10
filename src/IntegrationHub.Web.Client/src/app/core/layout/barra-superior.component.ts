import { Component, computed, inject, output } from '@angular/core';
import { MatIconButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatMenu, MatMenuItem, MatMenuTrigger } from '@angular/material/menu';
import { MatToolbar } from '@angular/material/toolbar';
import { corAmbiente, rotuloAmbiente } from '../sessao/regras/rotulos-ambiente';
import { SessaoService } from '../sessao/sessao.service';
import { SeletorTemaComponent } from '../tema/seletor-tema.component';

@Component({
  imports: [MatIcon, MatIconButton, MatMenu, MatMenuItem, MatMenuTrigger, MatToolbar, SeletorTemaComponent],
  selector: 'ih-barra-superior',
  styleUrl: './barra-superior.component.scss',
  templateUrl: './barra-superior.component.html',
})
export class BarraSuperiorComponent {
  private readonly sessaoService = inject(SessaoService);
  protected readonly login = computed(() => this.sessaoService.sessao().login);
  protected readonly tokenAntiforgery = computed(() => this.sessaoService.sessao().tokenAntiforgery);
  protected readonly ambiente = computed(() => this.sessaoService.sessao().ambiente);
  protected readonly rotuloAmbiente = computed(() => rotuloAmbiente(this.ambiente()));
  protected readonly corAmbiente = computed(() => corAmbiente(this.ambiente()));

  readonly alternarMenu = output();
}
