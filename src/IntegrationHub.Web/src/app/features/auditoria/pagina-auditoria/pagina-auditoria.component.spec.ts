import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatDateRangeInputHarness } from '@angular/material/datepicker/testing';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness, MatNativeSelectHarness } from '@angular/material/input/testing';
import { MatProgressBarHarness } from '@angular/material/progress-bar/testing';
import { MatTableHarness } from '@angular/material/table/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { WINDOW_LOCATION } from '../../../core/browser/window-location';
import { csrfInterceptor } from '../../../core/http/csrf.interceptor';
import { sessaoExpiradaInterceptor } from '../../../core/http/sessao-expirada.interceptor';
import { Pagina } from '../../../shared/paginador/pagina';
import { RegistroAuditoria } from '../dados/registro-auditoria';

@Component({ selector: 'ih-acesso-negado-falso', template: '<p>Acesso negado</p>' })
class AcessoNegadoFalsoComponent {}

// Registros de 50 em 50, do mais recente ao mais antigo.
function registros(quantidade: number, primeiro = 1): RegistroAuditoria[] {
  return Array.from({ length: quantidade }, (_, indice) => {
    const numero = primeiro + indice;
    return {
      id: `00000000-0000-7000-8000-${String(numero).padStart(12, '0')}`,
      quando: new Date(Date.UTC(2026, 11, 10, 17, 0, 0) - numero * 60_000).toISOString(),
      acao: 'Desativar',
      objeto: 'Usuario',
      autorNome: 'Mariana Costa',
      alvoId: `00000000-0000-4000-8000-${String(numero).padStart(12, '0')}`,
      alvoNome: `Alvo ${numero}`,
      alvoEmail: `alvo${numero}@exemplo.com`,
      resultado: 'Sucesso',
      camposAlterados: [],
      perfil: null,
      traceId: String(numero).padStart(32, '0'),
    };
  });
}

// Registros do Salesforce com a ação e o objeto dados, um por idCrm.
function doSalesforce(acao: 'Atualizar' | 'Consultar', objeto: RegistroAuditoria['objeto'], ...ids: string[]): RegistroAuditoria[] {
  return ids.map((idCrm, indice) => ({
    ...registros(1, indice + 1)[0],
    acao,
    objeto,
    autorNome: 'Admin Teste',
    alvoId: idCrm,
    alvoNome: null,
    alvoEmail: null,
    camposAlterados: acao === 'Atualizar' ? ['cargo', 'email'] : [],
  }));
}

function pagina(numero: number, itens: RegistroAuditoria[], temProximaPagina: boolean): Pagina<RegistroAuditoria> {
  return { itens, pagina: numero, tamanhoPagina: 50, temProximaPagina };
}

// Os últimos 7 dias para quem abre a página em 10/12/2026: de 04/12 a 10/12, inteiros, em UTC.
const periodoPadrao = 'de=2026-12-04T00:00:00Z&ate=2026-12-11T00:00:00Z';

