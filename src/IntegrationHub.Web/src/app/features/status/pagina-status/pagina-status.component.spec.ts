import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { WINDOW_LOCATION } from '../../../core/browser/window-location';
import { csrfInterceptor } from '../../../core/http/csrf.interceptor';
import { sessaoExpiradaInterceptor } from '../../../core/http/sessao-expirada.interceptor';
import { SessaoService } from '../../../core/sessao/sessao.service';
import { Dependencia, Status } from '../dados/status';
import { PaginaStatusComponent } from './pagina-status.component';

@Component({ selector: 'ih-outra-pagina', template: '<p>Outra página</p>' })
class OutraPaginaComponent {}

const caminhoDoStatus = '/api/v1/status';

function conectada(nome: string, tempoDeRespostaEmMs: number): Dependencia {
  return { nome, situacao: 'Conectado', tempoDeRespostaEmMs };
}

function comErro(nome: string, tempoDeRespostaEmMs: number): Dependencia {
  return { nome, situacao: 'Erro', tempoDeRespostaEmMs };
}

function status(...dependencias: Dependencia[]): Status {
  return {
    aplicacao: 'IntegrationHub',
    ambiente: 'Production',
    versao: '1.0.0+0de3ba1',
    dataDaVersao: '2026-12-09T21:14:03+00:00',
    dependencias,
    conectores: ['Salesforce'],
  };
}

const tudoConectado = status(conectada('PostgreSQL', 12), conectada('RabbitMQ', 8), conectada('Keycloak', 41));
const rabbitComErro = status(conectada('PostgreSQL', 12), comErro('RabbitMQ', 3002), conectada('Keycloak', 41));

