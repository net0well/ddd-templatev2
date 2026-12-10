import { Routes } from '@angular/router';
import { AcessoNegadoComponent } from './acesso-negado/acesso-negado.component';
import { NaoEncontradaComponent } from './nao-encontrada/nao-encontrada.component';

const routes: Routes = [
  { path: 'acesso-negado', title: 'Acesso negado · IntegrationHub', component: AcessoNegadoComponent },
  // Qualquer caminho que o app não conhece.
  { path: '**', title: 'Página não encontrada · IntegrationHub', component: NaoEncontradaComponent },
];

export default routes;
