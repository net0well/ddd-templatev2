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
import { alvoRegistro, rotuloAcao, rotuloCampos, rotuloResultado } from '../regras/rotulos-auditoria';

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
  // O alvo do usuário é o nome e o e-mail; o do Salesforce, o objeto e o idCrm.
  protected readonly linhas = computed(() =>
    this.registros().map((registro) => {
      const alvo = alvoRegistro(registro);

      return {
        id: registro.id,
        quando: formatarDataHoraUtc(new Date(registro.quando)),
        quem: registro.autorNome,
        acao: rotuloAcao(registro.acao, registro.perfil),
        campos: rotuloCampos(registro.camposAlterados),
        alvoNome: alvo.nome,
        alvoDetalhe: alvo.detalhe,
        resultado: rotuloResultado(registro.resultado),
        sucesso: registro.resultado === 'Sucesso',
        traceId: registro.traceId ?? '—',
      };
    }),
  );
}
