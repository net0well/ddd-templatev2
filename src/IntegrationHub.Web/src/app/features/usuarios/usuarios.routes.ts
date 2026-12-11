import { Routes } from '@angular/router';
import { PaginaUsuarioComponent } from './pagina-usuario/pagina-usuario.component';
import { PaginaUsuariosComponent } from './pagina-usuarios/pagina-usuarios.component';

// As duas rotas ficam sob o guard de hub.admin da rota /usuarios.
const routes: Routes = [
  { path: '', component: PaginaUsuariosComponent },
  { path: ':id', component: PaginaUsuarioComponent },
];

export default routes;
