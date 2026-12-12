import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatDialogHarness } from '@angular/material/dialog/testing';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { MatProgressBarHarness } from '@angular/material/progress-bar/testing';
import { MatRadioButtonHarness } from '@angular/material/radio/testing';
import { MatSnackBarHarness } from '@angular/material/snack-bar/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { WINDOW_LOCATION } from '../../../core/browser/window-location';
import { csrfInterceptor } from '../../../core/http/csrf.interceptor';
import { sessaoExpiradaInterceptor } from '../../../core/http/sessao-expirada.interceptor';
import { Usuario } from '../dados/usuario';

@Component({ selector: 'ih-acesso-negado-falso', template: '<p>Acesso negado</p>' })
class AcessoNegadoFalsoComponent {}

const id = '6f0e8a52-3b1d-4c9e-8a7f-1d2c3b4a5e60';

const ana: Usuario = {
  id,
  nome: 'Ana',
  sobrenome: 'Souza',
  email: 'ana.souza@exemplo.com',
  perfil: 'Analista',
  ativo: true,
  criadoEm: '2026-12-09T14:21:07Z',
  trocaSenhaPendente: true,
  administradorKeycloak: false,
};

describe('PaginaUsuarioComponent', () => {
  let http: HttpTestingController;
  let roteador: RouterTestingHarness;
  let carregador: HarnessLoader;
  let documento: HarnessLoader;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor, sessaoExpiradaInterceptor])),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'usuarios', loadChildren: () => import('../usuarios.routes') },
          { path: 'acesso-negado', component: AcessoNegadoFalsoComponent },
        ]),
        { provide: WINDOW_LOCATION, useValue: { assign: vi.fn(), pathname: `/usuarios/${id}`, search: '' } },
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    roteador = await RouterTestingHarness.create(`/usuarios/${id}`);
    await roteador.fixture.whenStable();
    carregador = TestbedHarnessEnvironment.loader(roteador.fixture);
    documento = TestbedHarnessEnvironment.documentRootLoader(roteador.fixture);
  });

  afterEach(() => http.verify());

  function leitura(): TestRequest {
    return http.expectOne({ method: 'GET', url: `/api/v1/usuarios/${id}` });
  }

  async function responder(pedido: TestRequest, corpo: object | null, status = 200): Promise<void> {
    pedido.flush(corpo, { status, statusText: String(status) });
    await roteador.fixture.whenStable();
  }

  function texto(seletor: string): string | undefined {
    const tela = roteador.routeNativeElement as HTMLElement;

    return tela.querySelector(seletor)?.textContent?.replace(/\s+/g, ' ').trim();
  }

  async function acoes(): Promise<string[]> {
    const botoes = await carregador.getAllHarnesses(MatButtonHarness.with({ ancestor: '.acoes' }));

    return Promise.all(botoes.map(async (botao) => (await botao.getText()).replace(/^[a-z_]+/, '')));
  }

  async function carregando(): Promise<boolean> {
    return (await carregador.getAllHarnesses(MatProgressBarHarness)).length > 0;
  }

  async function clicar(texto: RegExp): Promise<void> {
    await (await carregador.getHarness(MatButtonHarness.with({ text: texto }))).click();
  }

  async function avisoCurto(): Promise<string> {
    return (await documento.getHarness(MatSnackBarHarness)).getMessage();
  }

  // A resposta de uma ação passa pelas promessas do diálogo antes de chegar à tela.
  async function responderAcao(pedido: TestRequest, corpo: object | null, status: number): Promise<void> {
    pedido.flush(corpo, { status, statusText: String(status) });
    await new Promise((pronto) => setTimeout(pronto));
    await roteador.fixture.whenStable();
  }

  it('deve mostrar a barra enquanto carrega e depois o usuario com as acoes do ativo', async () => {
    const pedido = leitura();
    const antesDaResposta = await carregando();

    await responder(pedido, ana);

    expect(antesDaResposta).toBe(true);
    expect(await carregando()).toBe(false);
    expect(texto('h1')).toBe('Ana Souza');
    expect(texto('nav.trilha')).toBe('Administração/Usuários/Ana Souza');
    expect(await acoes()).toEqual(['Editar', 'Trocar perfil', 'Desativar', 'Redefinir senha', 'Excluir']);
    expect(texto('ih-dados-usuario dd')).toBe('Ana');
    expect(texto('ih-aviso')).toBeUndefined();
  });

  it('deve oferecer reativar no lugar de desativar ao usuario desativado', async () => {
    await responder(leitura(), { ...ana, ativo: false });

    expect(await acoes()).toEqual(['Editar', 'Trocar perfil', 'Reativar', 'Redefinir senha', 'Excluir']);
  });

  it('deve mostrar o aviso e nenhuma acao para administrador do keycloak', async () => {
    await responder(leitura(), { ...ana, administradorKeycloak: true });

    expect(await acoes()).toEqual([]);
    expect(texto('ih-aviso span')).toBe('Este usuário é administrador do Keycloak: altere-o no console do Keycloak.');
    expect(texto('h1')).toBe('Ana Souza');
    expect(texto('ih-dados-usuario dd')).toBe('Ana');
  });

  it('deve mostrar usuario nao encontrado e voltar para usuarios', async () => {
    await responder(
      leitura(),
      { status: 404, codigo: 'usuarios.usuario_nao_encontrado', detail: 'Usuário não encontrado.' },
      404,
    );
    const aviso = texto('ih-cartao-aviso p span');
    const semDados = texto('ih-dados-usuario');
    const semAcoes = await acoes();

    await clicar(/Voltar para Usuários/);
    await roteador.fixture.whenStable();
    http.expectOne((pedido) => pedido.url === '/api/v1/usuarios').flush({ itens: [], pagina: 1, tamanhoPagina: 20, temProximaPagina: false });

    expect(aviso).toBe('Usuário não encontrado.');
    expect(semDados).toBeUndefined();
    expect(semAcoes).toEqual([]);
    expect(TestBed.inject(Router).url).toBe('/usuarios');
  });

  it('deve mostrar o texto do keycloak e carregar de novo pelo tentar de novo', async () => {
    await responder(leitura(), { status: 503, codigo: 'usuarios.keycloak_indisponivel' }, 503);
    const aviso = texto('ih-cartao-aviso p span');

    await clicar(/Tentar de novo/);
    await responder(leitura(), ana);

    expect(aviso).toBe('Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.');
    expect(texto('ih-cartao-aviso')).toBeUndefined();
    expect(texto('h1')).toBe('Ana Souza');
  });

  it('deve mostrar que nao foi possivel carregar o usuario quando a api falhar de outro jeito', async () => {
    await responder(leitura(), { status: 500, codigo: 'comum.erro_interno' }, 500);

    expect(texto('ih-cartao-aviso p span')).toBe('Não foi possível carregar o usuário.');
    expect(texto('ih-dados-usuario')).toBeUndefined();
  });

  it('deve levar ao acesso negado quando a api recusar o usuario', async () => {
    await responder(leitura(), { status: 403, codigo: 'comum.acesso_negado' }, 403);

    expect(TestBed.inject(Router).url).toBe('/acesso-negado?papel=hub.admin');
    expect(texto('p')).toBe('Acesso negado');
  });

  it('deve editar pelo dialogo e recarregar com o aviso curto', async () => {
    await responder(leitura(), ana);

    await clicar(/Editar/);
    const dialogo = await documento.getHarness(MatDialogHarness);
    const titulo = await dialogo.getTitleText();
    const nome = await dialogo.getHarness(MatFormFieldHarness.with({ floatingLabelText: /^Nome/ }));
    await (await nome.getControl(MatInputHarness))?.setValue('Ana Paula');
    await (await dialogo.getHarness(MatButtonHarness.with({ text: 'Salvar' }))).click();
    const edicao = http.expectOne({ method: 'PUT', url: `/api/v1/usuarios/${id}` });
    await responderAcao(edicao, null, 204);
    const aviso = await avisoCurto();
    await responder(leitura(), { ...ana, nome: 'Ana Paula' });

    expect(titulo).toBe('Editar usuário');
    expect(edicao.request.body).toEqual({ nome: 'Ana Paula', sobrenome: 'Souza', email: 'ana.souza@exemplo.com' });
    expect(aviso).toBe('Usuário alterado.');
    expect(texto('h1')).toBe('Ana Paula Souza');
  });

  it('deve trocar o perfil pelo dialogo e recarregar com o aviso curto', async () => {
    await responder(leitura(), ana);

    await clicar(/Trocar perfil/);
    const dialogo = await documento.getHarness(MatDialogHarness);
    const titulo = await dialogo.getTitleText();
    await (await dialogo.getHarness(MatRadioButtonHarness.with({ label: /^Administrador/ }))).check();
    await (await dialogo.getHarness(MatButtonHarness.with({ text: 'Trocar perfil' }))).click();
    const troca = http.expectOne({ method: 'PUT', url: `/api/v1/usuarios/${id}/perfil` });
    await responderAcao(troca, null, 204);
    const aviso = await avisoCurto();
    await responder(leitura(), { ...ana, perfil: 'Administrador' });

    expect(titulo).toBe('Trocar perfil');
    expect(troca.request.body).toEqual({ perfil: 'Administrador' });
    expect(aviso).toBe('Perfil alterado.');
    expect(texto('ih-dados-usuario dl:last-child dd')).toBe('Administrador');
  });

  async function confirmacao(): Promise<{ titulo: string; texto: string; dialogo: MatDialogHarness }> {
    const dialogo = await documento.getHarness(MatDialogHarness);
    return { titulo: await dialogo.getTitleText(), texto: await dialogo.getContentText(), dialogo };
  }

  async function confirmar(dialogo: MatDialogHarness, botao: string): Promise<void> {
    await (await dialogo.getHarness(MatButtonHarness.with({ text: botao }))).click();
  }

  function recusa(): string | undefined {
    return texto('ih-aviso.recusa span');
  }

  it('deve desativar depois da confirmacao e recarregar com o aviso curto', async () => {
    await responder(leitura(), ana);

    await clicar(/Desativar/);
    const { titulo, texto: conteudo, dialogo } = await confirmacao();
    const perigo = await (await dialogo.getHarness(MatButtonHarness.with({ text: 'Desativar' })).then((botao) => botao.host())).hasClass('botao-perigo');
    await confirmar(dialogo, 'Desativar');
    const desativacao = http.expectOne({ method: 'POST', url: `/api/v1/usuarios/${id}/desativacoes` });
    await responderAcao(desativacao, null, 204);
    const aviso = await avisoCurto();
    await responder(leitura(), { ...ana, ativo: false });

    expect(titulo).toBe('Desativar usuário');
    expect(conteudo).toContain('Ana Souza');
    expect(conteudo).toContain('ana.souza@exemplo.com');
    expect(conteudo).toContain('O usuário perde o acesso ao hub em até 5 minutos. Dá para reativar depois, com o mesmo perfil.');
    expect(perigo).toBe(true);
    expect(aviso).toBe('Usuário desativado.');
    expect(await acoes()).toEqual(['Editar', 'Trocar perfil', 'Reativar', 'Redefinir senha', 'Excluir']);
  });

  it('deve fechar a confirmacao sem chamar a api ao cancelar', async () => {
    await responder(leitura(), ana);

    await clicar(/Desativar/);
    const { dialogo } = await confirmacao();
    await confirmar(dialogo, 'Cancelar');

    http.expectNone(`/api/v1/usuarios/${id}/desativacoes`);
    expect(await documento.getAllHarnesses(MatDialogHarness)).toHaveLength(0);
    expect(await acoes()).toContain('Desativar');
  });

  it('deve reativar e recarregar com o aviso curto', async () => {
    await responder(leitura(), { ...ana, ativo: false });

    await clicar(/Reativar/);
    const reativacao = http.expectOne({ method: 'POST', url: `/api/v1/usuarios/${id}/reativacoes` });
    const semConfirmacao = await documento.getAllHarnesses(MatDialogHarness);
    const desabilitadasEsperando = await Promise.all(
      (await carregador.getAllHarnesses(MatButtonHarness.with({ ancestor: '.acoes' }))).map((botao) => botao.isDisabled()),
    );
    await responderAcao(reativacao, null, 204);
    const aviso = await avisoCurto();
    await responder(leitura(), ana);

    expect(semConfirmacao).toHaveLength(0);
    expect(desabilitadasEsperando).toEqual([true, true, true, true, true]);
    expect(aviso).toBe('Usuário reativado.');
    expect(await acoes()).toContain('Desativar');
  });

  it('deve mostrar a senha nova depois de confirmar redefinir senha', async () => {
    await responder(leitura(), { ...ana, trocaSenhaPendente: false });

    await clicar(/Redefinir senha/);
    const { titulo, texto: conteudo, dialogo } = await confirmacao();
    const perigo = await (await dialogo.getHarness(MatButtonHarness.with({ text: 'Redefinir senha' })).then((botao) => botao.host())).hasClass('botao-perigo');
    await confirmar(dialogo, 'Redefinir senha');
    await responderAcao(
      http.expectOne({ method: 'POST', url: `/api/v1/usuarios/${id}/senhas-temporarias` }),
      { senhaTemporaria: 'Hp4$wZ8k!Rt2#Nm6' },
      200,
    );
    const senha = await documento.getHarness(MatDialogHarness);
    const aviso = await avisoCurto();
    await responder(leitura(), ana);

    expect(titulo).toBe('Redefinir senha');
    expect(conteudo).toContain('Uma senha temporária nova substitui a atual, e o usuário cria uma senha nova no próximo login.');
    expect(perigo).toBe(false);
    expect(await senha.getTitleText()).toBe('Senha temporária');
    expect(await senha.getContentText()).toContain('Ana Souza');
    expect(await (await senha.getHarness(MatInputHarness)).getValue()).toBe('Hp4$wZ8k!Rt2#Nm6');
    expect(aviso).toBe('Senha redefinida.');
  });

  it('deve confirmar com o aviso de que nao tem volta e voltar para a lista depois de excluir', async () => {
    await responder(leitura(), ana);

    await clicar(/Excluir/);
    const { titulo, texto: conteudo, dialogo } = await confirmacao();
    const avisoVermelho = document.querySelector('ih-dialogo-confirmacao ih-aviso.aviso-erro span')?.textContent;
    await confirmar(dialogo, 'Excluir');
    await responderAcao(http.expectOne({ method: 'DELETE', url: `/api/v1/usuarios/${id}` }), null, 204);
    http.expectOne((pedido) => pedido.url === '/api/v1/usuarios').flush({ itens: [], pagina: 1, tamanhoPagina: 20, temProximaPagina: false });

    expect(titulo).toBe('Excluir usuário');
    expect(conteudo).toContain('O usuário é apagado do Keycloak e perde o acesso ao hub. A auditoria guarda o nome e o e-mail dele.');
    expect(avisoVermelho).toBe('Esta ação não tem volta. Para só tirar o acesso, use "Desativar".');
    expect(TestBed.inject(Router).url).toBe('/usuarios');
  });

  it('deve voltar a lista com o aviso curto depois de excluir', async () => {
    await responder(leitura(), ana);

    await clicar(/Excluir/);
    await confirmar((await confirmacao()).dialogo, 'Excluir');
    await responderAcao(http.expectOne({ method: 'DELETE', url: `/api/v1/usuarios/${id}` }), null, 204);
    http.expectOne((pedido) => pedido.url === '/api/v1/usuarios').flush({ itens: [], pagina: 1, tamanhoPagina: 20, temProximaPagina: false });
    await roteador.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/usuarios');
    expect(await avisoCurto()).toBe('Usuário excluído.');
  });

  it('deve mostrar a recusa da trava acima das acoes sem mudar a tela', async () => {
    const admin: Usuario = { ...ana, nome: 'Admin', sobrenome: 'Teste', perfil: 'Administrador', trocaSenhaPendente: false };
    await responder(leitura(), admin);

    await clicar(/Desativar/);
    await confirmar((await confirmacao()).dialogo, 'Desativar');
    await responderAcao(
      http.expectOne({ method: 'POST', url: `/api/v1/usuarios/${id}/desativacoes` }),
      { status: 422, codigo: 'usuarios.proprio_acesso', detail: 'Não é possível alterar o próprio acesso.' },
      422,
    );

    expect(recusa()).toBe('Não é possível alterar o próprio acesso.');
    expect((roteador.routeNativeElement as HTMLElement).querySelector('header + ih-aviso.recusa + ih-dados-usuario')).not.toBeNull();
    expect(texto('h1')).toBe('Admin Teste');
    expect(await acoes()).toEqual(['Editar', 'Trocar perfil', 'Desativar', 'Redefinir senha', 'Excluir']);
    expect(await carregador.getAllHarnesses(MatButtonHarness.with({ ancestor: '.acoes', disabled: true }))).toHaveLength(0);
  });

  it('deve fechar o dialogo e mostrar acima das acoes a recusa ao rebaixar o proprio admin', async () => {
    const admin: Usuario = { ...ana, nome: 'Admin', sobrenome: 'Teste', perfil: 'Administrador', trocaSenhaPendente: false };
    await responder(leitura(), admin);

    await clicar(/Trocar perfil/);
    const dialogo = await documento.getHarness(MatDialogHarness);
    await (await dialogo.getHarness(MatRadioButtonHarness.with({ label: /^Analista/ }))).check();
    await (await dialogo.getHarness(MatButtonHarness.with({ text: 'Trocar perfil' }))).click();
    await responderAcao(
      http.expectOne({ method: 'PUT', url: `/api/v1/usuarios/${id}/perfil` }),
      { status: 422, codigo: 'usuarios.proprio_acesso', detail: 'Não é possível alterar o próprio acesso.' },
      422,
    );

    expect(await documento.getAllHarnesses(MatDialogHarness)).toHaveLength(0);
    expect(recusa()).toBe('Não é possível alterar o próprio acesso.');
    expect((roteador.routeNativeElement as HTMLElement).querySelector('header + ih-aviso.recusa + ih-dados-usuario')).not.toBeNull();
    expect(texto('ih-dados-usuario dl:last-child dd')).toBe('Administrador');
  });

  it('deve mostrar o keycloak indisponivel acima das acoes e tirar a recusa na acao seguinte', async () => {
    await responder(leitura(), { ...ana, ativo: false });

    await clicar(/Reativar/);
    await responderAcao(
      http.expectOne({ method: 'POST', url: `/api/v1/usuarios/${id}/reativacoes` }),
      { status: 503, codigo: 'usuarios.keycloak_indisponivel' },
      503,
    );
    const comAFalha = recusa();
    await clicar(/Reativar/);
    const semARecusa = recusa();
    await responderAcao(http.expectOne({ method: 'POST', url: `/api/v1/usuarios/${id}/reativacoes` }), null, 204);
    await responder(leitura(), ana);

    expect(comAFalha).toBe('Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.');
    expect(semARecusa).toBeUndefined();
    expect(await avisoCurto()).toBe('Usuário reativado.');
  });
});
