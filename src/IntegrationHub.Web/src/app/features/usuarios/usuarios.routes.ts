import { MAT_FORM_FIELD_DEFAULT_OPTIONS } from '@angular/material/form-field';
import { Routes } from '@angular/router';
import { PaginaUsuariosComponent } from './pagina-usuarios/pagina-usuarios.component';

const routes: Routes = [
  {
    path: '',
    // Campos contornados e sem espaço fixo para a mensagem.
    providers: [{ provide: MAT_FORM_FIELD_DEFAULT_OPTIONS, useValue: { appearance: 'outline', subscriptSizing: 'dynamic' } }],
    children: [{ path: '', component: PaginaUsuariosComponent }],
  },
];

export default routes;
