import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatProgressBarHarness } from '@angular/material/progress-bar/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { WINDOW_LOCATION } from '../../../core/browser/window-location';
import { csrfInterceptor } from '../../../core/http/csrf.interceptor';
import { sessaoExpiradaInterceptor } from '../../../core/http/sessao-expirada.interceptor';
import { Usuario } from '../dados/usuario';

@Component({ selector: 'ih-acesso-negado-falso', template: '<p>Acesso negado</p>' })
class AcessoNegadoFalsoComponent {}

const id = '6f0e8a52-3b1d-4c9e-8a7f-1d2c3b4a5e60';

const ana: Usuario = {
  id,
  nome: 'Ana',
  sobrenome: 'Souza',
  email: 'ana.souza@exemplo.com',
  perfil: 'Analista',
  ativo: true,
  criadoEm: '2026-12-09T14:21:07Z',
  trocaSenhaPendente: true,
};

describe('PaginaUsuarioComponent', () => {
  let http: HttpTestingController;
  let roteador: RouterTestingHarness;
  let carregador: HarnessLoader;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor, sessaoExpiradaInterceptor])),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'usuarios', loadChildren: () => import('../usuarios.routes') },
          { path: 'acesso-negado', component: AcessoNegadoFalsoComponent },
        ]),
        { provide: WINDOW_LOCATION, useValue: { assign: vi.fn(), pathname: `/usuarios/${id}`, search: '' } },
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    roteador = await RouterTestingHarness.create(`/usuarios/${id}`);
    await roteador.fixture.whenStable();
    carregador = TestbedHarnessEnvironment.loader(roteador.fixture);
  });

  afterEach(() => http.verify());

  function leitura(): TestRequest {
    return http.expectOne({ method: 'GET', url: `/api/v1/usuarios/${id}` });
  }

  async function responder(pedido: TestRequest, corpo: object | null, status = 200): Promise<void> {
    pedido.flush(corpo, { status, statusText: String(status) });
    await roteador.fixture.whenStable();
  }

  function texto(seletor: string): string | undefined {
    const tela = roteador.routeNativeElement as HTMLElement;

    return tela.querySelector(seletor)?.textContent?.replace(/\s+/g, ' ').trim();
  }

  async function acoes(): Promise<string[]> {
    const botoes = await carregador.getAllHarnesses(MatButtonHarness.with({ ancestor: '.acoes' }));

    return Promise.all(botoes.map(async (botao) => (await botao.getText()).replace(/^[a-z_]+/, '')));
  }

  async function carregando(): Promise<boolean> {
    return (await carregador.getAllHarnesses(MatProgressBarHarness)).length > 0;
  }

  async function clicar(texto: RegExp): Promise<void> {
    await (await carregador.getHarness(MatButtonHarness.with({ text: texto }))).click();
  }

  it('deve mostrar a barra enquanto carrega e depois o usuario com as acoes do ativo', async () => {
    const pedido = leitura();
    const antesDaResposta = await carregando();

    await responder(pedido, ana);

    expect(antesDaResposta).toBe(true);
    expect(await carregando()).toBe(false);
    expect(texto('h1')).toBe('Ana Souza');
    expect(texto('nav.trilha')).toBe('Administração/Usuários/Ana Souza');
    expect(await acoes()).toEqual(['Editar', 'Trocar perfil', 'Desativar', 'Redefinir senha', 'Excluir']);
    expect(texto('ih-dados-usuario dd')).toBe('Ana');
  });

  it('deve oferecer reativar no lugar de desativar ao usuario desativado', async () => {
    await responder(leitura(), { ...ana, ativo: false });

    expect(await acoes()).toEqual(['Editar', 'Trocar perfil', 'Reativar', 'Redefinir senha', 'Excluir']);
  });

  it('deve mostrar usuario nao encontrado e voltar para usuarios', async () => {
    await responder(
      leitura(),
      { status: 404, codigo: 'usuarios.usuario_nao_encontrado', detail: 'Usuário não encontrado.' },
      404,
    );
    const aviso = texto('ih-cartao-aviso p span');
    const semDados = texto('ih-dados-usuario');
    const semAcoes = await acoes();

    await clicar(/Voltar para Usuários/);
    await roteador.fixture.whenStable();
    http.expectOne((pedido) => pedido.url === '/api/v1/usuarios').flush({ itens: [], pagina: 1, tamanhoPagina: 20, temProximaPagina: false });

    expect(aviso).toBe('Usuário não encontrado.');
    expect(semDados).toBeUndefined();
    expect(semAcoes).toEqual([]);
    expect(TestBed.inject(Router).url).toBe('/usuarios');
  });

  it('deve mostrar o texto do keycloak e carregar de novo pelo tentar de novo', async () => {
    await responder(leitura(), { status: 503, codigo: 'usuarios.keycloak_indisponivel' }, 503);
    const aviso = texto('ih-cartao-aviso p span');

    await clicar(/Tentar de novo/);
    await responder(leitura(), ana);

    expect(aviso).toBe('Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.');
    expect(texto('ih-cartao-aviso')).toBeUndefined();
    expect(texto('h1')).toBe('Ana Souza');
  });

  it('deve mostrar que nao foi possivel carregar o usuario quando a api falhar de outro jeito', async () => {
    await responder(leitura(), { status: 500, codigo: 'comum.erro_interno' }, 500);

    expect(texto('ih-cartao-aviso p span')).toBe('Não foi possível carregar o usuário.');
    expect(texto('ih-dados-usuario')).toBeUndefined();
  });

  it('deve levar ao acesso negado quando a api recusar o usuario', async () => {
    await responder(leitura(), { status: 403, codigo: 'comum.acesso_negado' }, 403);

    expect(TestBed.inject(Router).url).toBe('/acesso-negado?papel=hub.admin');
    expect(texto('p')).toBe('Acesso negado');
  });
});
