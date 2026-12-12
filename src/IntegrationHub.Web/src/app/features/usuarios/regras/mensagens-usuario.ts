import { ProblemaApi } from '../../../shared/regras/problema-api';

const naoConcluida = 'Não foi possível concluir a ação.';
const keycloakIndisponivel = 'Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.';

// Texto de cada recusa, pelo código do 422.
const travas = new Map([
  ['usuarios.proprio_acesso', 'Não é possível alterar o próprio acesso.'],
  ['usuarios.sem_administrador_ativo', 'Não é possível: o hub ficaria sem administrador ativo.'],
  ['usuarios.administrador_keycloak', 'Não é possível alterar um administrador do Keycloak pelo hub.'],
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
      return keycloakIndisponivel;
    default:
      return naoConcluida;
  }
}

// Falha ao carregar a lista de usuários.
export function mensagemDaFalhaNaLista(problema: ProblemaApi): string {
  return problema.status === 503 ? keycloakIndisponivel : 'Não foi possível carregar os usuários.';
}

// Falha ao carregar o detalhe de um usuário.
export function mensagemDaFalhaNoDetalhe(problema: ProblemaApi): string {
  return problema.status === 503 ? keycloakIndisponivel : 'Não foi possível carregar o usuário.';
}
