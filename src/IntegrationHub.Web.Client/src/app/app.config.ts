import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { csrfInterceptor } from './core/http/csrf.interceptor';
import { sessaoExpiradaInterceptor } from './core/http/sessao-expirada.interceptor';
import { SessaoService } from './core/sessao/sessao.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(withFetch(), withInterceptors([csrfInterceptor, sessaoExpiradaInterceptor])),
    provideAppInitializer(() => inject(SessaoService).carregar()),
  ],
};
