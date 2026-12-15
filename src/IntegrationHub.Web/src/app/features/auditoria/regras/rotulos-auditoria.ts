import { Perfil } from '../../usuarios/dados/usuario';
import { rotuloPerfil } from '../../usuarios/regras/rotulos-usuario';
import { AcaoAuditoria, ObjetoAuditoria, RegistroAuditoria, ResultadoAuditoria } from '../dados/registro-auditoria';

const rotulosAcao: Record<AcaoAuditoria, string> = {
  Criar: 'Criar',
  Editar: 'Editar',
  TrocarPerfil: 'Trocar perfil',
  Desativar: 'Desativar',
  Reativar: 'Reativar',
  RedefinirSenha: 'Redefinir senha',
  Excluir: 'Excluir',
  Atualizar: 'Atualizar',
  Consultar: 'Consultar',
};

const rotulosObjeto: Record<ObjetoAuditoria, string> = {
  Usuario: 'Usuário',
  Conta: 'Conta',
  Contato: 'Contato',
  Oportunidade: 'Oportunidade',
  Lead: 'Lead',
  Caso: 'Caso',
  Produto: 'Produto',
  PrecoProduto: 'Preços do produto',
};

// Opções do filtro de ação, na ordem acima.
export const acoesAuditoria = (Object.keys(rotulosAcao) as AcaoAuditoria[]).map((valor) => ({
  valor,
  rotulo: rotulosAcao[valor],
}));

const rotulosCampo: Record<string, string> = {
  nome: 'nome',
  sobrenome: 'sobrenome',
  email: 'e-mail',
  telefone: 'telefone',
  site: 'site',
  setor: 'setor',
  cargo: 'cargo',
  etapa: 'etapa',
  valor: 'valor',
  dataFechamento: 'data de fechamento',
};

// Com o perfil dado, quando o registro tem: "Trocar perfil → Administrador".
export function rotuloAcao(acao: AcaoAuditoria, perfil: Perfil | null = null): string {
  return perfil ? `${rotulosAcao[acao]} → ${rotuloPerfil(perfil)}` : rotulosAcao[acao];
}

export function rotuloObjeto(objeto: ObjetoAuditoria): string {
  return rotulosObjeto[objeto];
}

// O usuário pelo nome e e-mail guardados (sem nome, um travessão); o objeto do Salesforce pelo rótulo e o idCrm, que a
// consulta de uma lista não tem.
export function alvoRegistro(registro: RegistroAuditoria): { nome: string; detalhe: string | null } {
  if (registro.objeto === 'Usuario') return { nome: registro.alvoNome ?? '—', detalhe: registro.alvoEmail };

  return { nome: rotuloObjeto(registro.objeto), detalhe: registro.alvoId };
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
