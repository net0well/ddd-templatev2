import { Perfil } from '../dados/usuario';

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
