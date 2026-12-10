import { DOCUMENT, InjectionToken, inject } from '@angular/core';

// O que o app usa do window.location: o caminho atual e a navegação com recarga completa para páginas do servidor.
export type WindowLocation = Pick<Location, 'assign' | 'pathname' | 'search'>;

export const WINDOW_LOCATION = new InjectionToken<WindowLocation>('WINDOW_LOCATION', {
  providedIn: 'root',
  factory: () => inject(DOCUMENT).location,
});
