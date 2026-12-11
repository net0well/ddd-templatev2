import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { MatProgressBarHarness } from '@angular/material/progress-bar/testing';
import { MatTableHarness } from '@angular/material/table/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { WINDOW_LOCATION } from '../../../core/browser/window-location';
import { csrfInterceptor } from '../../../core/http/csrf.interceptor';
import { sessaoExpiradaInterceptor } from '../../../core/http/sessao-expirada.interceptor';
import { Pagina } from '../../../shared/paginador/pagina';
import { UsuarioResumo } from '../dados/usuario';

@Component({ selector: 'ih-acesso-negado-falso', template: '<p>Acesso negado</p>' })
class AcessoNegadoFalsoComponent {}

function usuarios(quantidade: number, primeiro = 1): UsuarioResumo[] {
  return Array.from({ length: quantidade }, (_, indice) => {
    const numero = primeiro + indice;
    return {
      id: `00000000-0000-4000-8000-${String(numero).padStart(12, '0')}`,
      nome: `Usuário ${numero}`,
      sobrenome: 'Teste',
      email: `usuario${numero}@exemplo.com`,
      perfil: 'Analista',
      ativo: true,
    };
  });
}

function pagina(numero: number, itens: UsuarioResumo[], temProximaPagina: boolean): Pagina<UsuarioResumo> {
  return { itens, pagina: numero, tamanhoPagina: 20, temProximaPagina };
}

