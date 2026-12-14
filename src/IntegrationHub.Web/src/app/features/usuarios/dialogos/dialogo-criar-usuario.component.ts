import { Component, inject, signal } from '@angular/core';
import { FormField, form, submit } from '@angular/forms/signals';
import { MatButton } from '@angular/material/button';
import {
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
import { MatRadioButton, MatRadioGroup } from '@angular/material/radio';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AvisoComponent } from '../../../shared/aviso/aviso.component';
import { ProblemaApi } from '../../../shared/regras/problema-api';
import { PerfilEscolhido } from '../dados/usuario';
import { UsuariosService } from '../dados/usuarios.service';
import { CamposNovoUsuario, esquemaNovoUsuario } from '../formularios/esquema-usuario';
import { errosDoFormulario } from '../regras/erros-formulario';
import { abrirSenhaTemporaria } from './dialogo-senha-temporaria.component';

const campos = ['nome', 'sobrenome', 'email', 'perfil'] as const;

// Fecha com true quando o usuário foi criado, para a lista recarregar.
export function abrirCriarUsuario(
  dialog: MatDialog,
): MatDialogRef<DialogoCriarUsuarioComponent, boolean> {
  return dialog.open<DialogoCriarUsuarioComponent, void, boolean>(DialogoCriarUsuarioComponent, {
    width: '520px',
  });
}

// Criado o usuário, este diálogo fecha e abre o da senha temporária, que só existe no data dele. Em recusa, fica aberto
// com a mensagem no campo ou no alto.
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
    MatRadioButton,
    MatRadioGroup,
  ],
  selector: 'ih-dialogo-criar-usuario',
  styleUrl: './dialogo-criar-usuario.component.scss',
  templateUrl: './dialogo-criar-usuario.component.html',
})
export class DialogoCriarUsuarioComponent {
  private readonly usuariosService = inject(UsuariosService);
  private readonly dialog = inject(MatDialog);
  private readonly dialogRef =
    inject<MatDialogRef<DialogoCriarUsuarioComponent, boolean>>(MatDialogRef);
  private readonly router = inject(Router);

  protected readonly formulario = form(
    signal<CamposNovoUsuario>({ nome: '', sobrenome: '', email: '', perfil: '' }),
    esquemaNovoUsuario,
  );
  protected readonly falha = signal<string | null>(null);

  protected criar(evento: Event): void {
    evento.preventDefault();
    this.falha.set(null);
    void submit(this.formulario, async () => {
      const novo = this.formulario().value();
      // Não fecha com clique fora nem com Esc enquanto a Api responde.
      this.dialogRef.disableClose = true;
      try {
        // O esquema exige o perfil: aqui ele já foi escolhido.
        const criado = await firstValueFrom(
          this.usuariosService.criar({ ...novo, perfil: novo.perfil as PerfilEscolhido }),
        );
        this.dialogRef.close(true);
        abrirSenhaTemporaria(this.dialog, {
          usuario: novo,
          senhaTemporaria: criado.senhaTemporaria,
          perfilAtribuido: criado.perfilAtribuido,
        });
        return undefined;
      } catch (erro) {
        return this.recusar(erro as ProblemaApi);
      } finally {
        this.dialogRef.disableClose = false;
      }
    });
  }

  // Primeira mensagem do campo, depois que o admin passou por ele ou tentou criar.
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
