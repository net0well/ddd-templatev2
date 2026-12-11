import { UsuarioResumo } from '../dados/usuario';

// Ações do detalhe do usuário, na ordem dos botões.
export type AcaoUsuario = 'editar' | 'trocar-perfil' | 'desativar' | 'reativar' | 'redefinir-senha' | 'excluir';

// Desativar só no ativo e reativar só no desativado; as outras valem para todos, inclusive para o próprio usuário: a
// recusa das travas vem da Api.
export function acoesDisponiveis(usuario: Pick<UsuarioResumo, 'ativo'>): AcaoUsuario[] {
  return ['editar', 'trocar-perfil', usuario.ativo ? 'desativar' : 'reativar', 'redefinir-senha', 'excluir'];
}