describe('PaginaUsuariosComponent', () => {
  let http: HttpTestingController;
  let roteador: RouterTestingHarness;
  let carregador: HarnessLoader;

  beforeEach(async () => {
    // Só os temporizadores e a hora do rxjs (a espera da busca) ficam no relógio falso; a detecção de mudança do Angular
    // continua no relógio de verdade.
    vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval', 'Date'] });
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor, sessaoExpiradaInterceptor])),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'usuarios', loadChildren: () => import('../usuarios.routes') },
          { path: 'acesso-negado', component: AcessoNegadoFalsoComponent },
        ]),
        { provide: WINDOW_LOCATION, useValue: { assign: vi.fn(), pathname: '/usuarios', search: '' } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    roteador = await RouterTestingHarness.create('/usuarios');
    await roteador.fixture.whenStable();
    carregador = TestbedHarnessEnvironment.loader(roteador.fixture);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  function consulta(query: string): TestRequest {
    return http.expectOne(`/api/v1/usuarios?${query}`);
  }

  async function responder(pedido: TestRequest, corpo: Pagina<UsuarioResumo>): Promise<void> {
    pedido.flush(corpo);
    await roteador.fixture.whenStable();
  }

  async function falhar(pedido: TestRequest, status: number, corpo: object | null = null): Promise<void> {
    pedido.flush(corpo, { status, statusText: 'Erro' });
    await roteador.fixture.whenStable();
  }

  async function digitarNaBusca(texto: string): Promise<void> {
    const busca = await carregador.getHarness(MatInputHarness.with({ selector: 'input[type=search]' }));
    await busca.setValue(texto);
  }

  async function esperar(ms: number): Promise<void> {
    vi.advanceTimersByTime(ms);
    await roteador.fixture.whenStable();
  }

  async function clicar(texto: RegExp): Promise<void> {
    const botao = await carregador.getHarness(MatButtonHarness.with({ text: texto }));
    await botao.click();
  }

  async function linhasDaTabela(): Promise<string[]> {
    const tabelas = await carregador.getAllHarnesses(MatTableHarness);
    if (!tabelas.length) return [];

    return (await tabelas[0].getCellTextByColumnName())['nome'].text;
  }

  function texto(seletor: string): string | undefined {
    const tela = roteador.routeNativeElement as HTMLElement;

    return tela.querySelector(seletor)?.textContent?.replace(/\s+/g, ' ').trim();
  }

  async function carregando(): Promise<boolean> {
    return (await carregador.getAllHarnesses(MatProgressBarHarness)).length > 0;
  }

  it('deve mostrar a barra de progresso enquanto carrega e depois os vinte usuarios da primeira pagina', async () => {
    const pedido = consulta('pagina=1&tamanhoPagina=20');
    const antesDaResposta = await carregando();

    await responder(pedido, pagina(1, usuarios(20), true));

    expect(antesDaResposta).toBe(true);
    expect(await carregando()).toBe(false);
    expect(await linhasDaTabela()).toEqual(usuarios(20).map((usuario) => `${usuario.nome} Teste`));
    expect(texto('ih-paginador .pagina')).toBe('Página 1');
  });

  it('deve ir a pagina seguinte e voltar pelo paginador', async () => {
    await responder(consulta('pagina=1&tamanhoPagina=20'), pagina(1, usuarios(20), true));

    await clicar(/Próxima/);
    await responder(consulta('pagina=2&tamanhoPagina=20'), pagina(2, usuarios(5, 21), false));
    const naSegunda = { linhas: await linhasDaTabela(), pagina: texto('ih-paginador .pagina') };
    const proximaNaUltima = await (await carregador.getHarness(MatButtonHarness.with({ text: /Próxima/ }))).isDisabled();
    await clicar(/Anterior/);
    await responder(consulta('pagina=1&tamanhoPagina=20'), pagina(1, usuarios(20), true));

    expect(naSegunda).toEqual({ linhas: usuarios(5, 21).map((usuario) => `${usuario.nome} Teste`), pagina: 'Página 2' });
    expect(proximaNaUltima).toBe(true);
    expect(texto('ih-paginador .pagina')).toBe('Página 1');
  });

  it('deve buscar o texto depois de 300 ms e voltar a pagina 1', async () => {
    await responder(consulta('pagina=1&tamanhoPagina=20'), pagina(1, usuarios(20), true));
    await clicar(/Próxima/);
    await responder(consulta('pagina=2&tamanhoPagina=20'), pagina(2, usuarios(5, 21), false));

    await digitarNaBusca(' consulta ');
    await esperar(299);
    http.expectNone((pedido) => pedido.url === '/api/v1/usuarios');
    await esperar(1);
    await responder(consulta('pagina=1&tamanhoPagina=20&busca=consulta'), pagina(1, usuarios(1, 6), false));

    expect(await linhasDaTabela()).toEqual(['Usuário 6 Teste']);
    expect(texto('ih-paginador .pagina')).toBe('Página 1');
  });

  it('deve mostrar nenhum usuario encontrado quando a busca nao achar ninguem', async () => {
    await responder(consulta('pagina=1&tamanhoPagina=20'), pagina(1, usuarios(20), true));

    await digitarNaBusca('roberta');
    await esperar(300);
    await responder(consulta('pagina=1&tamanhoPagina=20&busca=roberta'), pagina(1, [], false));

    expect(texto('p.vazio')).toBe('Nenhum usuário encontrado.');
    expect(await carregador.getAllHarnesses(MatTableHarness)).toHaveLength(0);
    expect(texto('ih-paginador')).toBeUndefined();
  });

  it('deve mostrar o texto do keycloak e tentar de novo quando a lista falhar', async () => {
    await falhar(consulta('pagina=1&tamanhoPagina=20'), 503, {
      status: 503,
      codigo: 'usuarios.keycloak_indisponivel',
      detail: 'Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.',
    });
    const aviso = texto('ih-cartao-aviso p span');

    await clicar(/Tentar de novo/);
    await responder(consulta('pagina=1&tamanhoPagina=20'), pagina(1, usuarios(20), false));

    expect(aviso).toBe('Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.');
    expect(texto('ih-cartao-aviso')).toBeUndefined();
    expect(await linhasDaTabela()).toHaveLength(20);
  });

  it('deve mostrar que nao foi possivel carregar os usuarios quando a api falhar de outro jeito', async () => {
    await falhar(consulta('pagina=1&tamanhoPagina=20'), 500, { status: 500, codigo: 'comum.erro_interno' });
    const depoisDo500 = texto('ih-cartao-aviso p span');
    await clicar(/Tentar de novo/);
    consulta('pagina=1&tamanhoPagina=20').error(new ProgressEvent('error'));
    await roteador.fixture.whenStable();

    expect(depoisDo500).toBe('Não foi possível carregar os usuários.');
    expect(texto('ih-cartao-aviso p span')).toBe('Não foi possível carregar os usuários.');
    expect(await linhasDaTabela()).toEqual([]);
  });

  it('deve levar ao acesso negado quando a api recusar a lista', async () => {
    await falhar(consulta('pagina=1&tamanhoPagina=20'), 403);

    expect(TestBed.inject(Router).url).toBe('/acesso-negado?papel=hub.admin');
    expect(texto('p')).toBe('Acesso negado');
  });
});
