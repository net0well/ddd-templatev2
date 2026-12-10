import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { SeletorTemaComponent } from './seletor-tema.component';
import { TemaService } from './tema.service';

const chave = 'integrationhub.tema';

// Tema do sistema operacional, que o navegador informa pelo matchMedia (o jsdom não o tem).
function sistemaCom(escuro: boolean): { trocar(escuro: boolean): void } {
  const ouvintes: ((evento: { matches: boolean }) => void)[] = [];
  const consulta = {
    matches: escuro,
    addEventListener: (_: string, ouvinte: (evento: { matches: boolean }) => void) => ouvintes.push(ouvinte),
  };
  Object.defineProperty(window, 'matchMedia', {
    configurable: true,
    writable: true,
    value: (media: string) => (media === '(prefers-color-scheme: dark)' ? consulta : { matches: false }),
  });

  return {
    trocar: (agoraEscuro: boolean) => {
      consulta.matches = agoraEscuro;
      ouvintes.forEach((ouvinte) => ouvinte({ matches: agoraEscuro }));
    },
  };
}

// Nova visita: app subindo do zero no mesmo navegador.
function novaVisita(): TemaService {
  TestBed.resetTestingModule();
  return TestBed.inject(TemaService);
}

describe('TemaService', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.style.colorScheme = '';
  });

  afterEach(() => vi.restoreAllMocks());

  it('deve usar o tema do sistema quando nao houver escolha guardada', () => {
    const sistema = sistemaCom(true);
    const tema = TestBed.inject(TemaService);

    const comSistemaEscuro = tema.tema();
    sistema.trocar(false);
    const depoisDaTrocaDoSistema = tema.tema();
    sistemaCom(false);
    const comSistemaClaro = novaVisita().tema();

    expect(comSistemaEscuro).toBe('escuro');
    expect(depoisDaTrocaDoSistema).toBe('claro');
    expect(comSistemaClaro).toBe('claro');
    // Sem escolha, o <html> fica com o color-scheme "light dark" do CSS, que segue o sistema.
    expect(document.documentElement.style.colorScheme).toBe('');
    expect(localStorage.getItem(chave)).toBeNull();
  });

  it('deve trocar o tema na hora e guardar a escolha', async () => {
    const sistema = sistemaCom(false);
    const fixture = TestBed.createComponent(SeletorTemaComponent);
    const botao = await TestbedHarnessEnvironment.loader(fixture).getHarness(
      MatButtonHarness.with({ selector: '[aria-label="Trocar tema"]' }),
    );

    await botao.click();
    const depoisDoClique = {
      tema: TestBed.inject(TemaService).tema(),
      colorScheme: document.documentElement.style.colorScheme,
      guardado: localStorage.getItem(chave),
    };
    // A escolha vale mais que o sistema, inclusive quando ele muda.
    sistema.trocar(false);
    const depoisDaTrocaDoSistema = TestBed.inject(TemaService).tema();
    document.documentElement.style.colorScheme = '';
    const proximaVisita = novaVisita().tema();

    expect(depoisDoClique).toEqual({ tema: 'escuro', colorScheme: 'dark', guardado: 'escuro' });
    expect(depoisDaTrocaDoSistema).toBe('escuro');
    expect(proximaVisita).toBe('escuro');
    expect(document.documentElement.style.colorScheme).toBe('dark');
  });

  it('deve trocar o tema mesmo sem acesso ao armazenamento do navegador', () => {
    sistemaCom(true);
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new DOMException('Sem acesso', 'SecurityError');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('Sem acesso', 'SecurityError');
    });
    const tema = TestBed.inject(TemaService);

    const antes = tema.tema();
    tema.alternar();

    expect(antes).toBe('escuro');
    expect(tema.tema()).toBe('claro');
    expect(document.documentElement.style.colorScheme).toBe('light');
  });
});
