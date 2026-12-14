import { Component, computed, input } from '@angular/core';
import { formatarDataHoraUtc } from '../../../shared/formatos/formatos';
import { Usuario } from '../dados/usuario';
import { rotuloPerfil, rotuloSituacao } from '../regras/rotulos-usuario';

@Component({
  selector: 'ih-dados-usuario',
  styleUrl: './dados-usuario.component.scss',
  templateUrl: './dados-usuario.component.html',
})
export class DadosUsuarioComponent {
  readonly usuario = input.required<Usuario>();

  protected readonly perfil = computed(() => rotuloPerfil(this.usuario().perfil));
  protected readonly situacao = computed(() => rotuloSituacao(this.usuario().ativo));
  protected readonly criadoEm = computed(() => formatarDataHoraUtc(new Date(this.usuario().criadoEm)));
}
