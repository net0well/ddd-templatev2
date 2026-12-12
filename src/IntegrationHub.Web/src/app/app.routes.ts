import { Routes } from '@angular/router';
import { papelGuard } from './core/sessao/papel.guard';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'rest' },
  {
    path: '',
    // Os componentes do Material do layout ficam fora do pacote inicial, que só sobe o app, a sessão e o tema.
    loadComponent: () => import('./core/layout/layout.component').then((arquivo) => arquivo.LayoutComponent),
    children: [
      {
        path: 'rest',
        title: 'Status · IntegrationHub',
        canActivate: [papelGuard('hub.analista')],
        loadChildren: () => import('./features/status/status.routes'),
      },
      {
        path: 'usuarios',
        title: 'Usuários · IntegrationHub',
        canActivate: [papelGuard('hub.admin')],
        loadChildren: () => import('./features/usuarios/usuarios.routes'),
      },
      {
        path: 'auditoria',
        title: 'Auditoria · IntegrationHub',
        canActivate: [papelGuard('hub.admin')],
        loadChildren: () => import('./features/auditoria/auditoria.routes'),
      },
      // Avisos: acesso negado e página não encontrada.
      { path: '', loadChildren: () => import('./features/avisos/avisos.routes') },
    ],
  },
];
