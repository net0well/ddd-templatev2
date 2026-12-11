import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
  provideEnvironmentInitializer,
} from '@angular/core';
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
  ],
};
