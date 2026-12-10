import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationInitStatus } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AppComponent } from './app';
import { appConfig } from './app.config';

describe('AppComponent', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AppComponent],
    })
      .compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(AppComponent);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  it('should render title', async () => {
    const fixture = TestBed.createComponent(AppComponent);
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('h1')?.textContent).toContain('Hello, integrationhub-web-client');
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
