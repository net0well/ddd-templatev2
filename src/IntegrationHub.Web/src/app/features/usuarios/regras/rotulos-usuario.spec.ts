import { rotuloPerfil, rotuloSituacao } from './rotulos-usuario';

describe('rotulosUsuario', () => {
  it('deve rotular os tres perfis', () => {
    const rotulos = (['Administrador', 'Analista', 'SemPerfil'] as const).map(rotuloPerfil);

    expect(rotulos).toEqual(['Administrador', 'Analista', 'Sem perfil']);
  });

  it('deve rotular o ativo e o desativado', () => {
    expect([rotuloSituacao(true), rotuloSituacao(false)]).toEqual(['Ativo', 'Desativado']);
  });
});
