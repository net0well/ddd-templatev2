import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SessaoService } from './sessao.service';

// Sem o papel, a página nem abre: o usuário vê o aviso de acesso negado. A barreira de verdade é o Web, que recusa os
// dados com 403.
export function papelGuard(papel: string): CanActivateFn {
  return () => inject(SessaoService).temPapel(papel) || inject(Router).parseUrl('/acesso-negado');
}
