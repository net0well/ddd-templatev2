import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { SessaoService } from '../../../core/sessao/sessao.service';
import { AcessoNegadoComponent } from './acesso-negado.component';

describe('AcessoNegadoComponent', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'acesso-negado', component: AcessoNegadoComponent }]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const carga = TestBed.inject(SessaoService).carregar();
    http.expectOne('/bff/sessao').flush({
      login: 'consulta.teste',
      papeis: ['hub.analista'],
      ambiente: 'Development',
      intervaloDeAtualizacaoSegundos: 30,
      tokenAntiforgery: 'token-do-logout',
      links: [],
    });
    await carga;
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  function tela(): HTMLElement {
    return harness.routeNativeElement as HTMLElement;
  }

  function texto(seletor: string): string[] {
    return Array.from(tela().querySelectorAll(seletor)).map((item) => item.textContent?.replace(/\s+/g, ' ').trim() ?? '');
  }

  it('deve mostrar o papel exigido vindo da query', async () => {
    await harness.navigateByUrl('/acesso-negado?papel=hub.admin', AcessoNegadoComponent);

    expect(texto('.trilha')).toEqual(['Acesso']);
    expect(texto('h1')).toEqual(['Acesso negado']);
    // O nome do ícone vem junto no texto do parágrafo.
    expect(texto('ih-cartao-aviso p')).toEqual([
      'lock O usuário consulta.teste não tem o papel hub.admin, necessário para acessar esta página.',
      'Peça o papel ao administrador do Keycloak ou entre com outro usuário.',
    ]);
    expect(texto('ih-cartao-aviso p strong')).toEqual(['consulta.teste']);
    expect(texto('ih-cartao-aviso p code')).toEqual(['hub.admin']);
    expect(tela().querySelector('ih-cartao-aviso .painel-aviso-erro')).not.toBeNull();
    // O login vem da sessão já carregada e o papel, do endereço: a página não chama a Api nem o Bff.
    http.expectNone(() => true);
  });

  it('deve escrever o texto sem papel quando a query nao trouxer um papel do hub', async () => {
    const vistos: string[][] = [];
    for (const url of ['/acesso-negado', '/acesso-negado?papel=hub.outro', '/acesso-negado?papel=%3Cb%3Ehub.admin%3C%2Fb%3E']) {
      await harness.navigateByUrl(url, AcessoNegadoComponent);
      vistos.push([...texto('ih-cartao-aviso p').slice(0, 1), ...texto('ih-cartao-aviso p code')]);
    }

    expect(vistos).toEqual(
      Array(3).fill(['lock O usuário consulta.teste não tem o papel necessário para acessar esta página.']),
    );
    http.expectNone(() => true);
  });

  it('deve sair pelo formulario com o token antiforgery para entrar com outro usuario', async () => {
    await harness.navigateByUrl('/acesso-negado?papel=hub.analista', AcessoNegadoComponent);
    const botao = await TestbedHarnessEnvironment.loader(harness.fixture).getHarness(
      MatButtonHarness.with({ text: /Sair e entrar com outro usuário/ }),
    );
    const envios: { action: string | null; method: string; token: FormDataEntryValue | null }[] = [];
    // O jsdom não navega: o teste guarda o envio do formulário e o cancela.
    const guardarEnvio = (evento: SubmitEvent): void => {
      const formulario = evento.target as HTMLFormElement;
      envios.push({
        action: formulario.getAttribute('action'),
        method: formulario.method,
        token: new FormData(formulario).get('__RequestVerificationToken'),
      });
      evento.preventDefault();
    };
    document.addEventListener('submit', guardarEnvio);

    try {
      await botao.click();
    } finally {
      document.removeEventListener('submit', guardarEnvio);
    }

    expect(await botao.getAppearance()).toBe('filled');
    expect(envios).toEqual([{ action: '/authentication/logout', method: 'post', token: 'token-do-logout' }]);
    // É uma navegação do navegador, não uma chamada do app.
    http.expectNone(() => true);
  });
});
