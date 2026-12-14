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
import { RouterLink } from '@angular/router';
import { UsuarioResumo } from '../dados/usuario';
import { nomeCompleto, rotuloPerfil, rotuloSituacao } from '../regras/rotulos-usuario';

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
    RouterLink,
  ],
  selector: 'ih-tabela-usuarios',
  styleUrl: './tabela-usuarios.component.scss',
  templateUrl: './tabela-usuarios.component.html',
})
export class TabelaUsuariosComponent {
  readonly usuarios = input.required<UsuarioResumo[]>();

  // O resumo é a coluna do celular; no desktop ficam as outras quatro.
  protected readonly colunas = ['nome', 'email', 'perfil', 'situacao', 'resumo'];
  protected readonly linhas = computed(() =>
    this.usuarios().map((usuario) => ({
      id: usuario.id,
      nome: nomeCompleto(usuario),
      email: usuario.email,
      perfil: rotuloPerfil(usuario.perfil),
      semPerfil: usuario.perfil === 'SemPerfil',
      situacao: rotuloSituacao(usuario.ativo),
      ativo: usuario.ativo,
    })),
  );
}
