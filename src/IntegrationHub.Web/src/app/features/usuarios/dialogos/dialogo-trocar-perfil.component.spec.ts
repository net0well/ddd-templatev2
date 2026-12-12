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
import { MatRadioButtonHarness } from '@angular/material/radio/testing';
import { Router, provideRouter } from '@angular/router';
import { Usuario } from '../dados/usuario';
import { FimTrocarPerfil, abrirTrocarPerfil } from './dialogo-trocar-perfil.component';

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

describe('DialogoTrocarPerfilComponent', () => {
  let fixture: ComponentFixture<PaginaFalsaComponent>;
  let documento: HarnessLoader;
  let http: HttpTestingController;
  let resultado: FimTrocarPerfil | undefined | 'aberto';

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

  async function abrir(usuario: Usuario): Promise<MatDialogHarness> {
    abrirTrocarPerfil(TestBed.inject(MatDialog), usuario)
      .afterClosed()
      .subscribe((valor) => (resultado = valor));
    return documento.getHarness(MatDialogHarness);
  }

  function opcao(dialogo: MatDialogHarness, rotulo: RegExp): Promise<MatRadioButtonHarness> {
    return dialogo.getHarness(MatRadioButtonHarness.with({ label: rotulo }));
  }

  function trocar(dialogo: MatDialogHarness): Promise<MatButtonHarness> {
    return dialogo.getHarness(MatButtonHarness.with({ text: 'Trocar perfil' }));
  }

  function pedidoDeTroca(): TestRequest {
    return http.expectOne({ method: 'PUT', url: `/api/v1/usuarios/${ana.id}/perfil` });
  }

  // A resposta passa pelas promessas do submit antes de chegar à tela.
  async function responder(pedido: TestRequest, corpo: object | null, status: number): Promise<void> {
    pedido.flush(corpo, { status, statusText: String(status) });
    await new Promise((pronto) => setTimeout(pronto));
    await fixture.whenStable();
  }

  function topo(): string | undefined {
    return document.querySelector('ih-dialogo-trocar-perfil ih-aviso span')?.textContent?.trim();
  }

  it('deve salvar o perfil escolhido', async () => {
    const dialogo = await abrir(ana);
    const identidade = await dialogo.getContentText();
    const opcoes = await dialogo.getAllHarnesses(MatRadioButtonHarness);
    const rotulos = await Promise.all(opcoes.map((radio) => radio.getLabelText()));
    const comOPerfilAtual = {
      analista: await (await opcao(dialogo, /^Analista/)).isChecked(),
      botaoDesabilitado: await (await trocar(dialogo)).isDisabled(),
    };

    await (await opcao(dialogo, /^Administrador/)).check();
    const botaoDepoisDeEscolher = await (await trocar(dialogo)).isDisabled();
    await (await trocar(dialogo)).click();
    const pedido = pedidoDeTroca();
    await responder(pedido, null, 204);

    expect(identidade).toContain('Ana Souza');
    expect(identidade).toContain('ana.souza@exemplo.com · perfil atual: Analista');
    expect(rotulos).toEqual([
      expect.stringMatching(/^Analista\s*Consulta os dados/),
      expect.stringMatching(/^Administrador\s*Tudo do analista/),
    ]);
    expect(comOPerfilAtual).toEqual({ analista: true, botaoDesabilitado: true });
    expect(botaoDepoisDeEscolher).toBe(false);
    expect(pedido.request.body).toEqual({ perfil: 'Administrador' });
    expect(resultado).toBe(true);
  });

  it('deve comecar sem opcao marcada para o usuario sem perfil', async () => {
    const dialogo = await abrir({ ...ana, perfil: 'SemPerfil' });

    const marcadas = await Promise.all(
      (await dialogo.getAllHarnesses(MatRadioButtonHarness)).map((radio) => radio.isChecked()),
    );
    const desabilitado = await (await trocar(dialogo)).isDisabled();
    await (await opcao(dialogo, /^Analista/)).check();

    expect(marcadas).toEqual([false, false]);
    expect(desabilitado).toBe(true);
    expect(await (await trocar(dialogo)).isDisabled()).toBe(false);
  });

  it('deve fechar com a recusa da trava para a pagina mostrar', async () => {
    const dialogo = await abrir({ ...ana, perfil: 'Administrador' });

    await (await opcao(dialogo, /^Analista/)).check();
    await (await trocar(dialogo)).click();
    await responder(
      pedidoDeTroca(),
      { status: 422, codigo: 'usuarios.sem_administrador_ativo', detail: 'Não é possível: o hub ficaria sem administrador ativo.' },
      422,
    );

    expect(resultado).toEqual({ status: 422, codigo: 'usuarios.sem_administrador_ativo', erros: {} });
    expect(await documento.getAllHarnesses(MatDialogHarness)).toHaveLength(0);
  });

  it('deve mostrar o keycloak indisponivel no topo sem fechar', async () => {
    const dialogo = await abrir(ana);

    await (await opcao(dialogo, /^Administrador/)).check();
    await (await trocar(dialogo)).click();
    await responder(pedidoDeTroca(), { status: 503, codigo: 'usuarios.keycloak_indisponivel' }, 503);

    expect(topo()).toBe('Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.');
    expect(resultado).toBe('aberto');
    expect(await (await trocar(dialogo)).isDisabled()).toBe(false);
  });

  it('deve fechar e levar ao acesso negado quando a api recusar o papel', async () => {
    const dialogo = await abrir(ana);

    await (await opcao(dialogo, /^Administrador/)).check();
    await (await trocar(dialogo)).click();
    await responder(pedidoDeTroca(), { status: 403, codigo: 'comum.acesso_negado' }, 403);

    expect(resultado).toBe(false);
    expect(TestBed.inject(Router).url).toBe('/acesso-negado?papel=hub.admin');
  });
});
