import { Clipboard } from '@angular/cdk/clipboard';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatDialog } from '@angular/material/dialog';
import { MatDialogHarness } from '@angular/material/dialog/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { DadosSenhaTemporaria, abrirSenhaTemporaria } from './dialogo-senha-temporaria.component';

// Só dá a fixture que o carregador do documento precisa: o diálogo abre fora dela, no overlay.
@Component({ selector: 'ih-pagina-falsa', template: '' })
class PaginaFalsaComponent {}

// Guarda o que foi copiado, no lugar da área de transferência do navegador.
class AreaDeTransferenciaFalsa {
  texto = '';

  copy(texto: string): boolean {
    this.texto = texto;
    return true;
  }
}

const criada: DadosSenhaTemporaria = {
  usuario: { nome: 'Lívia', sobrenome: 'Prado', email: 'livia.prado@exemplo.com' },
  senhaTemporaria: 'Qv7#mT2p!Lx9@Rb4',
  perfilAtribuido: true,
};

const semPerfil = 'Usuário criado sem perfil. Atribua o perfil no detalhe do usuário.';

describe('DialogoSenhaTemporariaComponent', () => {
  let documento: HarnessLoader;
  let areaDeTransferencia: AreaDeTransferenciaFalsa;

  beforeEach(() => {
    areaDeTransferencia = new AreaDeTransferenciaFalsa();
    TestBed.configureTestingModule({
      providers: [
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
        { provide: Clipboard, useValue: areaDeTransferencia },
      ],
    });
    documento = TestbedHarnessEnvironment.documentRootLoader(TestBed.createComponent(PaginaFalsaComponent));
  });

  async function abrir(dados: DadosSenhaTemporaria): Promise<MatDialogHarness> {
    abrirSenhaTemporaria(TestBed.inject(MatDialog), dados);
    return documento.getHarness(MatDialogHarness);
  }

  it('deve copiar a senha e mostrar copiada', async () => {
    const dialogo = await abrir(criada);
    const campo = await dialogo.getHarness(MatInputHarness);
    const copiar = await dialogo.getHarness(MatButtonHarness.with({ text: /Copiar/ }));

    const antes = { valor: await campo.getValue(), somenteLeitura: await campo.isReadonly() };
    await copiar.click();

    expect(antes).toEqual({ valor: 'Qv7#mT2p!Lx9@Rb4', somenteLeitura: true });
    expect(areaDeTransferencia.texto).toBe('Qv7#mT2p!Lx9@Rb4');
    expect(await copiar.getText()).toBe('checkCopiada');
    expect(await documento.getAllHarnesses(MatDialogHarness)).toHaveLength(1);
  });

  it('deve avisar usuario criado sem perfil', async () => {
    const dialogo = await abrir({ ...criada, perfilAtribuido: false });

    const texto = await dialogo.getContentText();

    expect(texto).toContain(semPerfil);
    expect(await (await dialogo.getHarness(MatInputHarness)).getValue()).toBe('Qv7#mT2p!Lx9@Rb4');
  });

  it('deve mostrar o usuario e avisar que a senha nao aparece de novo sem o aviso de perfil quando o perfil foi dado', async () => {
    const dialogo = await abrir(criada);

    const titulo = await dialogo.getTitleText();
    const texto = await dialogo.getContentText();

    expect(titulo).toBe('Senha temporária');
    expect(texto).toContain('Lívia Prado');
    expect(texto).toContain('livia.prado@exemplo.com');
    expect(texto).toContain('Entregue esta senha ao usuário. No primeiro login, ele cria uma senha nova.');
    expect(texto).toContain('A senha não aparece de novo: ela some ao fechar este diálogo.');
    expect(texto).not.toContain(semPerfil);
  });

  it('deve fechar so pelo botao fechar', async () => {
    const dialogo = await abrir(criada);

    await dialogo.close();
    const depoisDoEsc = await documento.getAllHarnesses(MatDialogHarness);
    await (await dialogo.getHarness(MatButtonHarness.with({ text: 'Fechar' }))).click();

    expect(depoisDoEsc).toHaveLength(1);
    expect(await documento.getAllHarnesses(MatDialogHarness)).toHaveLength(0);
  });
});
