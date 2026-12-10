import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { SessaoService } from '../../../core/sessao/sessao.service';
import { AcessoNegadoComponent } from './acesso-negado.component';

describe('AcessoNegadoComponent', () => {
  let fixture: ComponentFixture<AcessoNegadoComponent>;
  let carregador: HarnessLoader;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    const carga = TestBed.inject(SessaoService).carregar();
    http.expectOne('/bff/sessao').flush({
      login: 'consulta.teste',
      papeis: ['crm.leitura'],
      ambiente: 'Development',
      intervaloDeAtualizacaoSegundos: 30,
      tokenAntiforgery: 'token-do-logout',
      links: [],
    });
    await carga;
    fixture = TestBed.createComponent(AcessoNegadoComponent);
    carregador = TestbedHarnessEnvironment.loader(fixture);
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  function tela(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function texto(seletor: string): string[] {
    return Array.from(tela().querySelectorAll(seletor)).map((item) => item.textContent?.replace(/\s+/g, ' ').trim() ?? '');
  }

  it('deve mostrar o usuario sem o papel hub admin sem chamar a api', () => {
    expect(texto('.trilha')).toEqual(['Acesso']);
    expect(texto('h1')).toEqual(['Acesso negado']);
    // O nome do ícone vem junto no texto do parágrafo.
    expect(texto('ih-cartao-aviso p')).toEqual([
      'lock O usuário consulta.teste não tem o papel hub.admin, necessário para acessar o IntegrationHub Web.',
      'Peça o papel ao administrador do Keycloak ou entre com outro usuário.',
    ]);
    expect(texto('ih-cartao-aviso p strong')).toEqual(['consulta.teste']);
    expect(texto('ih-cartao-aviso p code')).toEqual(['hub.admin']);
    expect(tela().querySelector('ih-cartao-aviso .painel-aviso-erro')).not.toBeNull();
    // O login vem da sessão já carregada: a página não chama a Api nem o Web.
    http.expectNone(() => true);
  });

  it('deve sair pelo formulario com o token antiforgery para entrar com outro usuario', async () => {
    const botao = await carregador.getHarness(MatButtonHarness.with({ text: /Sair e entrar com outro usuário/ }));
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
