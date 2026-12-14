import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Observable } from 'rxjs';
import { WINDOW_LOCATION } from '../../../core/browser/window-location';
import { csrfInterceptor } from '../../../core/http/csrf.interceptor';
import { sessaoExpiradaInterceptor } from '../../../core/http/sessao-expirada.interceptor';
import { Pagina } from '../../../shared/paginador/pagina';
import { ProblemaApi } from '../../../shared/regras/problema-api';
import { Usuario, UsuarioCriado, UsuarioResumo } from './usuario';
import { UsuariosService } from './usuarios.service';

const id = '0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77';

const consulta: UsuarioResumo = {
  id,
  nome: 'Consulta',
  sobrenome: 'Teste',
  email: 'consulta.teste@integrationhub.local',
  perfil: 'Analista',
  ativo: true,
};

describe('UsuariosService', () => {
  let service: UsuariosService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor, sessaoExpiradaInterceptor])),
        provideHttpClientTesting(),
        { provide: WINDOW_LOCATION, useValue: { assign: vi.fn(), pathname: '/usuarios', search: '' } },
      ],
    });
    service = TestBed.inject(UsuariosService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  // O que a chamada devolveu, o erro que ela deu e se terminou.
  function chamar<T>(chamada: Observable<T>): { valores: T[]; erros: unknown[]; terminou: () => boolean } {
    const valores: T[] = [];
    const erros: unknown[] = [];
    let terminou = false;
    chamada.subscribe({
      next: (valor) => valores.push(valor),
      error: (erro: unknown) => erros.push(erro),
      complete: () => (terminou = true),
    });

    return { valores, erros, terminou: () => terminou };
  }

  function resumo(pedido: TestRequest): string[] {
    return [pedido.request.method, pedido.request.urlWithParams, pedido.request.headers.get('X-CSRF') ?? ''];
  }

  it('deve listar pela api com a busca a pagina e vinte por pagina', () => {
    const pagina: Pagina<UsuarioResumo> = { itens: [consulta], pagina: 2, tamanhoPagina: 20, temProximaPagina: true };

    const comBusca = chamar(service.listar('  consulta ', 2));
    const pedidoComBusca = http.expectOne((pedido) => pedido.url === '/api/v1/usuarios');
    const pedidoResumido = resumo(pedidoComBusca);
    pedidoComBusca.flush(pagina);
    const semBusca = chamar(service.listar('   ', 1));
    const pedidoSemBusca = http.expectOne((pedido) => pedido.url === '/api/v1/usuarios');
    const semBuscaResumido = resumo(pedidoSemBusca);
    pedidoSemBusca.flush({ itens: [], pagina: 1, tamanhoPagina: 20, temProximaPagina: false });

    // O caminho é relativo: a chamada vai ao Bff, que a repassa para a Api com o token da sessão.
    expect(pedidoResumido).toEqual(['GET', '/api/v1/usuarios?pagina=2&tamanhoPagina=20&busca=consulta', '1']);
    expect(semBuscaResumido).toEqual(['GET', '/api/v1/usuarios?pagina=1&tamanhoPagina=20', '1']);
    expect(comBusca.valores).toEqual([pagina]);
    expect(semBusca.valores).toEqual([{ itens: [], pagina: 1, tamanhoPagina: 20, temProximaPagina: false }]);
  });

  it('deve obter o usuario pelo id', () => {
    const usuario: Usuario = {
      ...consulta,
      criadoEm: '2026-12-10T14:03:27Z',
      trocaSenhaPendente: true,
      administradorKeycloak: false,
    };

    const obtido = chamar(service.obter(id));
    const pedido = http.expectOne(`/api/v1/usuarios/${id}`);
    const pedidoResumido = resumo(pedido);
    pedido.flush(usuario);
    // O id vai escapado no caminho.
    chamar(service.obter('a/b?c'));
    const escapado = http.expectOne('/api/v1/usuarios/a%2Fb%3Fc');
    escapado.flush(usuario);

    expect(pedidoResumido).toEqual(['GET', `/api/v1/usuarios/${id}`, '1']);
    expect(obtido.valores).toEqual([usuario]);
  });

  it('deve criar com nome sobrenome email e perfil e devolver a senha temporaria', () => {
    const criado: UsuarioCriado = { id, senhaTemporaria: 'k7#Rm2Qx9!pWz4Ty', perfilAtribuido: true };

    const criacao = chamar(
      service.criar({ nome: 'Ana', sobrenome: 'Teste', email: 'ana.teste@exemplo.com', perfil: 'Analista' }),
    );
    const pedido = http.expectOne('/api/v1/usuarios');
    const pedidoResumido = resumo(pedido);
    const corpo: unknown = pedido.request.body;
    pedido.flush(criado, { status: 201, statusText: 'Created' });

    expect(pedidoResumido).toEqual(['POST', '/api/v1/usuarios', '1']);
    expect(corpo).toEqual({ nome: 'Ana', sobrenome: 'Teste', email: 'ana.teste@exemplo.com', perfil: 'Analista' });
    expect(criacao.valores).toEqual([criado]);
  });

  it('deve editar trocar o perfil desativar reativar e excluir pelos caminhos da api', () => {
    const chamadas = [
      chamar(service.editar(id, { nome: 'Ana', sobrenome: 'Souza', email: 'ana.souza@exemplo.com' })),
      chamar(service.trocarPerfil(id, 'Administrador')),
      chamar(service.desativar(id)),
      chamar(service.reativar(id)),
      chamar(service.excluir(id)),
    ];
    const pedidos = http.match(() => true);
    const vistos = pedidos.map((pedido) => [...resumo(pedido), pedido.request.body]);
    pedidos.forEach((pedido) => pedido.flush(null, { status: 204, statusText: 'No Content' }));

    expect(vistos).toEqual([
      ['PUT', `/api/v1/usuarios/${id}`, '1', { nome: 'Ana', sobrenome: 'Souza', email: 'ana.souza@exemplo.com' }],
      ['PUT', `/api/v1/usuarios/${id}/perfil`, '1', { perfil: 'Administrador' }],
      ['POST', `/api/v1/usuarios/${id}/desativacoes`, '1', null],
      ['POST', `/api/v1/usuarios/${id}/reativacoes`, '1', null],
      ['DELETE', `/api/v1/usuarios/${id}`, '1', null],
    ]);
    expect(chamadas.map((chamada) => [chamada.erros, chamada.terminou()])).toEqual(chamadas.map(() => [[], true]));
  });

  it('deve redefinir a senha e devolver a senha nova', () => {
    const redefinicao = chamar(service.redefinirSenha(id));
    const pedido = http.expectOne(`/api/v1/usuarios/${id}/senhas-temporarias`);
    const pedidoResumido = [...resumo(pedido), pedido.request.body];
    pedido.flush({ senhaTemporaria: 'Zx8$Nq3Lm7#Rt2Wy' });

    expect(pedidoResumido).toEqual(['POST', `/api/v1/usuarios/${id}/senhas-temporarias`, '1', null]);
    expect(redefinicao.valores).toEqual([{ senhaTemporaria: 'Zx8$Nq3Lm7#Rt2Wy' }]);
  });

  it('deve devolver o erro da api como problema', () => {
    const repetido = chamar(
      service.criar({ nome: 'Ana', sobrenome: 'Teste', email: 'ana.teste@exemplo.com', perfil: 'Analista' }),
    );
    http.expectOne('/api/v1/usuarios').flush(
      { status: 409, title: 'Conflito', detail: 'Já existe um usuário com este e-mail.', codigo: 'usuarios.email_em_uso' },
      { status: 409, statusText: 'Conflict' },
    );
    const invalido = chamar(service.editar(id, { nome: '', sobrenome: 'Teste', email: 'ana' }));
    http.expectOne(`/api/v1/usuarios/${id}`).flush(
      { status: 400, codigo: 'comum.validacao', errors: { nome: ['Informe o nome.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    const travado = chamar(service.desativar(id));
    http.expectOne(`/api/v1/usuarios/${id}/desativacoes`).flush(
      { status: 422, codigo: 'usuarios.proprio_acesso', detail: 'Não é possível alterar o próprio acesso.' },
      { status: 422, statusText: 'Unprocessable Entity' },
    );
    const semKeycloak = chamar(service.listar('', 1));
    http.expectOne((pedido) => pedido.url === '/api/v1/usuarios').flush(
      { status: 503, codigo: 'usuarios.keycloak_indisponivel' },
      { status: 503, statusText: 'Service Unavailable' },
    );
    const semPapel = chamar(service.obter(id));
    http.expectOne(`/api/v1/usuarios/${id}`).flush(null, { status: 403, statusText: 'Forbidden' });
    const semConexao = chamar(service.excluir(id));
    http.expectOne(`/api/v1/usuarios/${id}`).error(new ProgressEvent('error'));

    expect([repetido, invalido, travado, semKeycloak, semPapel, semConexao].map((chamada) => chamada.erros)).toEqual<
      ProblemaApi[][]
    >([
      [{ status: 409, codigo: 'usuarios.email_em_uso', erros: {} }],
      [{ status: 400, codigo: 'comum.validacao', erros: { nome: ['Informe o nome.'] } }],
      [{ status: 422, codigo: 'usuarios.proprio_acesso', erros: {} }],
      [{ status: 503, codigo: 'usuarios.keycloak_indisponivel', erros: {} }],
      [{ status: 403, codigo: null, erros: {} }],
      [{ status: 0, codigo: null, erros: {} }],
    ]);
  });
});
