import { ProblemaApi } from '../../../shared/regras/problema-api';
import { mensagemDoErro } from './mensagens-usuario';

// Campos dos formulários de usuário que a Api pode recusar um a um.
export type CampoUsuario = 'nome' | 'sobrenome' | 'email' | 'perfil';

interface ErroCampo<TCampo extends CampoUsuario> {
  campo: TCampo;
  mensagem: string;
}

export interface ErrosFormulario<TCampo extends CampoUsuario> {
  campos: ErroCampo<TCampo>[];
  // O que não é de um campo do formulário, como a recusa do Keycloak e a falha de conexão; vai no alto do diálogo.
  topo: string | null;
}

// Recusa da Api a um formulário de usuário: o e-mail em uso e os erros de cada campo ficam no campo; o resto, no alto.
export function errosDoFormulario<TCampo extends CampoUsuario>(
  problema: ProblemaApi,
  campos: readonly TCampo[],
): ErrosFormulario<TCampo> {
  const email = campos.find((campo) => campo === 'email');
  if (problema.status === 409 && email)
    return { campos: [{ campo: email, mensagem: mensagemDoErro(problema) }], topo: null };
  if (problema.status !== 400) return { campos: [], topo: mensagemDoErro(problema) };

  const nosCampos = campos
    .filter((campo) => problema.erros[campo]?.length)
    .map((campo) => ({ campo, mensagem: problema.erros[campo][0] }));
  const foraDosCampos = Object.entries(problema.erros)
    .filter(
      ([chave, mensagens]) => !(campos as readonly string[]).includes(chave) && mensagens.length,
    )
    .map(([, mensagens]) => mensagens[0]);
  const nenhumErro = !nosCampos.length && !foraDosCampos.length;

  return {
    campos: nosCampos,
    topo: nenhumErro ? mensagemDoErro(problema) : (foraDosCampos[0] ?? null),
  };
}
