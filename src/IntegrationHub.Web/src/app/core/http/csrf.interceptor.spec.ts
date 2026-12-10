import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { csrfInterceptor } from './csrf.interceptor';

describe('csrfInterceptor', () => {
  let http: HttpClient;
  let controle: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([csrfInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    controle = TestBed.inject(HttpTestingController);
  });

  afterEach(() => controle.verify());

  it('deve mandar o x-csrf nas chamadas para o proprio web', () => {
    http.get('/api/v1/status').subscribe();
    http.get('/bff/sessao').subscribe();

    for (const url of ['/api/v1/status', '/bff/sessao']) {
      const pedido = controle.expectOne(url);
      expect(pedido.request.headers.get('X-CSRF')).toBe('1');
      pedido.flush({});
    }
  });

  it('deve nao mandar o x-csrf para outros enderecos', () => {
    const outros = [
      'https://grafana.exemplo.com/api/dashboards',
      '//outro.exemplo.com/api/v1/status',
      'api/v1/status',
      '/apis/v1/status',
      '/swagger/v1/swagger.json',
      '/authentication/login',
      // O logout é um formulário do navegador, protegido pelo token antiforgery.
      '/authentication/logout',
    ];
    for (const url of outros) http.get(url).subscribe();

    for (const url of outros) {
      const pedido = controle.expectOne(url);
      expect(pedido.request.headers.has('X-CSRF')).toBe(false);
      pedido.flush({});
    }
  });
});
