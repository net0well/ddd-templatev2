import { HttpInterceptorFn } from '@angular/common/http';

// O Web só aceita do app as chamadas com o X-CSRF: um formulário de outro site não consegue mandá-lo. O cabeçalho vai
// só para o próprio Web, nunca para outro endereço.
export const csrfInterceptor: HttpInterceptorFn = (req, next) =>
  next(paraOProprioWeb(req.url) ? req.clone({ setHeaders: { 'X-CSRF': '1' } }) : req);

function paraOProprioWeb(url: string): boolean {
  return url.startsWith('/api/') || url.startsWith('/bff/') || url === '/authentication/logout';
}
