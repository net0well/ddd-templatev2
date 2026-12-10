import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { WINDOW_LOCATION } from '../../../core/browser/window-location';
import { csrfInterceptor } from '../../../core/http/csrf.interceptor';
import { sessaoExpiradaInterceptor } from '../../../core/http/sessao-expirada.interceptor';
import { ResultadoConsulta, Status } from './status';
import { StatusService } from './status.service';

const statusComData: Status = {
  aplicacao: 'IntegrationHub',
  ambiente: 'Production',
  versao: '1.0.0+0de3ba1',
  dataDaVersao: '2026-12-09T21:14:03+00:00',
  dependencias: [
    { nome: 'PostgreSQL', situacao: 'Conectado', tempoDeRespostaEmMs: 12 },
    { nome: 'RabbitMQ', situacao: 'Erro', tempoDeRespostaEmMs: 3002 },
  ],
  conectores: ['Salesforce'],
};

const statusSemData: Status = {
  aplicacao: 'IntegrationHub',
  ambiente: 'Development',
  versao: '',
  dataDaVersao: null,
  dependencias: [],
  conectores: [],
};

describe('StatusService', () => {
  let service: StatusService;
  let http: HttpTestingController;
  const location = { assign: vi.fn(), pathname: '/rest', search: '' };

  beforeEach(() => {
    vi.useFakeTimers();
    location.assign.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor, sessaoExpiradaInterceptor])),
        provideHttpClientTesting(),
        { provide: WINDOW_LOCATION, useValue: location },
      ],
    });
    service = TestBed.inject(StatusService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  // Uma consulta: o que ela devolveu e se terminou.
  function consultar(): { resultados: ResultadoConsulta[]; terminou: () => boolean } {
    const resultados: ResultadoConsulta[] = [];
    let terminou = false;
    service.consultar().subscribe({ next: (resultado) => resultados.push(resultado), complete: () => (terminou = true) });

    return { resultados, terminou: () => terminou };
  }

  it('deve chamar o status da api pelo repasse com x-csrf', () => {
    vi.setSystemTime(new Date('2026-12-09T23:40:12Z'));
    const comData = consultar();
    const pedidoComData = http.expectOne('/api/v1/status');
    pedidoComData.flush(statusComData);
    vi.setSystemTime(new Date('2026-12-09T23:40:42Z'));
    const semData = consultar();
    const pedidoSemData = http.expectOne('/api/v1/status');
    pedidoSemData.flush(statusSemData);

    // O caminho é relativo: a chamada vai ao Web, que a repassa para a Api com o token da sessão.
    expect([pedidoComData.request.method, pedidoComData.request.headers.get('X-CSRF')]).toEqual(['GET', '1']);
    expect(pedidoSemData.request.headers.get('X-CSRF')).toBe('1');
    expect(comData.resultados).toEqual([
      { situacao: 'ok', status: statusComData, verificadoEm: new Date('2026-12-09T23:40:12Z') },
    ]);
    expect(semData.resultados).toEqual([
      { situacao: 'ok', status: statusSemData, verificadoEm: new Date('2026-12-09T23:40:42Z') },
    ]);
  });

  it('deve devolver api indisponivel quando a api falhar ou demorar mais de 10 s', () => {
    vi.setSystemTime(new Date('2026-12-09T23:40:12Z'));
    const com500 = consultar();
    http.expectOne('/api/v1/status').flush({ title: 'Erro interno' }, { status: 500, statusText: 'Internal Server Error' });
    const com403 = consultar();
    http.expectOne('/api/v1/status').flush(null, { status: 403, statusText: 'Forbidden' });
    const semConexao = consultar();
    http.expectOne('/api/v1/status').error(new ProgressEvent('error'));
    const sem200 = consultar();
    http.expectOne('/api/v1/status').flush(statusComData, { status: 203, statusText: 'Non-Authoritative Information' });

    const lenta = consultar();
    const pedidoLento = http.expectOne('/api/v1/status');
    vi.advanceTimersByTime(9_999);
    const antesDos10s = [...lenta.resultados];
    vi.advanceTimersByTime(1);

    const indisponivel = { situacao: 'api-indisponivel', verificadoEm: new Date('2026-12-09T23:40:12Z') };
    expect([com500, com403, semConexao, sem200].map((consulta) => consulta.resultados)).toEqual([
      [indisponivel],
      [indisponivel],
      [indisponivel],
      [indisponivel],
    ]);
    expect(antesDos10s).toEqual([]);
    expect(lenta.resultados).toEqual([
      { situacao: 'api-indisponivel', verificadoEm: new Date('2026-12-09T23:40:22Z') },
    ]);
    // A consulta lenta é cancelada, e não fica esperando a Api.
    expect(pedidoLento.cancelled).toBe(true);
  });

  it('deve devolver api indisponivel quando a api responder 200 sem um status valido', () => {
    vi.setSystemTime(new Date('2026-12-09T23:40:12Z'));
    const semJson = consultar();
    http.expectOne('/api/v1/status').flush('isto não é json');
    const semCampos = consultar();
    http.expectOne('/api/v1/status').flush({});
    const comCampoNulo = consultar();
    http.expectOne('/api/v1/status').flush({ ...statusComData, aplicacao: null });
    const comDependenciaInvalida = consultar();
    http.expectOne('/api/v1/status').flush({ ...statusComData, dependencias: [{ nome: 'RabbitMQ' }] });

    const indisponivel = { situacao: 'api-indisponivel', verificadoEm: new Date('2026-12-09T23:40:12Z') };
    expect([semJson, semCampos, comCampoNulo, comDependenciaInvalida].map((consulta) => consulta.resultados)).toEqual([
      [indisponivel],
      [indisponivel],
      [indisponivel],
      [indisponivel],
    ]);
  });

  it('deve deixar o 401 para o login sem devolver resultado', () => {
    const semSessao = consultar();
    http.expectOne('/api/v1/status').flush(null, { status: 401, statusText: 'Unauthorized' });

    // A sessão acabou: o navegador vai ao login e a tela não mostra o aviso de Api indisponível.
    expect(semSessao.resultados).toEqual([]);
    expect(semSessao.terminou()).toBe(true);
    expect(location.assign).toHaveBeenCalledWith('/authentication/login?returnUrl=%2Frest');
  });
});
