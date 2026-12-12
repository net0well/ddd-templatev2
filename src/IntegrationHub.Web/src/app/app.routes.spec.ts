import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, Routes, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';
import { WINDOW_LOCATION } from './core/browser/window-location';
import { SessaoService } from './core/sessao/sessao.service';

// Cada rota do app com guard e o papel que ela exige.
const papelDeCadaRota: [string, string][] = [
  ['/rest', 'hub.analista'],
  ['/usuarios', 'hub.admin'],
  ['/usuarios/6f0e8a52-3b1d-4c9e-8a7f-1d2c3b4a5e60', 'hub.admin'],
  ['/auditoria', 'hub.admin'],
];

// Rota do layout que leva o guard de cada caminho: o detalhe de um usuário fica sob o guard de /usuarios.
function rotaDoGuard(caminho: string): string {
  return `/${caminho.split('/')[1]}`;
}

// Resposta sem dados para a página que a rota abriu.
function respostaVazia(url: string): object {
  if (url === '/api/v1/usuarios') return { itens: [], pagina: 1, tamanhoPagina: 20, temProximaPagina: false };
  if (url === '/api/v1/auditoria') return { itens: [], pagina: 1, tamanhoPagina: 50, temProximaPagina: false };

  return {};
}

describe('routes', () => {
  let controle: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(routes),
        { provide: WINDOW_LOCATION, useValue: { assign: vi.fn(), pathname: '/', search: '' } },
      ],
    });
    controle = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => controle.verify());

  async function entrarCom(papeis: string[]): Promise<void> {
    const carga = TestBed.inject(SessaoService).carregar();
    controle.expectOne('/bff/sessao').flush({
      login: 'consulta.teste',
      papeis,
      ambiente: 'Development',
      intervaloDeAtualizacaoSegundos: 30,
      tokenAntiforgery: 'token-do-logout',
      links: [],
    });
    await carga;
  }

  async function abrir(url: string): Promise<HTMLElement> {
    await harness.navigateByUrl(url);
    await harness.fixture.whenStable();
    return harness.routeNativeElement as HTMLElement;
  }

  function url(): string {
    return TestBed.inject(Router).url;
  }

  it('deve abrir a rest para quem tem so hub analista', async () => {
    await entrarCom(['hub.analista']);

    const tela = await abrir('/rest');

    expect(url()).toBe('/rest');
    expect(tela.querySelector('ih-pagina-status')).not.toBeNull();
    // A página de status chega a pedir o status à Api.
    controle.expectOne('/api/v1/status').flush({});
  });

  it('deve negar a rest a quem nao tem papel sem chamar a api', async () => {
    await entrarCom([]);

    const tela = await abrir('/rest');

    expect(url()).toBe('/acesso-negado?papel=hub.analista');
    expect(tela.querySelector('h1')?.textContent).toBe('Acesso negado');
    expect(tela.querySelector('ih-cartao-aviso code')?.textContent).toBe('hub.analista');
    expect(tela.querySelector('ih-pagina-status')).toBeNull();
    controle.expectNone('/api/v1/status');
  });

  it('deve negar usuarios ao analista sem chamar a api', async () => {
    await entrarCom(['hub.analista']);

    const tela = await abrir('/usuarios');

    expect(url()).toBe('/acesso-negado?papel=hub.admin');
    expect(tela.querySelector('h1')?.textContent).toBe('Acesso negado');
    expect(tela.querySelector('ih-cartao-aviso code')?.textContent).toBe('hub.admin');
    expect(tela.querySelector('ih-pagina-usuarios')).toBeNull();
    controle.expectNone((pedido) => pedido.url.startsWith('/api/v1/usuarios'));
  });

  it('deve negar auditoria ao analista sem chamar a api', async () => {
    await entrarCom(['hub.analista']);

    const tela = await abrir('/auditoria');

    expect(url()).toBe('/acesso-negado?papel=hub.admin');
    expect(tela.querySelector('h1')?.textContent).toBe('Acesso negado');
    expect(tela.querySelector('ih-cartao-aviso code')?.textContent).toBe('hub.admin');
    expect(tela.querySelector('ih-pagina-auditoria')).toBeNull();
    controle.expectNone((pedido) => pedido.url.startsWith('/api/v1/auditoria'));
  });

  it('deve declarar o papel de cada rota pelo guard', async () => {
    const filhasDoLayout = routes.find((rota) => rota.loadComponent)?.children ?? [];
    const semGuard = filhasDoLayout.filter((rota) => !rota.canActivate?.length);
    const paginasSemGuard = await Promise.all(
      semGuard.map(async (rota) => {
        const carregadas = (await (rota.loadChildren as () => Promise<{ default: Routes }>)()).default;
        return carregadas.map((filha) => filha.path);
      }),
    );
    const vistas: string[] = [];
    for (const [caminho, papel] of papelDeCadaRota) {
      // Cada caminho é aberto vindo de fora da área dele, como no primeiro acesso.
      await abrir('/acesso-negado');
      await entrarCom([]);
      await abrir(caminho);
      const semPapel = url();
      await entrarCom([papel]);
      await abrir(caminho);
      vistas.push(`${caminho}: sem papel ${semPapel}, com ${papel} ${url()}`);
      // A página aberta pode chamar a Api; aqui só importa a rota.
      controle.match(() => true).forEach((pedido) => pedido.flush(respostaVazia(pedido.request.url)));
    }

    expect(filhasDoLayout.filter((rota) => rota.canActivate?.length).map((rota) => `/${rota.path}`)).toEqual([
      ...new Set(papelDeCadaRota.map(([caminho]) => rotaDoGuard(caminho))),
    ]);
    // Só as páginas de aviso ficam sem guard.
    expect(paginasSemGuard).toEqual([['acesso-negado', '**']]);
    expect(vistas).toEqual(
      papelDeCadaRota.map(([caminho, papel]) => `${caminho}: sem papel /acesso-negado?papel=${papel}, com ${papel} ${caminho}`),
    );
  });
});
