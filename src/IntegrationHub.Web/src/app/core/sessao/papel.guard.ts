import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SessaoService } from './sessao.service';

// Sem o papel, a página nem abre: o usuário vê o aviso de acesso negado, com o papel que ela exige. A barreira de verdade
// é a Api, que recusa os dados com 403.
export function papelGuard(papel: string): CanActivateFn {
  return () =>
    inject(SessaoService).temPapel(papel) || inject(Router).createUrlTree(['/acesso-negado'], { queryParams: { papel } });
}
