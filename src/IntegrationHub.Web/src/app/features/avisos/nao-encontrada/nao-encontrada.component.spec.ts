import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { Title } from '@angular/platform-browser';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { NaoEncontradaComponent } from './nao-encontrada.component';

@Component({ selector: 'ih-status-falso', template: '<p>Status</p>' })
class StatusFalsoComponent {}

describe('NaoEncontradaComponent', () => {
  let roteador: RouterTestingHarness;
  let carregador: HarnessLoader;

  beforeEach(async () => {
    // As rotas de verdade da área de avisos, com a /rest no lugar da página de status. O acesso negado lê a sessão.
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'rest', component: StatusFalsoComponent },
          { path: '', loadChildren: () => import('../avisos.routes') },
        ]),
      ],
    });
    roteador = await RouterTestingHarness.create();
    carregador = TestbedHarnessEnvironment.loader(roteador.fixture);
  });

  function textos(seletor: string): string[] {
    return Array.from((roteador.routeNativeElement as HTMLElement).querySelectorAll(seletor)).map(
      (item) => item.textContent?.replace(/\s+/g, ' ').trim() ?? '',
    );
  }

  it('deve mostrar pagina nao encontrada com voltar para o status', async () => {
    const pagina = await roteador.navigateByUrl('/qualquer-coisa', NaoEncontradaComponent);
    const titulo = TestBed.inject(Title).getTitle();
    const naPagina = {
      h1: textos('h1'),
      paragrafos: textos('ih-cartao-aviso p'),
      atencao: (roteador.routeNativeElement as HTMLElement).querySelector('ih-cartao-aviso .painel-aviso-atencao') !== null,
    };
    const voltar = await carregador.getHarness(MatButtonHarness.with({ text: /Voltar para o status/ }));

    await voltar.click();
    await roteador.fixture.whenStable();

    expect(pagina).toBeInstanceOf(NaoEncontradaComponent);
    expect(titulo).toBe('Página não encontrada · IntegrationHub');
    // O nome do ícone vem junto no texto do parágrafo.
    expect(naPagina).toEqual({
      h1: ['Página não encontrada'],
      paragrafos: ['search_off O endereço aberto não existe no IntegrationHub Web.'],
      atencao: true,
    });
    expect(TestBed.inject(Router).url).toBe('/rest');
    expect(textos('p')).toEqual(['Status']);
  });

  it('deve manter o acesso negado na rota dele', async () => {
    await roteador.navigateByUrl('/nao-encontrada', NaoEncontradaComponent);
    const daNaoEncontrada = TestBed.inject(Title).getTitle();
    await roteador.navigateByUrl('/acesso-negado');

    expect(daNaoEncontrada).toBe('Página não encontrada · IntegrationHub');
    expect(TestBed.inject(Title).getTitle()).toBe('Acesso negado · IntegrationHub');
  });
});
