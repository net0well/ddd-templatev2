import { Dialog } from '@angular/cdk/dialog';
import { MatDialog } from '@angular/material/dialog';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS } from '@angular/material/form-field';
import { Routes } from '@angular/router';
import { PaginaUsuarioComponent } from './pagina-usuario/pagina-usuario.component';
import { PaginaUsuariosComponent } from './pagina-usuarios/pagina-usuarios.component';

// As duas rotas ficam sob o guard de hub.admin da rota /usuarios.
const routes: Routes = [
  {
    path: '',
    // Os serviços de diálogo ficam na rota para os diálogos verem os campos contornados e sem espaço fixo para a
    // mensagem; assim o form-field do Material fica fora do pacote inicial.
    providers: [
      Dialog,
      MatDialog,
      { provide: MAT_FORM_FIELD_DEFAULT_OPTIONS, useValue: { appearance: 'outline', subscriptSizing: 'dynamic' } },
    ],
    children: [
      { path: '', component: PaginaUsuariosComponent },
      { path: ':id', component: PaginaUsuarioComponent },
    ],
  },
];

export default routes;
