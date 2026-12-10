import { HttpErrorResponse, HttpInterceptorFn, HttpStatusCode } from '@angular/common/http';
import { inject } from '@angular/core';
import { EMPTY, catchError, throwError } from 'rxjs';
import { WINDOW_LOCATION } from '../browser/window-location';

// Sessão acabou: volta ao login com recarga completa e, depois dele, à mesma página. A tela não recebe o erro.
export const sessaoExpiradaInterceptor: HttpInterceptorFn = (req, next) => {
  const location = inject(WINDOW_LOCATION);

  return next(req).pipe(
    catchError((erro: unknown) => {
      if (!(erro instanceof HttpErrorResponse && erro.status === HttpStatusCode.Unauthorized))
        return throwError(() => erro);

      location.assign('/authentication/login?returnUrl=' + encodeURIComponent(location.pathname + location.search));
      return EMPTY;
    }),
  );
};
