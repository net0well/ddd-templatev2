import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationInitStatus } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { AppComponent } from './app';
import { appConfig } from './app.config';
import { WINDOW_LOCATION } from './core/browser/window-location';

describe('AppComponent', () => {
  it('deve subir com a sessao e mostrar o layout na rest', async () => {
    TestBed.configureTestingModule({
      providers: [
        ...appConfig.providers,
        provideHttpClientTesting(),
        { provide: WINDOW_LOCATION, useValue: { assign: vi.fn(), pathname: '/', search: '' } },
      ],
    });
    const inicio = TestBed.inject(ApplicationInitStatus);
    const sessao = TestBed.inject(HttpTestingController).expectOne('/bff/sessao');
    sessao.flush({
      login: 'admin.teste',
      // O hub.admin é composto: quem o tem recebe também o hub.analista.
      papeis: ['hub.admin', 'hub.analista'],
      ambiente: 'Development',
      intervaloDeAtualizacaoSegundos: 30,
      links: [],
    });
    await inicio.donePromise;

    const fixture = TestBed.createComponent(AppComponent);
    await TestBed.inject(Router).navigateByUrl('/');
    await fixture.whenStable();
    const tela = fixture.nativeElement as HTMLElement;

    expect(sessao.request.headers.get('X-CSRF')).toBe('1');
    expect(TestBed.inject(Router).url).toBe('/rest');
    expect(document.title).toBe('Status · IntegrationHub');
    expect(tela.querySelector('ih-layout ih-barra-superior .usuario-nome')?.textContent).toBe('admin.teste');
    expect(tela.querySelector('ih-layout mat-sidenav ih-menu-lateral')).not.toBeNull();
  });
});

describe('appConfig', () => {
  afterEach(() => {
    localStorage.clear();
    document.documentElement.style.colorScheme = '';
  });

  it('deve aplicar o tema guardado antes de a sessao carregar', () => {
    localStorage.setItem('integrationhub.tema', 'escuro');
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });

    TestBed.inject(ApplicationInitStatus);

    expect(document.documentElement.style.colorScheme).toBe('dark');
    // A sessão ainda está carregando.
    TestBed.inject(HttpTestingController).expectOne('/bff/sessao');
  });
});
