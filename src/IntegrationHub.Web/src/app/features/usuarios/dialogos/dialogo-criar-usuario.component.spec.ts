import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  TestRequest,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatDialog } from '@angular/material/dialog';
import { MatDialogHarness } from '@angular/material/dialog/testing';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { MatRadioButtonHarness } from '@angular/material/radio/testing';
import { Router, provideRouter } from '@angular/router';
import { abrirCriarUsuario } from './dialogo-criar-usuario.component';

// Só dá a fixture que o carregador do documento precisa: o diálogo abre fora dela, no overlay.
@Component({ selector: 'ih-pagina-falsa', template: '' })
class PaginaFalsaComponent {}

@Component({ selector: 'ih-acesso-negado-falso', template: '<p>Acesso negado</p>' })
class AcessoNegadoFalsoComponent {}

describe('DialogoCriarUsuarioComponent', () => {
  let fixture: ComponentFixture<PaginaFalsaComponent>;
  let documento: HarnessLoader;
  let http: HttpTestingController;
  let resultado: boolean | undefined | 'aberto';

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'acesso-negado', component: AcessoNegadoFalsoComponent }]),
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PaginaFalsaComponent);
    documento = TestbedHarnessEnvironment.documentRootLoader(fixture);
    resultado = 'aberto';
  });

  afterEach(() => http.verify());

  async function abrir(): Promise<MatDialogHarness> {
    abrirCriarUsuario(TestBed.inject(MatDialog))
      .afterClosed()
      .subscribe((valor) => (resultado = valor));
    return documento.getHarness(MatDialogHarness);
  }

  function campo(dialogo: MatDialogHarness, rotulo: RegExp): Promise<MatFormFieldHarness> {
    return dialogo.getHarness(MatFormFieldHarness.with({ floatingLabelText: rotulo }));
  }

  async function preencher(
    dialogo: MatDialogHarness,
    rotulo: RegExp,
    valor: string,
  ): Promise<void> {
    const controle = await (await campo(dialogo, rotulo)).getControl(MatInputHarness);
    await controle?.setValue(valor);
  }

  async function preencherTudo(dialogo: MatDialogHarness): Promise<void> {
    await preencher(dialogo, /^Nome/, 'Lívia');
    await preencher(dialogo, /^Sobrenome/, 'Prado');
    await preencher(dialogo, /^E-mail/, 'livia.prado@exemplo.com');
    await (await dialogo.getHarness(MatRadioButtonHarness.with({ label: /^Analista/ }))).check();
  }

  function botao(dialogo: MatDialogHarness, texto: string): Promise<MatButtonHarness> {
    return dialogo.getHarness(MatButtonHarness.with({ text: texto }));
  }

  function pedidoDeCriacao(): TestRequest {
    return http.expectOne({ method: 'POST', url: '/api/v1/usuarios' });
  }

  // A resposta passa pelas promessas do submit antes de chegar à tela.
  async function responder(pedido: TestRequest, corpo: object, status: number): Promise<void> {
    pedido.flush(corpo, { status, statusText: String(status) });
    await new Promise((pronto) => setTimeout(pronto));
    await fixture.whenStable();
  }

  async function errosDosCampos(dialogo: MatDialogHarness): Promise<string[][]> {
    return Promise.all(
      [/^Nome/, /^Sobrenome/, /^E-mail/].map(async (rotulo) =>
        (await campo(dialogo, rotulo)).getTextErrors(),
      ),
    );
  }

  function erroDoPerfil(): string | undefined {
    return document.querySelector('ih-dialogo-criar-usuario .erro-perfil')?.textContent?.trim();
  }

  function topo(): string | undefined {
    return document.querySelector('ih-dialogo-criar-usuario ih-aviso')?.textContent?.trim();
  }

  it('deve abrir a senha temporaria depois de criar', async () => {
    const dialogo = await abrir();

    await preencherTudo(dialogo);
    await (await botao(dialogo, 'Criar usuário')).click();
    const pedido = pedidoDeCriacao();
    await responder(
      pedido,
      {
        id: '0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77',
        senhaTemporaria: 'Qv7#mT2p!Lx9@Rb4',
        perfilAtribuido: true,
      },
      201,
    );
    const abertos = await documento.getAllHarnesses(MatDialogHarness);

    expect(pedido.request.body).toEqual({
      nome: 'Lívia',
      sobrenome: 'Prado',
      email: 'livia.prado@exemplo.com',
      perfil: 'Analista',
    });
    expect(resultado).toBe(true);
    expect(abertos).toHaveLength(1);
    expect(await abertos[0].getTitleText()).toBe('Senha temporária');
    expect(await abertos[0].getContentText()).toContain('Lívia Prado');
    expect(await (await abertos[0].getHarness(MatInputHarness)).getValue()).toBe(
      'Qv7#mT2p!Lx9@Rb4',
    );
  });

  it('deve mostrar os erros nos campos sem chamar a api quando o formulario for invalido', async () => {
    const dialogo = await abrir();

    await preencher(dialogo, /^Sobrenome/, 'Prado');
    await preencher(dialogo, /^E-mail/, 'livia.prado.exemplo.com');
    await (await botao(dialogo, 'Criar usuário')).click();

    http.expectNone('/api/v1/usuarios');
    expect(await errosDosCampos(dialogo)).toEqual([
      ['Informe o nome.'],
      [],
      ['Informe um e-mail válido.'],
    ]);
    expect(erroDoPerfil()).toBe('Escolha o perfil.');
    expect(resultado).toBe('aberto');
  });

  it('deve mostrar o email em uso no campo sem fechar quando a api responder 409', async () => {
    const dialogo = await abrir();

    await preencherTudo(dialogo);
    await (await botao(dialogo, 'Criar usuário')).click();
    await responder(
      pedidoDeCriacao(),
      {
        status: 409,
        codigo: 'usuarios.email_em_uso',
        detail: 'Já existe um usuário com este e-mail.',
      },
      409,
    );
    const comOEmailRecusado = await errosDosCampos(dialogo);
    await preencher(dialogo, /^E-mail/, 'livia.prado2@exemplo.com');

    expect(comOEmailRecusado).toEqual([[], [], ['Já existe um usuário com este e-mail.']]);
    expect(await errosDosCampos(dialogo)).toEqual([[], [], []]);
    expect(topo()).toBeUndefined();
    expect(resultado).toBe('aberto');
    expect(await documento.getAllHarnesses(MatDialogHarness)).toHaveLength(1);
  });

  it('deve mostrar a recusa do keycloak no topo e o erro de cada campo quando a api responder 400', async () => {
    const dialogo = await abrir();

    await preencherTudo(dialogo);
    await (await botao(dialogo, 'Criar usuário')).click();
    await responder(
      pedidoDeCriacao(),
      {
        status: 400,
        codigo: 'comum.validacao',
        errors: {
          nome: ['O nome tem caracteres que o Keycloak não aceita.'],
          '': ['O Keycloak recusou os dados do usuário.'],
        },
      },
      400,
    );

    expect(await errosDosCampos(dialogo)).toEqual([
      ['O nome tem caracteres que o Keycloak não aceita.'],
      [],
      [],
    ]);
    expect(topo()).toBe('error_outlineO Keycloak recusou os dados do usuário.');
    expect(resultado).toBe('aberto');
  });

  it('deve mostrar o keycloak indisponivel no topo e criar na nova tentativa', async () => {
    const dialogo = await abrir();

    await preencherTudo(dialogo);
    await (await botao(dialogo, 'Criar usuário')).click();
    await responder(
      pedidoDeCriacao(),
      { status: 503, codigo: 'usuarios.keycloak_indisponivel' },
      503,
    );
    const aviso = topo();
    await (await botao(dialogo, 'Criar usuário')).click();
    await responder(
      pedidoDeCriacao(),
      {
        id: '0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77',
        senhaTemporaria: 'Qv7#mT2p!Lx9@Rb4',
        perfilAtribuido: false,
      },
      201,
    );
    const abertos = await documento.getAllHarnesses(MatDialogHarness);

    expect(aviso).toBe(
      'error_outlineNão foi possível falar com o Keycloak. Tente de novo em alguns minutos.',
    );
    expect(resultado).toBe(true);
    expect(await abertos[0].getContentText()).toContain(
      'Usuário criado sem perfil. Atribua o perfil no detalhe do usuário.',
    );
  });

  it('deve desabilitar criar usuario e nao fechar com esc enquanto salva', async () => {
    const dialogo = await abrir();

    await preencherTudo(dialogo);
    const criar = await botao(dialogo, 'Criar usuário');
    await criar.click();
    const pedido = pedidoDeCriacao();
    const salvando = {
      criar: await criar.isDisabled(),
      cancelar: await (await botao(dialogo, 'Cancelar')).isDisabled(),
    };
    await dialogo.close();
    const depoisDoEsc = await documento.getAllHarnesses(MatDialogHarness);
    await responder(pedido, { status: 500, codigo: 'comum.erro_interno' }, 500);

    expect(salvando).toEqual({ criar: true, cancelar: true });
    expect(depoisDoEsc).toHaveLength(1);
    expect(await criar.isDisabled()).toBe(false);
    expect(topo()).toBe('error_outlineNão foi possível concluir a ação.');
  });

  it('deve fechar e levar ao acesso negado quando a api recusar o papel', async () => {
    const dialogo = await abrir();

    await preencherTudo(dialogo);
    await (await botao(dialogo, 'Criar usuário')).click();
    await responder(pedidoDeCriacao(), { status: 403, codigo: 'comum.acesso_negado' }, 403);
    await documento.getAllHarnesses(MatDialogHarness);

    expect(resultado).toBe(false);
    expect(await documento.getAllHarnesses(MatDialogHarness)).toHaveLength(0);
    expect(TestBed.inject(Router).url).toBe('/acesso-negado?papel=hub.admin');
  });

  it('deve fechar sem criar ao cancelar', async () => {
    const dialogo = await abrir();

    await preencher(dialogo, /^Nome/, 'Lívia');
    await (await botao(dialogo, 'Cancelar')).click();

    http.expectNone('/api/v1/usuarios');
    expect(resultado).toBe(false);
    expect(await documento.getAllHarnesses(MatDialogHarness)).toHaveLength(0);
  });
});
