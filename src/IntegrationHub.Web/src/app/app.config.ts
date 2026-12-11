import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
  provideEnvironmentInitializer,
} from '@angular/core';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS } from '@angular/material/form-field';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { csrfInterceptor } from './core/http/csrf.interceptor';
import { sessaoExpiradaInterceptor } from './core/http/sessao-expirada.interceptor';
import { SessaoService } from './core/sessao/sessao.service';
import { TemaService } from './core/tema/tema.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(withFetch(), withInterceptors([csrfInterceptor, sessaoExpiradaInterceptor])),
    // O tema guardado vale antes de a sessão carregar, sem mostrar o tema do sistema no meio.
    provideEnvironmentInitializer(() => inject(TemaService)),
    provideAppInitializer(() => inject(SessaoService).carregar()),
    // Campos contornados e sem espaço fixo para a mensagem, também nos diálogos, que abrem no injetor da raiz.
    { provide: MAT_FORM_FIELD_DEFAULT_OPTIONS, useValue: { appearance: 'outline', subscriptSizing: 'dynamic' } },
  ],
};
