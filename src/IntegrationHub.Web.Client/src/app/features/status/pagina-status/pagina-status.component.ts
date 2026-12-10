import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { finalize, interval } from 'rxjs';
import { SessaoService } from '../../../core/sessao/sessao.service';
import { GraficoTempoRespostaComponent } from '../componentes/grafico-tempo-resposta.component';
import { HistoricoVerificacoesComponent } from '../componentes/historico-verificacoes.component';
import { PainelResumoComponent } from '../componentes/painel-resumo.component';
import { TabelaDependenciasComponent } from '../componentes/tabela-dependencias.component';
import { ResultadoConsulta } from '../dados/status';
import { StatusService } from '../dados/status.service';
import { HistoricoSessao } from '../regras/historico-sessao';
import { janelaHistorico } from '../regras/janela-historico';
import { PainelStatus } from '../regras/painel-status';

@Component({
  imports: [
    GraficoTempoRespostaComponent,
    HistoricoVerificacoesComponent,
    MatButton,
    MatIcon,
    MatProgressBar,
    PainelResumoComponent,
    TabelaDependenciasComponent,
  ],
  selector: 'ih-pagina-status',
  styleUrl: './pagina-status.component.scss',
  templateUrl: './pagina-status.component.html',
})
export class PaginaStatusComponent {
  private readonly statusService = inject(StatusService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly intervaloSegundos = inject(SessaoService).sessao().intervaloDeAtualizacaoSegundos;
  private readonly ultima = signal<ResultadoConsulta | null>(null);

  // Cada aba tem o seu histórico, que recomeça quando a página é recarregada.
  protected readonly historico = signal(new HistoricoSessao());
  protected readonly consultando = signal(false);
  protected readonly painel = computed(() => {
    const ultima = this.ultima();

    return ultima ? new PainelStatus(ultima, this.intervaloSegundos) : null;
  });
  protected readonly janela = janelaHistorico(this.intervaloSegundos);

  // Consulta ao abrir e a cada intervalo da sessão, até sair da página.
  constructor() {
    this.atualizar();
    interval(this.intervaloSegundos * 1000)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.atualizar());
  }

  // Uma consulta por vez: o clique ou o intervalo que chega durante uma consulta em andamento não começa outra. Ao sair
  // da página, a consulta em andamento é cancelada.
  protected atualizar(): void {
    if (this.consultando()) return;

    this.consultando.set(true);
    this.statusService
      .consultar()
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.consultando.set(false)),
      )
      .subscribe((resultado) => {
        this.historico.update((historico) => historico.registrar(resultado));
        this.ultima.set(resultado);
      });
  }
}
