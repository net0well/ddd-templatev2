import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatAnchor, MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, map, of, switchMap } from 'rxjs';
import { CartaoAvisoComponent } from '../../../shared/cartao-aviso/cartao-aviso.component';
import { ProblemaApi } from '../../../shared/regras/problema-api';
import { DadosUsuarioComponent } from '../componentes/dados-usuario.component';
import { Usuario } from '../dados/usuario';
import { UsuariosService } from '../dados/usuarios.service';
import { AcaoUsuario, acoesDisponiveis } from '../regras/acoes-usuario';
import { mensagemDaFalhaNoDetalhe } from '../regras/mensagens-usuario';
import { nomeCompleto } from '../regras/rotulos-usuario';

// Rótulo e ícone do botão de cada ação.
const botoes: Record<AcaoUsuario, { rotulo: string; icone: string }> = {
  editar: { rotulo: 'Editar', icone: 'edit' },
  'trocar-perfil': { rotulo: 'Trocar perfil', icone: 'badge' },
  desativar: { rotulo: 'Desativar', icone: 'person_off' },
  reativar: { rotulo: 'Reativar', icone: 'how_to_reg' },
  'redefinir-senha': { rotulo: 'Redefinir senha', icone: 'key' },
  excluir: { rotulo: 'Excluir', icone: 'delete' },
};

@Component({
  imports: [CartaoAvisoComponent, DadosUsuarioComponent, MatAnchor, MatButton, MatIcon, MatProgressBar, RouterLink],
  selector: 'ih-pagina-usuario',
  styleUrl: './pagina-usuario.component.scss',
  templateUrl: './pagina-usuario.component.html',
})
export class PaginaUsuarioComponent {
  private readonly usuariosService = inject(UsuariosService);
  private readonly router = inject(Router);
  private readonly id = toSignal(inject(ActivatedRoute).paramMap.pipe(map((parametros) => parametros.get('id') ?? '')), {
    initialValue: '',
  });
  private readonly carga = signal(0);

  protected readonly carregando = signal(false);
  protected readonly usuario = signal<Usuario | null>(null);
  protected readonly naoEncontrado = signal(false);
  protected readonly falha = signal<string | null>(null);
  protected readonly nome = computed(() => {
    const usuario = this.usuario();

    return usuario ? nomeCompleto(usuario) : '';
  });
  protected readonly acoes = computed(() => {
    const usuario = this.usuario();

    return usuario ? acoesDisponiveis(usuario).map((acao) => ({ acao, ...botoes[acao] })) : [];
  });

  // Uma consulta por usuário ou nova carga; os dados de antes ficam na tela até a resposta.
  constructor() {
    toObservable(computed(() => ({ id: this.id(), carga: this.carga() })))
      .pipe(
        switchMap(({ id }) => {
          this.carregando.set(true);
          return this.usuariosService.obter(id).pipe(
            map((usuario) => ({ usuario, problema: null })),
            catchError((problema: ProblemaApi) => of({ usuario: null, problema })),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe(({ usuario, problema }) => {
        this.carregando.set(false);
        // O papel foi retirado durante a sessão.
        if (problema?.status === 403) {
          void this.router.navigate(['/acesso-negado'], { queryParams: { papel: 'hub.admin' } });
          return;
        }
        this.naoEncontrado.set(problema?.status === 404);
        this.falha.set(problema && problema.status !== 404 ? mensagemDaFalhaNoDetalhe(problema) : null);
        if (usuario || problema?.status === 404) this.usuario.set(usuario);
      });
  }

  protected tentarDeNovo(): void {
    this.carga.update((carga) => carga + 1);
  }
}