describe('PaginaAuditoriaComponent', () => {
  let http: HttpTestingController;
  let roteador: RouterTestingHarness;
  let carregador: HarnessLoader;

  beforeEach(async () => {
    // Só a data fica no relógio falso; a espera de quem fez e a detecção de mudança usam o relógio de verdade.
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-12-10T18:00:00Z'));
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor, sessaoExpiradaInterceptor])),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'auditoria', loadChildren: () => import('../auditoria.routes') },
          { path: 'acesso-negado', component: AcessoNegadoFalsoComponent },
        ]),
        { provide: WINDOW_LOCATION, useValue: { assign: vi.fn(), pathname: '/auditoria', search: '' } },
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    roteador = await RouterTestingHarness.create('/auditoria');
    await roteador.fixture.whenStable();
    carregador = TestbedHarnessEnvironment.loader(roteador.fixture);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  function consulta(query: string): TestRequest {
    return http.expectOne(`/api/v1/auditoria?${query}`);
  }

  async function responder(pedido: TestRequest, corpo: Pagina<RegistroAuditoria>): Promise<void> {
    pedido.flush(corpo);
    await roteador.fixture.whenStable();
  }

  async function falhar(pedido: TestRequest, status: number, corpo: object | null = null): Promise<void> {
    pedido.flush(corpo, { status, statusText: 'Erro' });
    await roteador.fixture.whenStable();
  }

  async function clicar(texto: RegExp): Promise<void> {
    await (await carregador.getHarness(MatButtonHarness.with({ text: texto }))).click();
  }

  async function acoesDaTabela(): Promise<string[]> {
    const tabelas = await carregador.getAllHarnesses(MatTableHarness);
    if (!tabelas.length) return [];

    return (await tabelas[0].getCellTextByColumnName())['acao'].text.map((acao) => acao.replace(/\s+/g, ' ').trim());
  }

  async function opcoesDeAcao(): Promise<string[]> {
    const opcoes = await (await carregador.getHarness(MatNativeSelectHarness)).getOptions();

    return Promise.all(opcoes.map((opcao) => opcao.getText()));
  }

  async function alvosDaTabela(): Promise<string[]> {
    const tabelas = await carregador.getAllHarnesses(MatTableHarness);
    if (!tabelas.length) return [];

    return (await tabelas[0].getCellTextByColumnName())['alvo'].text.map((alvo) => alvo.replace(/\s+/g, ' ').trim());
  }

  function texto(seletor: string): string | undefined {
    const tela = roteador.routeNativeElement as HTMLElement;

    return tela.querySelector(seletor)?.textContent?.replace(/\s+/g, ' ').trim();
  }

  async function carregando(): Promise<boolean> {
    return (await carregador.getAllHarnesses(MatProgressBarHarness)).length > 0;
  }

  // O navegador dispara "input" e "change" ao escolher uma opção; o harness só dispara "change".
  async function escolherAcao(rotulo: string): Promise<void> {
    const select = await carregador.getHarness(MatNativeSelectHarness);
    await select.selectOptions({ text: rotulo });
    await (await select.host()).dispatchEvent('input');
    await roteador.fixture.whenStable();
  }

  async function digitarQuemFez(nome: string): Promise<void> {
    const campo = await carregador.getHarness(MatFormFieldHarness.with({ floatingLabelText: 'Quem fez' }));
    await (await campo.getControl(MatInputHarness))!.setValue(nome);
    // Quem fez espera 300 ms depois da digitação.
    await new Promise((pronto) => setTimeout(pronto, 350));
    await roteador.fixture.whenStable();
  }

  it('deve mostrar a barra enquanto carrega e depois os registros dos ultimos 7 dias', async () => {
    const pedido = consulta(`${periodoPadrao}&pagina=1&tamanhoPagina=50`);
    const antesDaResposta = await carregando();

    await responder(pedido, pagina(1, registros(50), true));

    expect(antesDaResposta).toBe(true);
    expect(await carregando()).toBe(false);
    expect(texto('h1')).toBe('Auditoria');
    expect(texto('nav.trilha')).toBe('Administração/Auditoria');
    expect(await alvosDaTabela()).toEqual(registros(50).map((registro) => `${registro.alvoNome} ${registro.alvoEmail}`));
    expect(texto('ih-paginador .pagina')).toBe('Página 1');
  });

  it('deve filtrar por periodo acao e quem fez e voltar a pagina 1', async () => {
    await responder(consulta(`${periodoPadrao}&pagina=1&tamanhoPagina=50`), pagina(1, registros(50), true));
    await clicar(/Próxima/);
    await responder(consulta(`${periodoPadrao}&pagina=2&tamanhoPagina=50`), pagina(2, registros(9, 51), false));

    await escolherAcao('Desativar');
    await responder(consulta(`${periodoPadrao}&acao=Desativar&pagina=1&tamanhoPagina=50`), pagina(1, registros(50), true));
    const intervalo = await carregador.getHarness(MatDateRangeInputHarness);
    await (await intervalo.getStartInput()).setValue('08/12/2026');
    await roteador.fixture.whenStable();
    await responder(
      consulta('de=2026-12-08T00:00:00Z&ate=2026-12-11T00:00:00Z&acao=Desativar&pagina=1&tamanhoPagina=50'),
      pagina(1, registros(50), true),
    );
    await clicar(/Próxima/);
    await responder(
      consulta('de=2026-12-08T00:00:00Z&ate=2026-12-11T00:00:00Z&acao=Desativar&pagina=2&tamanhoPagina=50'),
      pagina(2, registros(3, 51), false),
    );
    await digitarQuemFez('Mariana');
    await responder(
      consulta('de=2026-12-08T00:00:00Z&ate=2026-12-11T00:00:00Z&acao=Desativar&autor=Mariana&pagina=1&tamanhoPagina=50'),
      pagina(1, registros(2), false),
    );

    expect(await alvosDaTabela()).toEqual(['Alvo 1 alvo1@exemplo.com', 'Alvo 2 alvo2@exemplo.com']);
    expect(texto('ih-paginador .pagina')).toBe('Página 1');
  });

  it('deve pedir so as atualizacoes ao escolher atualizar', async () => {
    await responder(
      consulta(`${periodoPadrao}&pagina=1&tamanhoPagina=50`),
      pagina(1, [...registros(1), ...doSalesforce('Consultar', 'Lead', '00QgL00000m8lSjUAI')], false),
    );

    await escolherAcao('Atualizar');
    await responder(
      consulta(`${periodoPadrao}&acao=Atualizar&pagina=1&tamanhoPagina=50`),
      pagina(1, doSalesforce('Atualizar', 'Contato', '003gL00001MkfZGQAZ', '003gL00001MkfZHQAZ'), false),
    );

    expect(await acoesDaTabela()).toEqual(['Atualizar Campos: cargo, e-mail', 'Atualizar Campos: cargo, e-mail']);
  });

  it('deve oferecer consultar e pedir so as consultas ao escolher consultar', async () => {
    await responder(
      consulta(`${periodoPadrao}&pagina=1&tamanhoPagina=50`),
      pagina(1, [...registros(1), ...doSalesforce('Atualizar', 'Conta', '001gL00002ICAD7QAP')], false),
    );
    const opcoes = await opcoesDeAcao();

    await escolherAcao('Consultar');
    await responder(
      consulta(`${periodoPadrao}&acao=Consultar&pagina=1&tamanhoPagina=50`),
      pagina(1, doSalesforce('Consultar', 'Caso', '500gL00001naJnSQAU'), false),
    );

    expect(opcoes).toContain('Consultar');
    expect(await acoesDaTabela()).toEqual(['Consultar']);
  });

  it('deve mostrar nenhum registro no periodo quando a lista vier vazia', async () => {
    await responder(consulta(`${periodoPadrao}&pagina=1&tamanhoPagina=50`), pagina(1, [], false));

    expect(texto('p.vazio')).toBe('Nenhum registro no período.');
    expect(await carregador.getAllHarnesses(MatTableHarness)).toHaveLength(0);
    expect(texto('ih-paginador')).toBeUndefined();
  });

  it('deve ir a pagina seguinte e voltar pelo paginador', async () => {
    await responder(consulta(`${periodoPadrao}&pagina=1&tamanhoPagina=50`), pagina(1, registros(50), true));

    await clicar(/Próxima/);
    await responder(consulta(`${periodoPadrao}&pagina=2&tamanhoPagina=50`), pagina(2, registros(9, 51), false));
    const naSegunda = { alvos: await alvosDaTabela(), pagina: texto('ih-paginador .pagina') };
    const proximaNaUltima = await (await carregador.getHarness(MatButtonHarness.with({ text: /Próxima/ }))).isDisabled();
    await clicar(/Anterior/);
    await responder(consulta(`${periodoPadrao}&pagina=1&tamanhoPagina=50`), pagina(1, registros(50), true));

    expect(naSegunda).toEqual({
      alvos: registros(9, 51).map((registro) => `${registro.alvoNome} ${registro.alvoEmail}`),
      pagina: 'Página 2',
    });
    expect(proximaNaUltima).toBe(true);
    expect(texto('ih-paginador .pagina')).toBe('Página 1');
  });

  it('deve mostrar que nao foi possivel carregar a auditoria e tentar de novo', async () => {
    await falhar(consulta(`${periodoPadrao}&pagina=1&tamanhoPagina=50`), 500, { status: 500, codigo: 'comum.erro_interno' });
    const aviso = texto('ih-cartao-aviso p span');
    const tabelaComAFalha = await alvosDaTabela();

    await clicar(/Tentar de novo/);
    await responder(consulta(`${periodoPadrao}&pagina=1&tamanhoPagina=50`), pagina(1, registros(3), false));

    expect(aviso).toBe('Não foi possível carregar a auditoria.');
    expect(tabelaComAFalha).toEqual([]);
    expect(texto('ih-cartao-aviso')).toBeUndefined();
    expect(await alvosDaTabela()).toHaveLength(3);
  });

  it('deve levar ao acesso negado quando a api recusar a auditoria', async () => {
    await falhar(consulta(`${periodoPadrao}&pagina=1&tamanhoPagina=50`), 403);

    expect(TestBed.inject(Router).url).toBe('/acesso-negado?papel=hub.admin');
    expect(texto('p')).toBe('Acesso negado');
  });
});
