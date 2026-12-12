import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatAnchor, MatButton } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable, catchError, filter, finalize, map, of, switchMap } from 'rxjs';
import { AvisoComponent } from '../../../shared/aviso/aviso.component';
import { CartaoAvisoComponent } from '../../../shared/cartao-aviso/cartao-aviso.component';
import { DadosConfirmacao, confirmar } from '../../../shared/dialogo-confirmacao/dialogo-confirmacao.component';
import { ProblemaApi } from '../../../shared/regras/problema-api';
import { DadosUsuarioComponent } from '../componentes/dados-usuario.component';
import { Usuario } from '../dados/usuario';
import { UsuariosService } from '../dados/usuarios.service';
import { abrirEditarUsuario } from '../dialogos/dialogo-editar-usuario.component';
import { abrirSenhaTemporaria } from '../dialogos/dialogo-senha-temporaria.component';
import { abrirTrocarPerfil } from '../dialogos/dialogo-trocar-perfil.component';
import { AcaoUsuario, acoesDisponiveis } from '../regras/acoes-usuario';
import { mensagemDaFalhaNoDetalhe, mensagemDoErro } from '../regras/mensagens-usuario';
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
  imports: [
    AvisoComponent,
    CartaoAvisoComponent,
    DadosUsuarioComponent,
    MatAnchor,
    MatButton,
    MatIcon,
    MatProgressBar,
    RouterLink,
  ],
  selector: 'ih-pagina-usuario',
  styleUrl: './pagina-usuario.component.scss',
  templateUrl: './pagina-usuario.component.html',
})
export class PaginaUsuarioComponent {
  private readonly usuariosService = inject(UsuariosService);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly avisos = inject(MatSnackBar);
  private readonly id = toSignal(inject(ActivatedRoute).paramMap.pipe(map((parametros) => parametros.get('id') ?? '')), {
    initialValue: '',
  });
  private readonly carga = signal(0);

  protected readonly carregando = signal(false);
  protected readonly usuario = signal<Usuario | null>(null);
  protected readonly naoEncontrado = signal(false);
  protected readonly falha = signal<string | null>(null);
  // Uma ação esperando a Api: os botões ficam desabilitados, como na carga.
  protected readonly agindo = signal(false);
  // Por que a última ação não aconteceu; some na ação seguinte.
  protected readonly recusa = signal<string | null>(null);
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

  protected agir(acao: AcaoUsuario, usuario: Usuario): void {
    this.recusa.set(null);
    const alvo = { nome: nomeCompleto(usuario), email: usuario.email };
    switch (acao) {
      case 'editar':
        abrirEditarUsuario(this.dialog, usuario)
          .afterClosed()
          .pipe(filter(Boolean))
          .subscribe(() => this.concluir('Usuário alterado.'));
        break;
      case 'trocar-perfil':
        abrirTrocarPerfil(this.dialog, usuario)
          .afterClosed()
          .subscribe((fim) => {
            if (fim === true) this.concluir('Perfil alterado.');
            // A recusa das travas fica acima dos dados, como no desativar e no excluir.
            else if (fim) this.recusa.set(mensagemDoErro(fim));
          });
        break;
      case 'desativar':
        this.confirmarAntes(
          {
            titulo: 'Desativar usuário',
            alvo,
            texto: 'O usuário perde o acesso ao hub em até 5 minutos. Dá para reativar depois, com o mesmo perfil.',
            botao: 'Desativar',
            perigo: true,
          },
          () => this.executar(this.usuariosService.desativar(usuario.id), () => this.concluir('Usuário desativado.')),
        );
        break;
      case 'reativar':
        this.executar(this.usuariosService.reativar(usuario.id), () => this.concluir('Usuário reativado.'));
        break;
      case 'redefinir-senha':
        this.confirmarAntes(
          {
            titulo: 'Redefinir senha',
            alvo,
            texto: 'Uma senha temporária nova substitui a atual, e o usuário cria uma senha nova no próximo login.',
            botao: 'Redefinir senha',
            perigo: false,
          },
          // A senha nova vai direto ao diálogo dela, sem ficar na página.
          () =>
            this.executar(this.usuariosService.redefinirSenha(usuario.id), ({ senhaTemporaria }) => {
              abrirSenhaTemporaria(this.dialog, { usuario, senhaTemporaria, perfilAtribuido: true });
              this.concluir('Senha redefinida.');
            }),
        );
        break;
      case 'excluir':
        this.confirmarAntes(
          {
            titulo: 'Excluir usuário',
            alvo,
            texto: 'O usuário é apagado do Keycloak e perde o acesso ao hub. A auditoria guarda o nome e o e-mail dele.',
            aviso: 'Esta ação não tem volta. Para só tirar o acesso, use "Desativar".',
            botao: 'Excluir',
            perigo: true,
          },
          // O aviso continua na lista, para onde a página volta.
          () =>
            this.executar(this.usuariosService.excluir(usuario.id), () => {
              this.avisar('Usuário excluído.');
              void this.router.navigate(['/usuarios']);
            }),
        );
        break;
    }
  }

  private confirmarAntes(dados: DadosConfirmacao, acao: () => void): void {
    confirmar(this.dialog, dados).afterClosed().pipe(filter(Boolean)).subscribe(acao);
  }

  // Em recusa, nada mudou: a tela continua com os dados de antes e mostra o motivo acima do painel.
  private executar<T>(chamada: Observable<T>, depois: (resposta: T) => void): void {
    this.agindo.set(true);
    chamada.pipe(finalize(() => this.agindo.set(false))).subscribe({
      next: depois,
      error: (problema: ProblemaApi) => {
        // O papel foi retirado durante a sessão.
        if (problema.status === 403) {
          void this.router.navigate(['/acesso-negado'], { queryParams: { papel: 'hub.admin' } });
          return;
        }
        this.recusa.set(mensagemDoErro(problema));
      },
    });
  }

  // Depois de cada ação, um aviso curto e o detalhe recarregado.
  private concluir(aviso: string): void {
    this.avisar(aviso);
    this.carga.update((carga) => carga + 1);
  }

  private avisar(aviso: string): void {
    this.avisos.open(aviso, undefined, { duration: 4000 });
  }
}
