import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatDialog } from '@angular/material/dialog';
import { MatDialogHarness } from '@angular/material/dialog/testing';
import { DadosConfirmacao, DialogoConfirmacaoComponent, confirmar } from './dialogo-confirmacao.component';

// Só dá a fixture que o carregador do documento precisa: o diálogo abre fora dela, no overlay.
@Component({ selector: 'ih-pagina-falsa', template: '' })
class PaginaFalsaComponent {}

const desativar: DadosConfirmacao = {
  titulo: 'Desativar usuário',
  texto: 'O usuário perde o acesso ao hub em até 5 minutos.',
  botao: 'Desativar',
  perigo: true,
};

describe('DialogoConfirmacaoComponent', () => {
  let documento: HarnessLoader;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [{ provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } }] });
    documento = TestbedHarnessEnvironment.documentRootLoader(TestBed.createComponent(PaginaFalsaComponent));
  });

  async function abrir(dados: DadosConfirmacao): Promise<{ dialogo: MatDialogHarness; resultado: () => boolean | undefined | 'aberto' }> {
    let resultado: boolean | undefined | 'aberto' = 'aberto';
    TestBed.inject(MatDialog)
      .open<DialogoConfirmacaoComponent, DadosConfirmacao, boolean>(DialogoConfirmacaoComponent, { data: dados })
      .afterClosed()
      .subscribe((valor) => (resultado = valor));
    return { dialogo: await documento.getHarness(MatDialogHarness), resultado: () => resultado };
  }

  it('deve fechar com true ao confirmar', async () => {
    const { dialogo, resultado } = await abrir(desativar);

    const titulo = await dialogo.getTitleText();
    const texto = await dialogo.getContentText();
    await (await dialogo.getHarness(MatButtonHarness.with({ text: 'Desativar' }))).click();

    expect(titulo).toBe('Desativar usuário');
    expect(texto).toBe('O usuário perde o acesso ao hub em até 5 minutos.');
    expect(resultado()).toBe(true);
    expect(await documento.getAllHarnesses(MatDialogHarness)).toEqual([]);
  });

  it('deve fechar com false ao cancelar', async () => {
    const { dialogo, resultado } = await abrir(desativar);

    const acoes = await dialogo.getActionsText();
    await (await dialogo.getHarness(MatButtonHarness.with({ text: 'Cancelar' }))).click();

    expect(acoes).toBe('Cancelar Desativar');
    expect(resultado()).toBe(false);
    expect(await documento.getAllHarnesses(MatDialogHarness)).toEqual([]);
  });

  it('deve usar o botao de perigo so quando pedido', async () => {
    const vistos: [string, string | null, boolean][] = [];
    for (const dados of [desativar, { ...desativar, titulo: 'Redefinir senha', botao: 'Redefinir senha', perigo: false }]) {
      const { dialogo } = await abrir(dados);
      const botao = await dialogo.getHarness(MatButtonHarness.with({ text: dados.botao }));
      vistos.push([await botao.getText(), await botao.getAppearance(), await (await botao.host()).hasClass('botao-perigo')]);
      await dialogo.close();
    }

    expect(vistos).toEqual([
      ['Desativar', 'filled', true],
      ['Redefinir senha', 'filled', false],
    ]);
  });

  it('deve mostrar o nome e o email do alvo e o aviso vermelho quando houver', async () => {
    confirmar(TestBed.inject(MatDialog), {
      titulo: 'Excluir usuário',
      alvo: { nome: 'Ana Souza', email: 'ana.souza@exemplo.com' },
      texto: 'O usuário é apagado do Keycloak e perde o acesso ao hub.',
      aviso: 'Esta ação não tem volta.',
      botao: 'Excluir',
      perigo: true,
    });
    const dialogo = await documento.getHarness(MatDialogHarness);

    const texto = await dialogo.getContentText();
    const alvo = document.querySelector('ih-dialogo-confirmacao .identidade');
    const aviso = document.querySelector('ih-dialogo-confirmacao ih-aviso');

    expect([alvo?.querySelector('strong')?.textContent, alvo?.querySelector('span')?.textContent]).toEqual([
      'Ana Souza',
      'ana.souza@exemplo.com',
    ]);
    expect(texto).toContain('O usuário é apagado do Keycloak e perde o acesso ao hub.');
    expect(aviso?.querySelector('span')?.textContent).toBe('Esta ação não tem volta.');
    expect(aviso?.className).toBe('aviso-erro');
  });
});
