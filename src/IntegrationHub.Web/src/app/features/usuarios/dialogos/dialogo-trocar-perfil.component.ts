import { Component, computed, inject, signal } from '@angular/core';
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
import { MatProgressSpinner } from '@angular/material/progress-spinner';
import { MatRadioButton, MatRadioGroup } from '@angular/material/radio';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AvisoComponent } from '../../../shared/aviso/aviso.component';
import { ProblemaApi } from '../../../shared/regras/problema-api';
import { PerfilEscolhido, Usuario } from '../dados/usuario';
import { UsuariosService } from '../dados/usuarios.service';
import { errosDoFormulario } from '../regras/erros-formulario';
import { nomeCompleto, rotuloPerfil } from '../regras/rotulos-usuario';

// Fecha com true quando o perfil foi trocado, para o detalhe recarregar, ou com a recusa das travas (422), que o
// detalhe mostra acima dos dados, como nas outras ações.
export type FimTrocarPerfil = boolean | ProblemaApi;

export function abrirTrocarPerfil(
  dialog: MatDialog,
  usuario: Usuario,
): MatDialogRef<DialogoTrocarPerfilComponent, FimTrocarPerfil> {
  return dialog.open<DialogoTrocarPerfilComponent, Usuario, FimTrocarPerfil>(DialogoTrocarPerfilComponent, {
    data: usuario,
    width: '460px',
  });
}

// O botão só habilita quando o perfil muda. As falhas que não são das travas aparecem no alto, sem fechar.
@Component({
  imports: [
    AvisoComponent,
    FormField,
    MatButton,
    MatDialogActions,
    MatDialogClose,
    MatDialogContent,
    MatDialogTitle,
    MatProgressSpinner,
    MatRadioButton,
    MatRadioGroup,
  ],
  selector: 'ih-dialogo-trocar-perfil',
  styleUrl: './dialogo-trocar-perfil.component.scss',
  templateUrl: './dialogo-trocar-perfil.component.html',
})
export class DialogoTrocarPerfilComponent {
  private readonly usuariosService = inject(UsuariosService);
  private readonly dialogRef =
    inject<MatDialogRef<DialogoTrocarPerfilComponent, FimTrocarPerfil>>(MatDialogRef);
  private readonly router = inject(Router);
  protected readonly usuario = inject<Usuario>(MAT_DIALOG_DATA);
  protected readonly nome = nomeCompleto(this.usuario);
  protected readonly perfilAtual = rotuloPerfil(this.usuario.perfil);

  // O usuário sem perfil começa sem nenhuma opção marcada.
  protected readonly formulario = form(
    signal<{ perfil: PerfilEscolhido | '' }>({
      perfil: this.usuario.perfil === 'SemPerfil' ? '' : this.usuario.perfil,
    }),
  );
  protected readonly mudou = computed(() => {
    const perfil = this.formulario.perfil().value();

    return perfil !== '' && perfil !== this.usuario.perfil;
  });
  protected readonly falha = signal<string | null>(null);

  protected trocar(): void {
    this.falha.set(null);
    void submit(this.formulario, async () => {
      // Não fecha com clique fora nem com Esc enquanto a Api responde.
      this.dialogRef.disableClose = true;
      try {
        // O botão só habilita com um perfil escolhido.
        const perfil = this.formulario.perfil().value() as PerfilEscolhido;
        await firstValueFrom(this.usuariosService.trocarPerfil(this.usuario.id, perfil));
        this.dialogRef.close(true);
      } catch (erro) {
        this.recusar(erro as ProblemaApi);
      } finally {
        this.dialogRef.disableClose = false;
      }
      return undefined;
    });
  }

  // O papel retirado na sessão leva ao acesso negado; a recusa das travas fecha; o resto aparece no alto.
  private recusar(problema: ProblemaApi): void {
    if (problema.status === 403) {
      this.dialogRef.close(false);
      void this.router.navigate(['/acesso-negado'], { queryParams: { papel: 'hub.admin' } });
      return;
    }
    if (problema.status === 422) {
      this.dialogRef.close(problema);
      return;
    }
    this.falha.set(errosDoFormulario(problema, []).topo);
  }
}
