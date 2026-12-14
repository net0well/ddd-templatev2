import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { WINDOW_LOCATION } from '../browser/window-location';
import { Sessao } from './sessao';
import { SessaoService } from './sessao.service';

const sessaoDoAdmin: Sessao = {
  login: 'admin.teste',
  papeis: ['hub.admin', 'hub.analista'],
  ambiente: 'Development',
  intervaloDeAtualizacaoSegundos: 30,
  tokenAntiforgery: 'token-do-logout',
  links: [{ nome: 'Painel do Aspire', url: 'https://localhost:17044' }],
};

describe('SessaoService', () => {
  let service: SessaoService;
  let http: HttpTestingController;
  const location = { assign: vi.fn(), pathname: '/rest', search: '' };

  beforeEach(() => {
    location.assign.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: WINDOW_LOCATION, useValue: location },
      ],
    });
    service = TestBed.inject(SessaoService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('deve carregar a sessao do bff', async () => {
    const carga = service.carregar();
    const pedido = http.expectOne('/bff/sessao');
    pedido.flush(sessaoDoAdmin);
    await carga;

    expect(pedido.request.method).toBe('GET');
    expect(service.sessao()).toEqual(sessaoDoAdmin);
    expect(location.assign).not.toHaveBeenCalled();
  });

  it('deve dizer se o usuario tem o papel', async () => {
    const carga = service.carregar();
    http.expectOne('/bff/sessao').flush({ ...sessaoDoAdmin, papeis: ['hub.analista'] });
    await carga;

    expect(service.temPapel('hub.analista')).toBe(true);
    expect(service.temPapel('hub.admin')).toBe(false);
  });

  it('deve levar a pagina de erro do servidor quando a sessao nao carregar', () => {
    void service.carregar();
    http.expectOne('/bff/sessao').flush('falha', { status: 500, statusText: 'Internal Server Error' });

    expect(location.assign).toHaveBeenCalledExactlyOnceWith('/erro');
  });

  it('deve levar a pagina de erro do servidor quando o web nao responder', () => {
    void service.carregar();
    http.expectOne('/bff/sessao').error(new ProgressEvent('error'));

    expect(location.assign).toHaveBeenCalledExactlyOnceWith('/erro');
  });
});
