import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { MatNavListHarness, MatNavListItemHarness } from '@angular/material/list/testing';
import { Router, RouterLink, provideRouter } from '@angular/router';
import { LinkSessao } from '../sessao/sessao';
import { SessaoService } from '../sessao/sessao.service';
import { MenuLateralComponent } from './menu-lateral.component';

@Component({ template: '' })
class PaginaFalsaComponent {}

describe('MenuLateralComponent', () => {
  let fixture: ComponentFixture<MenuLateralComponent>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'rest', component: PaginaFalsaComponent }]),
      ],
    });
  });

  async function abrirCom(papeis: string[], links: LinkSessao[]): Promise<MatNavListHarness> {
    const carga = TestBed.inject(SessaoService).carregar();
    TestBed.inject(HttpTestingController).expectOne('/bff/sessao').flush({
      login: 'usuario.teste',
      papeis,
      ambiente: 'Development',
      intervaloDeAtualizacaoSegundos: 30,
      links,
    });
    await carga;
    fixture = TestBed.createComponent(MenuLateralComponent);
    return TestbedHarnessEnvironment.loader(fixture).getHarness(MatNavListHarness);
  }

  async function item(menu: MatNavListHarness, titulo: string): Promise<MatNavListItemHarness> {
    const [achado] = await menu.getItems({ title: titulo });
    return achado;
  }

  it('deve mostrar as secoes com o status ativo na rest', async () => {
    await TestBed.inject(Router).navigateByUrl('/rest');
    const menu = await abrirCom(['hub.admin'], [{ nome: 'Grafana', url: 'https://grafana.exemplo.com/d/hub' }]);

    const secoes = await Promise.all(
      (await menu.getItemsGroupedBySubheader()).map(async (secao) => ({
        titulo: secao.heading,
        itens: await Promise.all(secao.items.map((itemDaSecao) => itemDaSecao.getFullText())),
      })),
    );
    const status = await item(menu, 'Status');

    expect(secoes).toEqual([
      { titulo: 'Monitoramento', itens: ['Status'] },
      { titulo: 'Integrações', itens: ['Sincronizações em breve', 'Lotes em breve', 'Exportações em breve'] },
      { titulo: 'Operação', itens: ['Hangfire em breve'] },
      { titulo: 'Administração', itens: ['Usuários', 'Auditoria'] },
      { titulo: 'Ferramentas', itens: ['Swagger', 'Grafana'] },
    ]);
    expect(await status.getHref()).toBe('/rest');
    expect(await status.isActivated()).toBe(true);
    expect(await (await item(menu, 'Usuários')).getHref()).toBe('/usuarios');
    expect(await (await item(menu, 'Auditoria')).getHref()).toBe('/auditoria');
    for (const futuro of ['Sincronizações', 'Lotes', 'Exportações', 'Hangfire']) {
      const emBreve = await item(menu, `${futuro} em breve`);
      expect(await emBreve.isDisabled()).toBe(true);
      expect(await emBreve.getHref()).toBeNull();
    }
  });

  it('deve desabilitar sem endereco as ferramentas usuarios e auditoria para o analista', async () => {
    const menu = await abrirCom(['hub.analista'], [{ nome: 'Painel do Aspire', url: null }]);

    const grupos = await menu.getItemsGroupedBySubheader();
    const titulos = async (titulo: string): Promise<string[]> =>
      Promise.all(grupos.find((grupo) => grupo.heading === titulo)?.items.map((itemDoGrupo) => itemDoGrupo.getFullText()) ?? []);
    const administracao = await titulos('Administração');
    const ferramentas = await titulos('Ferramentas');

    expect(administracao).toEqual(['Usuários', 'Auditoria']);
    expect(ferramentas).toEqual(['Swagger', 'Painel do Aspire']);
    for (const nome of [...administracao, ...ferramentas]) {
      const desabilitado = await item(menu, nome);
      expect(await desabilitado.isDisabled()).toBe(true);
      expect(await desabilitado.getHref()).toBeNull();
      expect(await (await desabilitado.host()).getAttribute('title')).toBe('Disponível para hub.admin');
    }
    const html = (fixture.nativeElement as HTMLElement).innerHTML;
    expect(html).not.toContain('/swagger');
    expect(html).not.toContain('localhost');
    expect(html).not.toContain('/usuarios');
    expect(html).not.toContain('/auditoria');
    expect(await (await item(menu, 'Status')).isDisabled()).toBe(false);
    expect(await (await item(menu, 'Status')).getHref()).toBe('/rest');
  });

  it('deve habilitar as ferramentas com endereco quando for hub admin', async () => {
    const menu = await abrirCom(['hub.admin'], [{ nome: 'Painel do Aspire', url: 'https://localhost:17044/login?t=token' }]);

    const ferramentas = (await menu.getItemsGroupedBySubheader()).at(-1);
    const vistas = await Promise.all(
      ferramentas?.items.map(async (ferramenta) => [
        await ferramenta.getFullText(),
        await ferramenta.isDisabled(),
        await ferramenta.getHref(),
        await (await ferramenta.host()).getAttribute('title'),
      ]) ?? [],
    );

    expect(vistas).toEqual([
      ['Swagger', false, '/swagger', null],
      ['Painel do Aspire', false, 'https://localhost:17044/login?t=token', null],
    ]);
  });

  it('deve abrir o swagger com recarga completa', async () => {
    const menu = await abrirCom(['hub.admin'], []);
    const swagger = await item(menu, 'Swagger');

    const comRouterLink = fixture.debugElement
      .queryAll(By.directive(RouterLink))
      .map((elemento) => (elemento.nativeElement as HTMLElement).getAttribute('href'));

    expect(await swagger.getHref()).toBe('/swagger');
    expect(await (await swagger.host()).getAttribute('target')).toBeNull();
    // Fora do roteador do Angular: sem routerLink, o clique é do navegador, que recarrega a página.
    expect(comRouterLink).toEqual(['/rest', '/usuarios', '/auditoria']);
  });

  it('deve mostrar os links de observabilidade na ordem em nova aba', async () => {
    const menu = await abrirCom(['hub.admin'], [
      { nome: 'Grafana', url: 'https://grafana.exemplo.com/d/hub' },
      { nome: 'Painel do Aspire', url: 'https://localhost:17044/login?t=token' },
    ]);

    const externos = await menu.getItems({ title: /Grafana|Painel do Aspire/ });
    const vistos = await Promise.all(
      externos.map(async (externo) => {
        const host = await externo.host();
        return [await externo.getTitle(), await externo.getHref(), await host.getAttribute('target'), await host.getAttribute('rel')];
      }),
    );
    const semLinks = await abrirDeNovoSemLinks();

    expect(vistos).toEqual([
      ['Grafana', 'https://grafana.exemplo.com/d/hub', '_blank', 'noopener noreferrer'],
      ['Painel do Aspire', 'https://localhost:17044/login?t=token', '_blank', 'noopener noreferrer'],
    ]);
    expect(semLinks).toEqual(['Swagger']);
  });

  async function abrirDeNovoSemLinks(): Promise<string[]> {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    const menu = await abrirCom(['hub.admin'], []);
    const ferramentas = (await menu.getItemsGroupedBySubheader()).at(-1);
    return Promise.all(ferramentas?.items.map((ferramenta) => ferramenta.getFullText()) ?? []);
  }
});
