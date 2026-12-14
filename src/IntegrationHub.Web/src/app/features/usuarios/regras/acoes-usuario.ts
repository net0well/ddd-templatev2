import { Usuario } from '../dados/usuario';

// Ações do detalhe do usuário, na ordem dos botões.
export type AcaoUsuario = 'editar' | 'trocar-perfil' | 'desativar' | 'reativar' | 'redefinir-senha' | 'excluir';

// Desativar só no ativo e reativar só no desativado; as outras valem para todos, inclusive para o próprio usuário: a
// recusa das travas vem da Api. O administrador do Keycloak não tem ação: ele só muda pelo console do Keycloak.
export function acoesDisponiveis(usuario: Pick<Usuario, 'ativo' | 'administradorKeycloak'>): AcaoUsuario[] {
  if (usuario.administradorKeycloak) return [];

  return ['editar', 'trocar-perfil', usuario.ativo ? 'desativar' : 'reativar', 'redefinir-senha', 'excluir'];
}
