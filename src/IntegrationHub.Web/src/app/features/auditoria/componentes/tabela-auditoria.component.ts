import { Component, computed, input } from '@angular/core';
import {
  MatCell,
  MatCellDef,
  MatColumnDef,
  MatHeaderCell,
  MatHeaderCellDef,
  MatHeaderRow,
  MatHeaderRowDef,
  MatRow,
  MatRowDef,
  MatTable,
} from '@angular/material/table';
import { formatarDataHoraUtc } from '../../../shared/formatos/formatos';
import { RegistroAuditoria } from '../dados/registro-auditoria';
import { rotuloAcao, rotuloCampos, rotuloResultado } from '../regras/rotulos-auditoria';

@Component({
  imports: [
    MatCell,
    MatCellDef,
    MatColumnDef,
    MatHeaderCell,
    MatHeaderCellDef,
    MatHeaderRow,
    MatHeaderRowDef,
    MatRow,
    MatRowDef,
    MatTable,
  ],
  selector: 'ih-tabela-auditoria',
  styleUrl: './tabela-auditoria.component.scss',
  templateUrl: './tabela-auditoria.component.html',
})
export class TabelaAuditoriaComponent {
  readonly registros = input.required<RegistroAuditoria[]>();

  protected readonly colunas = ['quando', 'quem', 'acao', 'alvo', 'resultado', 'traceId'];
  // O registro de um usuário que não foi encontrado não tem nome nem e-mail do alvo.
  protected readonly linhas = computed(() =>
    this.registros().map((registro) => ({
      id: registro.id,
      quando: formatarDataHoraUtc(new Date(registro.quando)),
      quem: registro.autorNome,
      acao: rotuloAcao(registro.acao, registro.perfil),
      campos: rotuloCampos(registro.camposAlterados),
      alvoNome: registro.alvoNome ?? '—',
      alvoEmail: registro.alvoEmail,
      resultado: rotuloResultado(registro.resultado),
      sucesso: registro.resultado === 'Sucesso',
      traceId: registro.traceId ?? '—',
    })),
  );
}
