import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatButton } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormField, MatLabel, MatPrefix } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatProgressBar } from '@angular/material/progress-bar';
import { Router } from '@angular/router';
import { Subject, catchError, debounceTime, filter, map, of, switchMap } from 'rxjs';
import { CartaoAvisoComponent } from '../../../shared/cartao-aviso/cartao-aviso.component';
import { Pagina } from '../../../shared/paginador/pagina';
import { PaginadorComponent } from '../../../shared/paginador/paginador.component';
import { ProblemaApi } from '../../../shared/regras/problema-api';
import { TabelaUsuariosComponent } from '../componentes/tabela-usuarios.component';
import { UsuarioResumo } from '../dados/usuario';
import { UsuariosService } from '../dados/usuarios.service';
import { abrirCriarUsuario } from '../dialogos/dialogo-criar-usuario.component';
import { mensagemDaFalhaNaLista } from '../regras/mensagens-usuario';

const esperaDaBuscaMs = 300;

@Component({
  imports: [
    CartaoAvisoComponent,
    MatButton,
    MatFormField,
    MatIcon,
    MatInput,
    MatLabel,
    MatPrefix,
    MatProgressBar,
    PaginadorComponent,
    TabelaUsuariosComponent,
  ],
  selector: 'ih-pagina-usuarios',
  styleUrl: './pagina-usuarios.component.scss',
  templateUrl: './pagina-usuarios.component.html',
})
export class PaginaUsuariosComponent {
  private readonly usuariosService = inject(UsuariosService);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly digitacao = new Subject<string>();
  private readonly tentativa = signal(0);
  // O texto vai à Api só depois de uma pausa na digitação.
  private readonly busca = toSignal(
    this.digitacao.pipe(
      debounceTime(esperaDaBuscaMs),
      map((texto) => texto.trim()),
    ),
    { initialValue: '' },
  );

  // Outra busca volta à página 1.
  protected readonly pagina = linkedSignal({ source: this.busca, computation: () => 1 });
  protected readonly carregando = signal(false);
  protected readonly lista = signal<Pagina<UsuarioResumo> | null>(null);
  protected readonly falha = signal<string | null>(null);

  // Uma consulta por busca, página ou tentativa; a que chega durante outra em andamento cancela a anterior. A lista
  // anterior fica na tela até a resposta.
  constructor() {
    toObservable(computed(() => ({ busca: this.busca(), pagina: this.pagina(), tentativa: this.tentativa() })))
      .pipe(
        switchMap(({ busca, pagina }) => {
          this.carregando.set(true);
          return this.usuariosService.listar(busca, pagina).pipe(
            map((lista) => ({ lista, problema: null })),
            catchError((problema: ProblemaApi) => of({ lista: null, problema })),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe(({ lista, problema }) => {
        this.carregando.set(false);
        // O papel foi retirado durante a sessão.
        if (problema?.status === 403) {
          void this.router.navigate(['/acesso-negado'], { queryParams: { papel: 'hub.admin' } });
          return;
        }
        this.lista.set(lista);
        this.falha.set(problema ? mensagemDaFalhaNaLista(problema) : null);
      });
  }

  protected buscar(texto: string): void {
    this.digitacao.next(texto);
  }

  // Criado o usuário, a lista recarrega na mesma busca e página.
  protected novoUsuario(): void {
    abrirCriarUsuario(this.dialog)
      .afterClosed()
      .pipe(filter(Boolean))
      .subscribe(() => this.tentarDeNovo());
  }

  protected tentarDeNovo(): void {
    this.tentativa.update((tentativa) => tentativa + 1);
  }
}
