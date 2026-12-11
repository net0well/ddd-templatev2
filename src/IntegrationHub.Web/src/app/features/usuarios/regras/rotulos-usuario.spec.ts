import { nomeCompleto, rotuloPerfil, rotuloSituacao } from './rotulos-usuario';

describe('rotulosUsuario', () => {
  it('deve rotular os tres perfis', () => {
    const rotulos = (['Administrador', 'Analista', 'SemPerfil'] as const).map(rotuloPerfil);

    expect(rotulos).toEqual(['Administrador', 'Analista', 'Sem perfil']);
  });

  it('deve rotular o ativo e o desativado', () => {
    expect([rotuloSituacao(true), rotuloSituacao(false)]).toEqual(['Ativo', 'Desativado']);
  });

  it('deve juntar o nome e o sobrenome', () => {
    const nomes = [
      nomeCompleto({ nome: 'Fábio', sobrenome: 'Nogueira' }),
      nomeCompleto({ nome: 'Admin', sobrenome: '' }),
    ];

    expect(nomes).toEqual(['Fábio Nogueira', 'Admin']);
  });
});
