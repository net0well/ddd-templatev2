import { Usuario } from '../dados/usuario';
import { acoesDisponiveis } from './acoes-usuario';

function usuario(perfil: Usuario['perfil'], ativo: boolean, administradorKeycloak = false): Usuario {
  return {
    id: `id-${perfil}-${ativo}`,
    nome: 'Ana',
    sobrenome: 'Souza',
    email: 'ana.souza@exemplo.com',
    perfil,
    ativo,
    criadoEm: '2026-12-09T14:21:07Z',
    trocaSenhaPendente: false,
    administradorKeycloak,
  };
}

describe('acoesUsuario', () => {
  it('deve oferecer desativar so ao ativo e reativar so ao desativado', () => {
    const doAtivo = acoesDisponiveis(usuario('Analista', true));
    const doDesativado = acoesDisponiveis(usuario('Analista', false));

    expect(doAtivo).toEqual(['editar', 'trocar-perfil', 'desativar', 'redefinir-senha', 'excluir']);
    expect(doDesativado).toEqual(['editar', 'trocar-perfil', 'reativar', 'redefinir-senha', 'excluir']);
  });

  it('deve oferecer editar trocar perfil redefinir senha e excluir em qualquer perfil e situacao', () => {
    const perfis = ['Administrador', 'Analista', 'SemPerfil'] as const;
    const combinacoes = perfis.flatMap((perfil) => [usuario(perfil, true), usuario(perfil, false)]);

    const semASituacao = combinacoes.map((alvo) =>
      acoesDisponiveis(alvo).filter((acao) => acao !== 'desativar' && acao !== 'reativar'),
    );

    expect(semASituacao).toEqual(combinacoes.map(() => ['editar', 'trocar-perfil', 'redefinir-senha', 'excluir']));
  });

  it('deve nao oferecer nenhuma acao ao administrador do keycloak em qualquer perfil e situacao', () => {
    const perfis = ['Administrador', 'Analista', 'SemPerfil'] as const;
    const administradores = perfis.flatMap((perfil) => [usuario(perfil, true, true), usuario(perfil, false, true)]);

    const acoes = administradores.map((alvo) => acoesDisponiveis(alvo));

    expect(acoes).toEqual(administradores.map(() => []));
  });
});
