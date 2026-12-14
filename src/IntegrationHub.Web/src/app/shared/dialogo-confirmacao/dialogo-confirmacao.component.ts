import { Component, inject } from '@angular/core';
import { MatButton } from '@angular/material/button';
import {
  MAT_DIALOG_DATA,
  MatDialog,
  MatDialogActions,
  MatDialogClose,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
} from '@angular/material/dialog';
import { AvisoComponent } from '../aviso/aviso.component';

export interface DadosConfirmacao {
  titulo: string;
  // Nome e e-mail de quem sofre a ação, num bloco no alto.
  alvo?: { nome: string; email: string };
  texto: string;
  // Aviso em vermelho, para a ação que não tem volta.
  aviso?: string;
  // Rótulo do botão que confirma.
  botao: string;
  // Botão vermelho, para a ação que tira o acesso ou não tem volta.
  perigo: boolean;
}

// Fecha com true quando o admin confirma.
export function confirmar(
  dialog: MatDialog,
  dados: DadosConfirmacao,
): MatDialogRef<DialogoConfirmacaoComponent, boolean> {
  return dialog.open<DialogoConfirmacaoComponent, DadosConfirmacao, boolean>(DialogoConfirmacaoComponent, {
    data: dados,
    width: '460px',
  });
}

// Fecha com true ao confirmar e com false ao cancelar.
@Component({
  imports: [AvisoComponent, MatButton, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogTitle],
  selector: 'ih-dialogo-confirmacao',
  styleUrl: './dialogo-confirmacao.component.scss',
  templateUrl: './dialogo-confirmacao.component.html',
})
export class DialogoConfirmacaoComponent {
  protected readonly dados = inject<DadosConfirmacao>(MAT_DIALOG_DATA);
}
