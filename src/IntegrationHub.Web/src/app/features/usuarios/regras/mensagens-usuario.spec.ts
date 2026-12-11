import { ProblemaApi } from '../../../shared/regras/problema-api';
import { mensagemDaFalhaNaLista, mensagemDaFalhaNoDetalhe, mensagemDoErro } from './mensagens-usuario';

function problema(status: number, codigo: string | null = null): ProblemaApi {
  return { status, codigo, erros: {} };
}

describe('mensagensUsuario', () => {
  it('deve dar o texto do keycloak indisponivel para o 503', () => {
    const mensagem = mensagemDoErro(problema(503, 'usuarios.keycloak_indisponivel'));

    expect(mensagem).toBe('Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.');
  });

  it('deve dar o texto do email repetido do usuario nao encontrado e de cada trava', () => {
    const mensagens = [
      problema(409, 'usuarios.email_em_uso'),
      problema(404, 'usuarios.usuario_nao_encontrado'),
      problema(422, 'usuarios.proprio_acesso'),
      problema(422, 'usuarios.sem_administrador_ativo'),
      problema(422, 'usuarios.administrador_keycloak'),
    ].map(mensagemDoErro);

    expect(mensagens).toEqual([
      'Já existe um usuário com este e-mail.',
      'Usuário não encontrado.',
      'Não é possível alterar o próprio acesso.',
      'Não é possível: o hub ficaria sem administrador ativo.',
      'Não é possível alterar um administrador do Keycloak pelo hub.',
    ]);
  });

  it('deve dar o texto generico ao 422 sem trava conhecida e aos outros erros', () => {
    const mensagens = [
      problema(422, 'usuarios.outra_trava'),
      problema(422, 'toString'),
      problema(422),
      problema(400, 'comum.validacao'),
      problema(403),
      problema(500, 'comum.erro_interno'),
      problema(0),
    ].map(mensagemDoErro);

    expect(mensagens).toEqual(mensagens.map(() => 'Não foi possível concluir a ação.'));
  });

  it('deve dar o texto do keycloak ou o da lista quando a lista falhar', () => {
    const mensagens = [problema(503, 'usuarios.keycloak_indisponivel'), problema(500), problema(400), problema(0)].map(
      mensagemDaFalhaNaLista,
    );

    expect(mensagens).toEqual([
      'Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.',
      'Não foi possível carregar os usuários.',
      'Não foi possível carregar os usuários.',
      'Não foi possível carregar os usuários.',
    ]);
  });

  it('deve dar o texto do keycloak ou o do detalhe quando o detalhe falhar', () => {
    const mensagens = [problema(503, 'usuarios.keycloak_indisponivel'), problema(500), problema(0)].map(
      mensagemDaFalhaNoDetalhe,
    );

    expect(mensagens).toEqual([
      'Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.',
      'Não foi possível carregar o usuário.',
      'Não foi possível carregar o usuário.',
    ]);
  });
});
