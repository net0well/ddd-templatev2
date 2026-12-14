import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Observable } from 'rxjs';
import { WINDOW_LOCATION } from '../../../core/browser/window-location';
import { csrfInterceptor } from '../../../core/http/csrf.interceptor';
import { sessaoExpiradaInterceptor } from '../../../core/http/sessao-expirada.interceptor';
import { Pagina } from '../../../shared/paginador/pagina';
import { ProblemaApi } from '../../../shared/regras/problema-api';
import { AuditoriaService } from './auditoria.service';
import { RegistroAuditoria } from './registro-auditoria';

const troca: RegistroAuditoria = {
  id: '01938a52-3b1d-7c9e-8a7f-1d2c3b4a5e60',
  quando: '2026-12-10T15:22:25.123+00:00',
  acao: 'TrocarPerfil',
  objeto: 'Usuario',
  autorNome: 'Admin Teste',
  alvoId: '0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77',
  alvoNome: 'Tatiane Gomes',
  alvoEmail: 'tatiane.gomes@exemplo.com',
  resultado: 'Sucesso',
  camposAlterados: [],
  perfil: 'Administrador',
  traceId: 'f17cf7c75511da9f565c73ad3e62217b',
};

const periodo = { de: '2026-12-04T00:00:00Z', ate: '2026-12-11T00:00:00Z' };

describe('AuditoriaService', () => {
  let service: AuditoriaService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor, sessaoExpiradaInterceptor])),
        provideHttpClientTesting(),
        { provide: WINDOW_LOCATION, useValue: { assign: vi.fn(), pathname: '/auditoria', search: '' } },
      ],
    });
    service = TestBed.inject(AuditoriaService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  // O que a chamada devolveu e o erro que ela deu.
  function chamar<T>(chamada: Observable<T>): { valores: T[]; erros: unknown[] } {
    const valores: T[] = [];
    const erros: unknown[] = [];
    chamada.subscribe({ next: (valor) => valores.push(valor), error: (erro: unknown) => erros.push(erro) });

    return { valores, erros };
  }

  it('deve consultar com o periodo a acao quem fez a pagina e cinquenta por pagina', () => {
    const pagina: Pagina<RegistroAuditoria> = { itens: [troca], pagina: 2, tamanhoPagina: 50, temProximaPagina: true };

    const consulta = chamar(service.listar({ ...periodo, acao: 'TrocarPerfil', autor: '  Admin ' }, 2));
    const pedido = http.expectOne((pedido) => pedido.url === '/api/v1/auditoria');
    const resumo = [pedido.request.method, pedido.request.urlWithParams];
    pedido.flush(pagina);

    // As datas vão com "Z": o "+" de "+00:00" chegaria à Api como espaço.
    expect(resumo).toEqual([
      'GET',
      '/api/v1/auditoria?de=2026-12-04T00:00:00Z&ate=2026-12-11T00:00:00Z&acao=TrocarPerfil&autor=Admin&pagina=2&tamanhoPagina=50',
    ]);
    expect(consulta.valores).toEqual([pagina]);
  });

  it('deve deixar fora da consulta a acao e quem fez quando nao forem escolhidos', () => {
    const vazia: Pagina<RegistroAuditoria> = { itens: [], pagina: 1, tamanhoPagina: 50, temProximaPagina: false };

    const consulta = chamar(service.listar({ ...periodo, acao: null, autor: '   ' }, 1));
    const pedido = http.expectOne((pedido) => pedido.url === '/api/v1/auditoria');
    const url = pedido.request.urlWithParams;
    pedido.flush(vazia);

    expect(url).toBe('/api/v1/auditoria?de=2026-12-04T00:00:00Z&ate=2026-12-11T00:00:00Z&pagina=1&tamanhoPagina=50');
    expect(consulta.valores).toEqual([vazia]);
  });

  it('deve devolver o erro da api como problema', () => {
    const invalido = chamar(service.listar({ de: periodo.ate, ate: periodo.de, acao: null, autor: '' }, 1));
    http.expectOne((pedido) => pedido.url === '/api/v1/auditoria').flush(
      { status: 400, codigo: 'comum.validacao', errors: { de: ['A data inicial deve ser anterior à final.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    const semPapel = chamar(service.listar({ ...periodo, acao: null, autor: '' }, 1));
    http.expectOne((pedido) => pedido.url === '/api/v1/auditoria').flush(null, { status: 403, statusText: 'Forbidden' });
    const semConexao = chamar(service.listar({ ...periodo, acao: null, autor: '' }, 1));
    http.expectOne((pedido) => pedido.url === '/api/v1/auditoria').error(new ProgressEvent('error'));

    expect([invalido, semPapel, semConexao].map((chamada) => chamada.erros)).toEqual<ProblemaApi[][]>([
      [{ status: 400, codigo: 'comum.validacao', erros: { de: ['A data inicial deve ser anterior à final.'] } }],
      [{ status: 403, codigo: null, erros: {} }],
      [{ status: 0, codigo: null, erros: {} }],
    ]);
    expect([invalido, semPapel, semConexao].map((chamada) => chamada.valores)).toEqual([[], [], []]);
  });
});
