import { Component, inject, signal } from '@angular/core';
import { FormField, form, submit } from '@angular/forms/signals';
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
import { MatError, MatFormField, MatHint, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatProgressSpinner } from '@angular/material/progress-spinner';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AvisoComponent } from '../../../shared/aviso/aviso.component';
import { ProblemaApi } from '../../../shared/regras/problema-api';
import { DadosUsuario, Usuario } from '../dados/usuario';
import { UsuariosService } from '../dados/usuarios.service';
import { esquemaDadosUsuario } from '../formularios/esquema-usuario';
import { errosDoFormulario } from '../regras/erros-formulario';

const campos = ['nome', 'sobrenome', 'email'] as const;

// Fecha com true quando os dados foram gravados, para o detalhe recarregar.
export function abrirEditarUsuario(
  dialog: MatDialog,
  usuario: Usuario,
): MatDialogRef<DialogoEditarUsuarioComponent, boolean> {
  return dialog.open<DialogoEditarUsuarioComponent, Usuario, boolean>(DialogoEditarUsuarioComponent, {
    data: usuario,
    width: '520px',
  });
}

// Nome, sobrenome e e-mail, com as mesmas regras e recusas do diálogo de criar.
@Component({
  imports: [
    AvisoComponent,
    FormField,
    MatButton,
    MatDialogActions,
    MatDialogClose,
    MatDialogContent,
    MatDialogTitle,
    MatError,
    MatFormField,
    MatHint,
    MatInput,
    MatLabel,
    MatProgressSpinner,
  ],
  selector: 'ih-dialogo-editar-usuario',
  styleUrl: './dialogo-editar-usuario.component.scss',
  templateUrl: './dialogo-editar-usuario.component.html',
})
export class DialogoEditarUsuarioComponent {
  private readonly usuariosService = inject(UsuariosService);
  private readonly dialogRef =
    inject<MatDialogRef<DialogoEditarUsuarioComponent, boolean>>(MatDialogRef);
  private readonly router = inject(Router);
  private readonly usuario = inject<Usuario>(MAT_DIALOG_DATA);

  protected readonly formulario = form(
    signal<DadosUsuario>({
      nome: this.usuario.nome,
      sobrenome: this.usuario.sobrenome,
      email: this.usuario.email,
    }),
    esquemaDadosUsuario,
  );
  protected readonly falha = signal<string | null>(null);

  protected salvar(evento: Event): void {
    evento.preventDefault();
    this.falha.set(null);
    void submit(this.formulario, async () => {
      // Não fecha com clique fora nem com Esc enquanto a Api responde.
      this.dialogRef.disableClose = true;
      try {
        await firstValueFrom(this.usuariosService.editar(this.usuario.id, this.formulario().value()));
        this.dialogRef.close(true);
        return undefined;
      } catch (erro) {
        return this.recusar(erro as ProblemaApi);
      } finally {
        this.dialogRef.disableClose = false;
      }
    });
  }

  // Primeira mensagem do campo, depois que o admin passou por ele ou tentou salvar.
  protected mensagem(campo: (typeof campos)[number]): string | null {
    const estado = this.formulario[campo]();

    return estado.touched() ? (estado.errors()[0]?.message ?? null) : null;
  }

  // Os erros de campo ficam no campo até o valor dele mudar; o papel retirado na sessão leva ao acesso negado.
  private recusar(problema: ProblemaApi) {
    if (problema.status === 403) {
      this.dialogRef.close(false);
      void this.router.navigate(['/acesso-negado'], { queryParams: { papel: 'hub.admin' } });
      return undefined;
    }
    const erros = errosDoFormulario(problema, campos);
    this.falha.set(erros.topo);

    return erros.campos.map(({ campo, mensagem }) => ({
      kind: 'servidor',
      message: mensagem,
      fieldTree: this.formulario[campo],
    }));
  }
}
