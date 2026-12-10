import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { WINDOW_LOCATION } from '../browser/window-location';
import { sessaoExpiradaInterceptor } from './sessao-expirada.interceptor';

describe('sessaoExpiradaInterceptor', () => {
  let http: HttpClient;
  let controle: HttpTestingController;
  const location = { assign: vi.fn(), pathname: '/rest', search: '?aba=historico&de=1' };

  beforeEach(() => {
    location.assign.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([sessaoExpiradaInterceptor])),
        provideHttpClientTesting(),
        { provide: WINDOW_LOCATION, useValue: location },
      ],
    });
    http = TestBed.inject(HttpClient);
    controle = TestBed.inject(HttpTestingController);
  });

  afterEach(() => controle.verify());

  it('deve levar ao login com o caminho atual quando receber 401', () => {
    const recebido = { valor: false, erro: false, fim: false };
    http.get('/api/v1/status').subscribe({
      next: () => (recebido.valor = true),
      error: () => (recebido.erro = true),
      complete: () => (recebido.fim = true),
    });

    controle.expectOne('/api/v1/status').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(location.assign).toHaveBeenCalledExactlyOnceWith(
      '/authentication/login?returnUrl=%2Frest%3Faba%3Dhistorico%26de%3D1',
    );
    // A tela não recebe o erro: o navegador já está indo para o login.
    expect(recebido).toEqual({ valor: false, erro: false, fim: true });
  });

  it('deve repassar as outras falhas para quem chamou', () => {
    const erros: number[] = [];
    for (const status of [403, 500]) {
      http.get(`/api/${status}`).subscribe({
        error: (erro: HttpErrorResponse) => erros.push(erro.status),
      });
      controle.expectOne(`/api/${status}`).flush(null, { status, statusText: 'Falha' });
    }

    expect(erros).toEqual([403, 500]);
    expect(location.assign).not.toHaveBeenCalled();
  });
});
