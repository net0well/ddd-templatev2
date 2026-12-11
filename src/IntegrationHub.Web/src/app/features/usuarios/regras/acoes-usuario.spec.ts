import { UsuarioResumo } from '../dados/usuario';
import { acoesDisponiveis } from './acoes-usuario';

function usuario(perfil: UsuarioResumo['perfil'], ativo: boolean): UsuarioResumo {
  return { id: `id-${perfil}-${ativo}`, nome: 'Ana', sobrenome: 'Souza', email: 'ana.souza@exemplo.com', perfil, ativo };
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
});
