import { Perfil, UsuarioResumo } from '../dados/usuario';

const rotulosPerfil: Record<Perfil, string> = {
  Administrador: 'Administrador',
  Analista: 'Analista',
  SemPerfil: 'Sem perfil',
};

export function rotuloPerfil(perfil: Perfil): string {
  return rotulosPerfil[perfil];
}

export function rotuloSituacao(ativo: boolean): string {
  return ativo ? 'Ativo' : 'Desativado';
}

// Nome e sobrenome; o usuário criado fora do hub pode não ter sobrenome.
export function nomeCompleto(usuario: Pick<UsuarioResumo, 'nome' | 'sobrenome'>): string {
  return `${usuario.nome} ${usuario.sobrenome}`.trim();
}
