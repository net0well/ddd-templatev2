import { Perfil } from '../../usuarios/dados/usuario';
import { rotuloPerfil } from '../../usuarios/regras/rotulos-usuario';
import { AcaoAuditoria, ResultadoAuditoria } from '../dados/registro-auditoria';

const rotulosAcao: Record<AcaoAuditoria, string> = {
  Criar: 'Criar',
  Editar: 'Editar',
  TrocarPerfil: 'Trocar perfil',
  Desativar: 'Desativar',
  Reativar: 'Reativar',
  RedefinirSenha: 'Redefinir senha',
  Excluir: 'Excluir',
};

// Opções do filtro de ação, na ordem acima.
export const acoesAuditoria = (Object.keys(rotulosAcao) as AcaoAuditoria[]).map((valor) => ({
  valor,
  rotulo: rotulosAcao[valor],
}));

const rotulosCampo: Record<string, string> = { nome: 'nome', sobrenome: 'sobrenome', email: 'e-mail' };

// Com o perfil dado, quando o registro tem: "Trocar perfil → Administrador".
export function rotuloAcao(acao: AcaoAuditoria, perfil: Perfil | null = null): string {
  return perfil ? `${rotulosAcao[acao]} → ${rotuloPerfil(perfil)}` : rotulosAcao[acao];
}

export function rotuloResultado(resultado: ResultadoAuditoria): string {
  return resultado === 'Sucesso' ? 'Sucesso' : 'Falha';
}

// "Campos: e-mail, sobrenome", em ordem alfabética; nulo quando nenhum campo mudou.
export function rotuloCampos(campos: string[]): string | null {
  if (!campos.length) return null;

  const rotulos = campos.map((campo) => rotulosCampo[campo] ?? campo).sort((a, b) => a.localeCompare(b, 'pt-BR'));

  return `Campos: ${rotulos.join(', ')}`;
}
