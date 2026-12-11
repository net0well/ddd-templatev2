import { Component, inject } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogTitle } from '@angular/material/dialog';

export interface DadosConfirmacao {
  titulo: string;
  texto: string;
  // Rótulo do botão que confirma.
  botao: string;
  // Botão vermelho, para a ação que tira o acesso ou não tem volta.
  perigo: boolean;
}

// Fecha com true ao confirmar e com false ao cancelar.
@Component({
  imports: [MatButton, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogTitle],
  selector: 'ih-dialogo-confirmacao',
  styleUrl: './dialogo-confirmacao.component.scss',
  templateUrl: './dialogo-confirmacao.component.html',
})
export class DialogoConfirmacaoComponent {
  protected readonly dados = inject<DadosConfirmacao>(MAT_DIALOG_DATA);
}
