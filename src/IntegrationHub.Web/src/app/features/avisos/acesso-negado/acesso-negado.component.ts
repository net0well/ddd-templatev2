import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { ActivatedRoute } from '@angular/router';
import { map } from 'rxjs';
import { SessaoService } from '../../../core/sessao/sessao.service';
import { CartaoAvisoComponent } from '../../../shared/cartao-aviso/cartao-aviso.component';
import { textoAcessoNegado } from '../regras/texto-acesso-negado';

@Component({
  imports: [CartaoAvisoComponent, MatButton, MatIcon],
  selector: 'ih-acesso-negado',
  styleUrl: './acesso-negado.component.scss',
  templateUrl: './acesso-negado.component.html',
})
export class AcessoNegadoComponent {
  private readonly sessaoService = inject(SessaoService);
  // O papel que a página exige vem na query, posto pelo guard do app ou pelo Bff.
  private readonly papel = toSignal(inject(ActivatedRoute).queryParamMap.pipe(map((parametros) => parametros.get('papel'))), {
    initialValue: null,
  });
  protected readonly trechos = computed(() => textoAcessoNegado(this.sessaoService.sessao().login, this.papel()));
  protected readonly tokenAntiforgery = computed(() => this.sessaoService.sessao().tokenAntiforgery);
}
