import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'rest' },
  { path: 'rest', loadChildren: () => import('./features/status/status.routes') },
  { path: '**', loadChildren: () => import('./features/avisos/avisos.routes') },
];
