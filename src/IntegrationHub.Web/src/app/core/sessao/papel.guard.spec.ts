import { HttpClient, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, inject } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { papelGuard } from './papel.guard';
import { SessaoService } from './sessao.service';

// Página protegida que, como a /rest, chama a Api assim que abre.
@Component({ selector: 'ih-pagina-protegida-falsa', template: 'Protegida' })
class PaginaProtegidaFalsaComponent {
  constructor() {
    inject(HttpClient).get('/api/v1/protegida').subscribe();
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
          { path: 'do-admin', canActivate: [papelGuard('hub.admin')], component: PaginaProtegidaFalsaComponent },
          { path: 'do-analista', canActivate: [papelGuard('hub.analista')], component: PaginaProtegidaFalsaComponent },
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

  it('deve mandar para acesso negado com o papel exigido quem nao tem o papel', async () => {
    await entrarCom(['hub.analista']);
    const harness = await RouterTestingHarness.create();

    const pagina = await harness.navigateByUrl('/do-admin');
    const urlDoAdmin = TestBed.inject(Router).url;
    await entrarCom([]);
    await harness.navigateByUrl('/do-analista');

    expect(urlDoAdmin).toBe('/acesso-negado?papel=hub.admin');
    expect(TestBed.inject(Router).url).toBe('/acesso-negado?papel=hub.analista');
    expect(pagina).toBeInstanceOf(AcessoNegadoFalsoComponent);
    expect(harness.routeNativeElement?.textContent).toBe('Acesso negado');
    // A página negada nem abre: nada chega à Api.
    controle.expectNone('/api/v1/protegida');
  });

  it('deve deixar entrar quem tem o papel', async () => {
    await entrarCom(['hub.analista']);
    const harness = await RouterTestingHarness.create();

    const pagina = await harness.navigateByUrl('/do-analista');

    expect(TestBed.inject(Router).url).toBe('/do-analista');
    expect(pagina).toBeInstanceOf(PaginaProtegidaFalsaComponent);
    controle.expectOne('/api/v1/protegida').flush({});
  });
});
