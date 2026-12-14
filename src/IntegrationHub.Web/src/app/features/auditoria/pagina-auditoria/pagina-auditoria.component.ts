import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { Router } from '@angular/router';
import { catchError, filter, map, of, switchMap } from 'rxjs';
import { CartaoAvisoComponent } from '../../../shared/cartao-aviso/cartao-aviso.component';
import { Pagina } from '../../../shared/paginador/pagina';
import { PaginadorComponent } from '../../../shared/paginador/paginador.component';
import { ProblemaApi } from '../../../shared/regras/problema-api';
import { FiltrosAuditoriaComponent } from '../componentes/filtros-auditoria.component';
import { TabelaAuditoriaComponent } from '../componentes/tabela-auditoria.component';
import { AuditoriaService } from '../dados/auditoria.service';
import { FiltroAuditoria, RegistroAuditoria } from '../dados/registro-auditoria';
import { periodoPadrao } from '../regras/periodo-auditoria';

@Component({
  imports: [
    CartaoAvisoComponent,
    FiltrosAuditoriaComponent,
    MatButton,
    MatIcon,
    MatProgressBar,
    PaginadorComponent,
    TabelaAuditoriaComponent,
  ],
  selector: 'ih-pagina-auditoria',
  styleUrl: './pagina-auditoria.component.scss',
  templateUrl: './pagina-auditoria.component.html',
})
export class PaginaAuditoriaComponent {
  private readonly auditoriaService = inject(AuditoriaService);
  private readonly router = inject(Router);
  private readonly tentativa = signal(0);
  // Chega dos filtros ao abrir a página e a cada mudança.
  private readonly filtro = signal<FiltroAuditoria | null>(null);

  // Os últimos 7 dias, contando hoje em UTC.
  protected readonly padrao = periodoPadrao(new Date());
  // Outro filtro volta à página 1.
  protected readonly pagina = linkedSignal({ source: this.filtro, computation: () => 1 });
  protected readonly carregando = signal(false);
  protected readonly lista = signal<Pagina<RegistroAuditoria> | null>(null);
  protected readonly falha = signal(false);

  // Uma consulta por filtro, página ou tentativa; a que chega durante outra em andamento cancela a anterior. A lista
  // anterior fica na tela até a resposta.
  constructor() {
    toObservable(
      computed(() => {
        const filtro = this.filtro();

        return filtro && { filtro, pagina: this.pagina(), tentativa: this.tentativa() };
      }),
    )
      .pipe(
        filter((consulta) => consulta !== null),
        switchMap(({ filtro, pagina }) => {
          this.carregando.set(true);
          return this.auditoriaService.listar(filtro, pagina).pipe(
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
        this.falha.set(problema !== null);
      });
  }

  protected filtrar(filtro: FiltroAuditoria): void {
    this.filtro.set(filtro);
  }

  protected tentarDeNovo(): void {
    this.tentativa.update((tentativa) => tentativa + 1);
  }
}
