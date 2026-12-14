import { ProblemaApi } from '../../../shared/regras/problema-api';
import { errosDoFormulario } from './erros-formulario';

function problema(
  status: number,
  codigo: string | null,
  erros: Record<string, string[]> = {},
): ProblemaApi {
  return { status, codigo, erros };
}

const doCriar = ['nome', 'sobrenome', 'email', 'perfil'] as const;
const doEditar = ['nome', 'sobrenome', 'email'] as const;

describe('errosFormulario', () => {
  it('deve por o email em uso no campo email', () => {
    const erros = errosDoFormulario(problema(409, 'usuarios.email_em_uso'), doCriar);

    expect(erros).toEqual({
      campos: [{ campo: 'email', mensagem: 'Já existe um usuário com este e-mail.' }],
      topo: null,
    });
  });

  it('deve por cada erro de validacao no seu campo e a recusa do keycloak no topo', () => {
    const erros = errosDoFormulario(
      problema(400, 'comum.validacao', {
        nome: ['O nome tem caracteres que o Keycloak não aceita.'],
        email: ['Informe um e-mail válido.', 'Use no máximo 254 caracteres.'],
        '': ['O Keycloak recusou os dados do usuário.'],
      }),
      doCriar,
    );

    expect(erros).toEqual({
      campos: [
        { campo: 'nome', mensagem: 'O nome tem caracteres que o Keycloak não aceita.' },
        { campo: 'email', mensagem: 'Informe um e-mail válido.' },
      ],
      topo: 'O Keycloak recusou os dados do usuário.',
    });
  });

  it('deve por no topo o erro de um campo que o formulario nao tem', () => {
    const erros = errosDoFormulario(
      problema(400, 'comum.validacao', { perfil: ['Escolha o perfil.'] }),
      doEditar,
    );

    expect(erros).toEqual({ campos: [], topo: 'Escolha o perfil.' });
  });

  it('deve por no topo o texto de cada outra recusa', () => {
    const topos = [
      problema(503, 'usuarios.keycloak_indisponivel'),
      problema(404, 'usuarios.usuario_nao_encontrado'),
      problema(500, 'comum.erro_interno'),
      problema(400, 'comum.validacao'),
      problema(0, null),
    ].map((recusa) => errosDoFormulario(recusa, doCriar));

    expect(topos).toEqual([
      {
        campos: [],
        topo: 'Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.',
      },
      { campos: [], topo: 'Usuário não encontrado.' },
      { campos: [], topo: 'Não foi possível concluir a ação.' },
      { campos: [], topo: 'Não foi possível concluir a ação.' },
      { campos: [], topo: 'Não foi possível concluir a ação.' },
    ]);
  });
});
