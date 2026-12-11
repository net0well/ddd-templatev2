import { Dialog } from '@angular/cdk/dialog';
import { MatDialog } from '@angular/material/dialog';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS } from '@angular/material/form-field';
import { Routes } from '@angular/router';
import { providePtBrDateAdapter } from '../../shared/datas/pt-br-date-adapter';
import { PaginaAuditoriaComponent } from './pagina-auditoria/pagina-auditoria.component';

const routes: Routes = [
  {
    path: '',
    // Os serviços de diálogo e o seletor de datas ficam na rota: os campos saem contornados e sem espaço fixo para a
    // mensagem, as datas em dia/mês/ano, e o form-field e o datepicker do Material ficam fora do pacote inicial.
    providers: [
      Dialog,
      MatDialog,
      { provide: MAT_FORM_FIELD_DEFAULT_OPTIONS, useValue: { appearance: 'outline', subscriptSizing: 'dynamic' } },
      providePtBrDateAdapter(),
    ],
    component: PaginaAuditoriaComponent,
  },
];

export default routes;
