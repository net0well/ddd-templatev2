import { Component, computed, inject } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { SessaoService } from '../../../core/sessao/sessao.service';
import { CartaoAvisoComponent } from '../../../shared/cartao-aviso/cartao-aviso.component';

@Component({
  imports: [CartaoAvisoComponent, MatButton, MatIcon],
  selector: 'ih-acesso-negado',
  styleUrl: './acesso-negado.component.scss',
  templateUrl: './acesso-negado.component.html',
})
export class AcessoNegadoComponent {
  private readonly sessaoService = inject(SessaoService);
  protected readonly login = computed(() => this.sessaoService.sessao().login);
  protected readonly tokenAntiforgery = computed(() => this.sessaoService.sessao().tokenAntiforgery);
}
