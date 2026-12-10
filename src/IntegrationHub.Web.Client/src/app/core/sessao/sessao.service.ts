import { HttpClient } from '@angular/common/http';
import { Service, inject, signal } from '@angular/core';
import { WINDOW_LOCATION } from '../browser/window-location';
import { Sessao } from './sessao';

// Vazia só até a carga, que termina antes da primeira tela.
const sessaoVazia: Sessao = { login: '', papeis: [], ambiente: '', intervaloDeAtualizacaoSegundos: 0, links: [] };

@Service()
export class SessaoService {
  private readonly http = inject(HttpClient);
  private readonly location = inject(WINDOW_LOCATION);
  private readonly sessaoAtual = signal(sessaoVazia);

  readonly sessao = this.sessaoAtual.asReadonly();

  // Carregada uma vez na subida do app. Sem sessão (401), quem leva ao login é o interceptor; outra falha leva à página
  // de erro do servidor. Nos dois casos a promessa não termina, porque o navegador sai do app.
  carregar(): Promise<void> {
    return new Promise((resolve) => {
      this.http.get<Sessao>('/bff/sessao').subscribe({
        next: (sessao) => {
          this.sessaoAtual.set(sessao);
          resolve();
        },
        error: () => this.location.assign('/erro'),
      });
    });
  }

  // Sai do Web e leva o navegador ao logout do Keycloak, que o traz de volta ao login.
  sair(): void {
    this.http.post<{ url: string }>('/authentication/logout', null).subscribe({
      next: (logout) => this.location.assign(logout.url),
      error: () => this.location.assign('/erro'),
    });
  }

  temPapel(papel: string): boolean {
    return this.sessao().papeis.includes(papel);
  }
}
