import { ProblemaApi } from '../../../shared/regras/problema-api';

const naoConcluida = 'Não foi possível concluir a ação.';

// Texto de cada trava, pelo código do 422.
const travas = new Map([
  ['usuarios.proprio_acesso', 'Não é possível alterar o próprio acesso.'],
  ['usuarios.sem_administrador_ativo', 'Não é possível: o hub ficaria sem administrador ativo.'],
]);

// Erro de uma ação da gestão de usuários em texto para a tela.
export function mensagemDoErro(problema: ProblemaApi): string {
  switch (problema.status) {
    case 404:
      return 'Usuário não encontrado.';
    case 409:
      return 'Já existe um usuário com este e-mail.';
    case 422:
      return travas.get(problema.codigo ?? '') ?? naoConcluida;
    case 503:
      return 'Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.';
    default:
      return naoConcluida;
  }
}
