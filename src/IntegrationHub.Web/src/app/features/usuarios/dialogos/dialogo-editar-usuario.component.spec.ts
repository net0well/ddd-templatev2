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
import { Router, provideRouter } from '@angular/router';
import { Usuario } from '../dados/usuario';
import { abrirEditarUsuario } from './dialogo-editar-usuario.component';

// Só dá a fixture que o carregador do documento precisa: o diálogo abre fora dela, no overlay.
@Component({ selector: 'ih-pagina-falsa', template: '' })
class PaginaFalsaComponent {}

@Component({ selector: 'ih-acesso-negado-falso', template: '<p>Acesso negado</p>' })
class AcessoNegadoFalsoComponent {}

const ana: Usuario = {
  id: '6f0e8a52-3b1d-4c9e-8a7f-1d2c3b4a5e60',
  nome: 'Ana',
  sobrenome: 'Souza',
  email: 'ana.souza@exemplo.com',
  perfil: 'Analista',
  ativo: true,
  criadoEm: '2026-12-09T14:21:07Z',
  trocaSenhaPendente: true,
  administradorKeycloak: false,
};

describe('DialogoEditarUsuarioComponent', () => {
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
    abrirEditarUsuario(TestBed.inject(MatDialog), ana)
      .afterClosed()
      .subscribe((valor) => (resultado = valor));
    return documento.getHarness(MatDialogHarness);
  }

  async function controle(dialogo: MatDialogHarness, rotulo: RegExp): Promise<MatInputHarness> {
    const campo = await dialogo.getHarness(MatFormFieldHarness.with({ floatingLabelText: rotulo }));
    return (await campo.getControl(MatInputHarness)) as MatInputHarness;
  }

  async function errosDosCampos(dialogo: MatDialogHarness): Promise<string[][]> {
    return Promise.all(
      [/^Nome/, /^Sobrenome/, /^E-mail/].map(async (rotulo) =>
        (await dialogo.getHarness(MatFormFieldHarness.with({ floatingLabelText: rotulo }))).getTextErrors(),
      ),
    );
  }

  async function salvar(dialogo: MatDialogHarness): Promise<void> {
    await (await dialogo.getHarness(MatButtonHarness.with({ text: 'Salvar' }))).click();
  }

  function pedidoDeEdicao(): TestRequest {
    return http.expectOne({ method: 'PUT', url: `/api/v1/usuarios/${ana.id}` });
  }

  // A resposta passa pelas promessas do submit antes de chegar à tela.
  async function responder(pedido: TestRequest, corpo: object | null, status: number): Promise<void> {
    pedido.flush(corpo, { status, statusText: String(status) });
    await new Promise((pronto) => setTimeout(pronto));
    await fixture.whenStable();
  }

  function topo(): string | undefined {
    return document.querySelector('ih-dialogo-editar-usuario ih-aviso')?.textContent?.trim();
  }

  it('deve salvar nome sobrenome e email e fechar com o resultado', async () => {
    const dialogo = await abrir();
    const antes = await Promise.all(
      [/^Nome/, /^Sobrenome/, /^E-mail/].map(async (rotulo) => (await controle(dialogo, rotulo)).getValue()),
    );

    await (await controle(dialogo, /^Sobrenome/)).setValue('Souza Lima');
    await (await controle(dialogo, /^E-mail/)).setValue('ana.lima@exemplo.com');
    await salvar(dialogo);
    const pedido = pedidoDeEdicao();
    await responder(pedido, null, 204);

    expect(antes).toEqual(['Ana', 'Souza', 'ana.souza@exemplo.com']);
    expect(pedido.request.body).toEqual({
      nome: 'Ana',
      sobrenome: 'Souza Lima',
      email: 'ana.lima@exemplo.com',
    });
    expect(resultado).toBe(true);
    expect(await documento.getAllHarnesses(MatDialogHarness)).toHaveLength(0);
  });

  it('deve mostrar o email em uso no campo sem fechar quando a api responder 409', async () => {
    const dialogo = await abrir();

    await (await controle(dialogo, /^E-mail/)).setValue('beatriz.campos@exemplo.com');
    await salvar(dialogo);
    await responder(pedidoDeEdicao(), { status: 409, codigo: 'usuarios.email_em_uso' }, 409);

    expect(await errosDosCampos(dialogo)).toEqual([[], [], ['Já existe um usuário com este e-mail.']]);
    expect(topo()).toBeUndefined();
    expect(resultado).toBe('aberto');
  });

  it('deve mostrar os erros nos campos sem chamar a api quando o formulario for invalido', async () => {
    const dialogo = await abrir();

    await (await controle(dialogo, /^Nome/)).setValue('');
    await (await controle(dialogo, /^Sobrenome/)).setValue('x'.repeat(101));
    await salvar(dialogo);

    http.expectNone(`/api/v1/usuarios/${ana.id}`);
    expect(await errosDosCampos(dialogo)).toEqual([
      ['Informe o nome.'],
      ['Use no máximo 100 caracteres.'],
      [],
    ]);
    expect(resultado).toBe('aberto');
  });

  it('deve mostrar o keycloak indisponivel no topo sem fechar', async () => {
    const dialogo = await abrir();

    await salvar(dialogo);
    await responder(pedidoDeEdicao(), { status: 503, codigo: 'usuarios.keycloak_indisponivel' }, 503);

    expect(topo()).toBe(
      'error_outlineNão foi possível falar com o Keycloak. Tente de novo em alguns minutos.',
    );
    expect(resultado).toBe('aberto');
  });

  it('deve fechar e levar ao acesso negado quando a api recusar o papel', async () => {
    const dialogo = await abrir();

    await salvar(dialogo);
    await responder(pedidoDeEdicao(), { status: 403, codigo: 'comum.acesso_negado' }, 403);

    expect(resultado).toBe(false);
    expect(TestBed.inject(Router).url).toBe('/acesso-negado?papel=hub.admin');
  });
});
