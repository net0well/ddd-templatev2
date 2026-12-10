import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { HarnessLoader } from '@angular/cdk/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatMenuHarness } from '@angular/material/menu/testing';
import { WINDOW_LOCATION } from '../browser/window-location';
import { SessaoService } from '../sessao/sessao.service';
import { BarraSuperiorComponent } from './barra-superior.component';

describe('BarraSuperiorComponent', () => {
  let fixture: ComponentFixture<BarraSuperiorComponent>;
  let carregador: HarnessLoader;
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
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function abrirCom(login: string, ambiente: string): Promise<void> {
    const carga = TestBed.inject(SessaoService).carregar();
    http.expectOne('/bff/sessao').flush({
      login,
      papeis: [],
      ambiente,
      intervaloDeAtualizacaoSegundos: 30,
      tokenAntiforgery: 'token-do-logout',
      links: [],
    });
    await carga;
    fixture = TestBed.createComponent(BarraSuperiorComponent);
    carregador = TestbedHarnessEnvironment.loader(fixture);
    await fixture.whenStable();
  }

  function texto(seletor: string): string | undefined {
    return (fixture.nativeElement as HTMLElement).querySelector(seletor)?.textContent?.trim();
  }

  it('deve mostrar o selo do ambiente da sessao', async () => {
    const selos: [string, string[]][] = [];
    for (const ambiente of ['Development', 'Production', 'Staging']) {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
      http = TestBed.inject(HttpTestingController);
      await abrirCom('admin.teste', ambiente);
      const selo = (fixture.nativeElement as HTMLElement).querySelector('.ambiente');
      selos.push([selo?.textContent?.trim() ?? '', Array.from(selo?.classList ?? [])]);
    }

    expect(selos).toEqual([
      ['Desenvolvimento', ['ambiente', 'ambiente-dev']],
      ['Produção', ['ambiente', 'ambiente-prd']],
      ['Staging', ['ambiente', 'ambiente-prd']],
    ]);
    expect(texto('.marca')).toBe('IntegrationHub');
    expect(texto('.marca-sub')).toBe('Administração');
  });

  it('deve mostrar o login e o sair', async () => {
    await abrirCom('consulta.teste', 'Development');
    const menuDoUsuario = await carregador.getHarness(MatMenuHarness.with({ triggerText: /consulta\.teste/ }));

    const comOMenuFechado = await menuDoUsuario.isOpen();
    await menuDoUsuario.open();
    const itens = await Promise.all((await menuDoUsuario.getItems()).map((item) => item.getText()));

    expect(texto('.usuario-nome')).toBe('consulta.teste');
    expect(comOMenuFechado).toBe(false);
    // O nome do ícone vem junto no texto do item.
    expect(itens).toEqual(['logoutSair']);
  });

  it('deve sair enviando o formulario de logout com o token antiforgery', async () => {
    await abrirCom('admin.teste', 'Development');
    const menuDoUsuario = await carregador.getHarness(MatMenuHarness.with({ triggerText: /admin\.teste/ }));
    const envios: { action: string | null; method: string; token: FormDataEntryValue | null; botao: string }[] = [];
    // O jsdom não navega: o teste guarda o envio do formulário e o cancela.
    const guardarEnvio = (evento: SubmitEvent): void => {
      const formulario = evento.target as HTMLFormElement;
      envios.push({
        action: formulario.getAttribute('action'),
        method: formulario.method,
        token: new FormData(formulario).get('__RequestVerificationToken'),
        botao: evento.submitter?.textContent?.trim() ?? '',
      });
      evento.preventDefault();
    };
    document.addEventListener('submit', guardarEnvio);

    try {
      await menuDoUsuario.clickItem({ text: /Sair/ });
    } finally {
      document.removeEventListener('submit', guardarEnvio);
    }

    expect(envios).toEqual([
      { action: '/authentication/logout', method: 'post', token: 'token-do-logout', botao: 'logoutSair' },
    ]);
    // É uma navegação do navegador: nada vai pelo HttpClient nem pelo location do app.
    http.expectNone('/authentication/logout');
    expect(location.assign).not.toHaveBeenCalled();
  });

  it('deve pedir para abrir ou fechar o menu', async () => {
    await abrirCom('admin.teste', 'Development');
    const pedidos: true[] = [];
    fixture.componentInstance.alternarMenu.subscribe(() => pedidos.push(true));
    const botao = await carregador.getHarness(MatButtonHarness.with({ selector: '[aria-label="Menu"]' }));

    await botao.click();
    await botao.click();

    expect(pedidos).toHaveLength(2);
  });
});
