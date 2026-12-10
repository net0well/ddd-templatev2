import { HttpClient, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, inject } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { papelGuard } from './papel.guard';
import { SessaoService } from './sessao.service';

// Página protegida que, como a /rest, chama a Api assim que abre.
@Component({ selector: 'ih-pagina-protegida-falsa', template: 'Status' })
class PaginaProtegidaFalsaComponent {
  constructor() {
    inject(HttpClient).get('/api/v1/status').subscribe();
  }
}

@Component({ selector: 'ih-acesso-negado-falso', template: 'Acesso negado' })
class AcessoNegadoFalsoComponent {}

describe('papelGuard', () => {
  let controle: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'rest', canActivate: [papelGuard('hub.admin')], component: PaginaProtegidaFalsaComponent },
          { path: 'acesso-negado', component: AcessoNegadoFalsoComponent },
        ]),
      ],
    });
    controle = TestBed.inject(HttpTestingController);
  });

  afterEach(() => controle.verify());

  async function entrarCom(papeis: string[]): Promise<void> {
    const carga = TestBed.inject(SessaoService).carregar();
    controle.expectOne('/bff/sessao').flush({
      login: 'consulta.teste',
      papeis,
      ambiente: 'Development',
      intervaloDeAtualizacaoSegundos: 30,
      links: [],
    });
    await carga;
  }

  it('deve mandar para acesso negado quem nao tem hub admin', async () => {
    await entrarCom(['crm.leitura']);
    const harness = await RouterTestingHarness.create();

    const pagina = await harness.navigateByUrl('/rest');

    expect(TestBed.inject(Router).url).toBe('/acesso-negado');
    expect(pagina).toBeInstanceOf(AcessoNegadoFalsoComponent);
    expect(harness.routeNativeElement?.textContent).toBe('Acesso negado');
    controle.expectNone('/api/v1/status');
  });

  it('deve deixar entrar quem tem hub admin', async () => {
    await entrarCom(['hub.admin']);
    const harness = await RouterTestingHarness.create();

    const pagina = await harness.navigateByUrl('/rest');

    expect(TestBed.inject(Router).url).toBe('/rest');
    expect(pagina).toBeInstanceOf(PaginaProtegidaFalsaComponent);
    controle.expectOne('/api/v1/status').flush({});
  });
});
