import { HttpInterceptorFn } from '@angular/common/http';

// O Bff só aceita do app as chamadas com o X-CSRF: um formulário de outro site não consegue mandá-lo. O cabeçalho vai
// só para o próprio Bff, nunca para outro endereço.
export const csrfInterceptor: HttpInterceptorFn = (req, next) =>
  next(paraOBff(req.url) ? req.clone({ setHeaders: { 'X-CSRF': '1' } }) : req);

function paraOBff(url: string): boolean {
  return url.startsWith('/api/') || url.startsWith('/bff/');
}
