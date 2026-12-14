import { Clipboard } from '@angular/cdk/clipboard';
import { Component, inject, signal } from '@angular/core';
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
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { AvisoComponent } from '../../../shared/aviso/aviso.component';
import { UsuarioResumo } from '../dados/usuario';
import { nomeCompleto } from '../regras/rotulos-usuario';

export interface DadosSenhaTemporaria {
  usuario: Pick<UsuarioResumo, 'nome' | 'sobrenome' | 'email'>;
  senhaTemporaria: string;
  // Falso quando o usuário foi criado, mas o perfil não pôde ser atribuído.
  perfilAtribuido: boolean;
}

// A senha só existe no data deste diálogo, que não fecha com clique fora nem com Esc, para o admin não a perder sem
// querer. O foco começa no "Copiar".
export function abrirSenhaTemporaria(
  dialog: MatDialog,
  dados: DadosSenhaTemporaria,
): MatDialogRef<DialogoSenhaTemporariaComponent, void> {
  return dialog.open<DialogoSenhaTemporariaComponent, DadosSenhaTemporaria, void>(DialogoSenhaTemporariaComponent, {
    data: dados,
    width: '480px',
    disableClose: true,
    autoFocus: '.copiar',
  });
}

@Component({
  imports: [AvisoComponent, MatButton, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogTitle, MatIcon, MatInput],
  selector: 'ih-dialogo-senha-temporaria',
  styleUrl: './dialogo-senha-temporaria.component.scss',
  templateUrl: './dialogo-senha-temporaria.component.html',
})
export class DialogoSenhaTemporariaComponent {
  private readonly clipboard = inject(Clipboard);
  protected readonly dados = inject<DadosSenhaTemporaria>(MAT_DIALOG_DATA);
  protected readonly nome = nomeCompleto(this.dados.usuario);
  protected readonly copiada = signal(false);

  // Sem acesso à área de transferência, a senha continua no campo para copiar à mão.
  protected copiar(): void {
    this.copiada.set(this.clipboard.copy(this.dados.senhaTemporaria));
  }
}