describe('PaginaStatusComponent', () => {
  let http: HttpTestingController;
  let roteador: RouterTestingHarness;
  let carregador: HarnessLoader;
  const location = { assign: vi.fn(), pathname: '/rest', search: '' };

  beforeEach(() => {
    // Só os temporizadores do rxjs (intervalo e limite de 10 s) e a hora ficam no relógio falso; a detecção de mudança
    // do Angular continua no relógio de verdade.
    vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval', 'Date'] });
    vi.setSystemTime(new Date('2026-12-09T23:40:12Z'));
    location.assign.mockReset();
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  // Abre a /rest com a sessão de um hub.admin e o intervalo de atualização vindo de /bff/sessao.
  async function abrir(intervaloSegundos: number): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor, sessaoExpiradaInterceptor])),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'rest', component: PaginaStatusComponent },
          { path: 'outra', component: OutraPaginaComponent },
        ]),
        { provide: WINDOW_LOCATION, useValue: location },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const carga = TestBed.inject(SessaoService).carregar();
    http.expectOne('/bff/sessao').flush({
      login: 'admin.teste',
      papeis: ['hub.admin'],
      ambiente: 'Development',
      intervaloDeAtualizacaoSegundos: intervaloSegundos,
      tokenAntiforgery: 'token-do-logout',
      links: [],
    });
    await carga;
    roteador = await RouterTestingHarness.create('/rest');
    carregador = TestbedHarnessEnvironment.loader(roteador.fixture);
  }

  function consulta(): TestRequest {
    return http.expectOne(caminhoDoStatus);
  }

  async function responder(pedido: TestRequest, corpo: Status): Promise<void> {
    pedido.flush(corpo);
    await roteador.fixture.whenStable();
  }

  async function falhar(pedido: TestRequest): Promise<void> {
    pedido.flush({ title: 'Erro interno', detail: 'NpgsqlException: connection refused' }, { status: 500, statusText: 'Internal Server Error' });
    await roteador.fixture.whenStable();
  }

  function tela(): HTMLElement {
    return roteador.routeNativeElement as HTMLElement;
  }

  function texto(seletor: string): string | undefined {
    return tela().querySelector(seletor)?.textContent?.replace(/\s+/g, ' ').trim();
  }

  function campo(rotulo: string): string | undefined {
    const campos = Array.from(tela().querySelectorAll('.campos > div'));

    return campos.find((item) => item.querySelector('dt')?.textContent?.trim() === rotulo)?.querySelector('dd')?.textContent?.trim();
  }

  async function botaoAtualizar(): Promise<MatButtonHarness> {
    return carregador.getHarness(MatButtonHarness.with({ text: /Atualiz/ }));
  }

  it('deve mostrar a aplicacao o ambiente a versao e a data vindos do status', async () => {
    await abrir(30);
    const pedido = consulta();
    const chamada = [pedido.request.method, pedido.request.headers.get('X-CSRF')];
    // A sessão é do Development; o ambiente do Resumo é o da Api, que veio no status.
    await responder(pedido, {
      ...tudoConectado,
      aplicacao: 'IntegrationHub.Api',
      ambiente: 'Production',
      versao: '2.3.1+5a613dc786a3b2f1',
      dataDaVersao: '2026-12-10T02:30:05-03:00',
    });

    expect(chamada).toEqual(['GET', '1']);
    expect([campo('Aplicação'), campo('Ambiente'), campo('Versão'), campo('Data da versão')]).toEqual([
      'IntegrationHub.Api',
      'Produção (Production)',
      '2.3.1+5a613dc',
      '10/12/2026 05:30:05 UTC',
    ]);
  });

  it('deve consultar na hora e desabilitar o botao quando usar atualizar agora', async () => {
    await abrir(30);
    await responder(consulta(), tudoConectado);
    const botao = await botaoAtualizar();

    vi.advanceTimersByTime(25_000);
    await botao.click();
    // Consultou na hora, sem esperar o intervalo.
    const pedido = consulta();
    const durante = [await botao.isDisabled(), await botao.getText(), tela().querySelector('mat-progress-bar') !== null];
    // Nem outro clique nem o intervalo que vence durante a consulta (aos 30 s, antes do limite de 10 s dela) disparam
    // outra.
    await botao.click();
    vi.advanceTimersByTime(5_000);
    http.expectNone(caminhoDoStatus);
    await responder(pedido, rabbitComErro);
    const depois = [await botao.isDisabled(), await botao.getText(), tela().querySelector('mat-progress-bar') !== null];

    // O nome do ícone vem junto no texto do botão.
    expect(durante).toEqual([true, 'refreshAtualizando...', true]);
    expect(depois).toEqual([false, 'refreshAtualizar agora', false]);
    expect(texto('.verificacao')).toBe('Última verificação: 09/12/2026 23:40:42 UTC Atualização automática a cada 30 s');
    expect(texto('.aviso')).toBe('report_problem1 dependência com erro: RabbitMQ.');
    expect(campo('Verificações na sessão')).toBe('2 (desde 23:40:12 UTC)');
    // A página não recarregou.
    expect(location.assign).not.toHaveBeenCalled();
  });

  it('deve consultar a cada intervalo e parar ao sair da pagina', async () => {
    await abrir(5);
    await responder(consulta(), tudoConectado);

    vi.advanceTimersByTime(4_999);
    http.expectNone(caminhoDoStatus);
    vi.advanceTimersByTime(1);
    await responder(consulta(), tudoConectado);
    vi.advanceTimersByTime(5_000);
    const emAndamento = consulta();
    await roteador.fixture.whenStable();
    const naPagina = [texto('.verificacao'), campo('Verificações na sessão')];

    await roteador.navigateByUrl('/outra');
    vi.advanceTimersByTime(60_000);
    http.expectNone(caminhoDoStatus);

    // O intervalo vem de /bff/sessao.
    expect(naPagina).toEqual([
      'Última verificação: 09/12/2026 23:40:17 UTC Atualização automática a cada 5 s',
      '2 (desde 23:40:12 UTC)',
    ]);
    // Fora da página, a consulta em andamento é cancelada e nenhuma outra começa.
    expect(emAndamento.cancelled).toBe(true);
    expect(texto('p')).toBe('Outra página');
    expect(location.assign).not.toHaveBeenCalled();
  });

  it('deve mostrar o aviso da api indisponivel com o intervalo quando a consulta falhar', async () => {
    await abrir(30);
    await falhar(consulta());
    const com500 = {
      aviso: texto('.aviso'),
      erro: tela().querySelector('.aviso')?.classList.contains('aviso-erro'),
      verificacao: texto('.verificacao'),
      situacao: campo('Situação geral'),
      botao: await (await botaoAtualizar()).isDisabled(),
    };

    // A próxima fica sem resposta: com 10 s, conta como Api indisponível.
    vi.advanceTimersByTime(30_000);
    const semResposta = consulta();
    vi.advanceTimersByTime(10_000);
    await roteador.fixture.whenStable();

    expect(com500).toEqual({
      aviso: 'error_outlineNão foi possível consultar a Api. Nova tentativa em 30 s.',
      erro: true,
      verificacao: 'Última verificação: 09/12/2026 23:40:12 UTC Atualização automática a cada 30 s',
      situacao: 'Indisponível',
      botao: false,
    });
    expect(semResposta.cancelled).toBe(true);
    expect(texto('.aviso')).toBe('error_outlineNão foi possível consultar a Api. Nova tentativa em 30 s.');
    expect(texto('.verificacao')).toBe('Última verificação: 09/12/2026 23:40:52 UTC Atualização automática a cada 30 s');
    expect(texto('.vazio')).toBe('Sem dados: a Api não respondeu na última verificação.');
    // Sem pilha nem mensagem interna.
    expect(tela().textContent).not.toMatch(/Erro interno|NpgsqlException|Internal Server Error|Http failure/);
  });

  it('deve voltar a mostrar o status quando a api responder depois de uma falha', async () => {
    await abrir(30);
    await falhar(consulta());
    const comFalha = texto('.aviso');

    vi.advanceTimersByTime(30_000);
    await responder(consulta(), tudoConectado);
    const linhas = Array.from(tela().querySelectorAll('ih-tabela-dependencias tbody tr')).map(
      (linha) => linha.querySelector('td')?.textContent?.trim(),
    );

    expect(comFalha).toBe('error_outlineNão foi possível consultar a Api. Nova tentativa em 30 s.');
    expect(tela().querySelector('.aviso')).toBeNull();
    expect([campo('Aplicação'), campo('Situação geral'), campo('Dependências')]).toEqual([
      'IntegrationHub',
      'Operacional',
      '3 de 3 conectadas',
    ]);
    expect(linhas).toEqual(['PostgreSQL', 'RabbitMQ', 'Keycloak']);
    expect(campo('Disponibilidade na sessão')).toBe('50% (1 de 2 verificações)');
    expect(texto('ih-grafico-tempo-resposta .painel-titulo')).toBe('Tempo de resposta (ms) · últimos 30 min desta aba');
    expect(texto('ih-historico-verificacoes .painel-titulo')).toBe('Histórico das verificações · últimos 30 min desta aba');
  });

  it('deve usar o harness do botao para atualizar agora', async () => {
    await abrir(30);
    await responder(consulta(), tudoConectado);
    const botao = await botaoAtualizar();
    const antes = [await botao.getAppearance(), await botao.isDisabled(), await botao.getText()];

    await botao.click();
    const durante = [await botao.isDisabled(), await botao.getText()];
    await responder(consulta(), tudoConectado);
    const depois = [await botao.isDisabled(), await botao.getText()];

    expect(antes).toEqual(['outlined', false, 'refreshAtualizar agora']);
    expect(durante).toEqual([true, 'refreshAtualizando...']);
    expect(depois).toEqual([false, 'refreshAtualizar agora']);
    expect(campo('Verificações na sessão')).toBe('2 (desde 23:40:12 UTC)');
  });
});
