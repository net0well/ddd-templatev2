import { acoesAuditoria, rotuloAcao, rotuloCampos, rotuloResultado } from './rotulos-auditoria';

describe('rotulosAuditoria', () => {
  it('deve rotular cada acao', () => {
    const acoes = ['Criar', 'Editar', 'TrocarPerfil', 'Desativar', 'Reativar', 'RedefinirSenha', 'Excluir'] as const;

    expect(acoes.map((acao) => rotuloAcao(acao))).toEqual([
      'Criar',
      'Editar',
      'Trocar perfil',
      'Desativar',
      'Reativar',
      'Redefinir senha',
      'Excluir',
    ]);
  });

  it('deve oferecer as sete acoes no filtro na ordem da gestao de usuarios', () => {
    expect(acoesAuditoria.map(({ valor, rotulo }) => `${valor}:${rotulo}`)).toEqual([
      'Criar:Criar',
      'Editar:Editar',
      'TrocarPerfil:Trocar perfil',
      'Desativar:Desativar',
      'Reativar:Reativar',
      'RedefinirSenha:Redefinir senha',
      'Excluir:Excluir',
    ]);
  });

  it('deve juntar o perfil dado a acao', () => {
    expect(rotuloAcao('TrocarPerfil', 'Administrador')).toBe('Trocar perfil → Administrador');
    expect(rotuloAcao('Criar', 'Analista')).toBe('Criar → Analista');
    expect(rotuloAcao('TrocarPerfil', null)).toBe('Trocar perfil');
    expect(rotuloAcao('Desativar', null)).toBe('Desativar');
  });

  it('deve rotular os dois resultados', () => {
    expect([rotuloResultado('Sucesso'), rotuloResultado('Falha')]).toEqual(['Sucesso', 'Falha']);
  });

  it('deve listar os campos alterados pelo nome da tela', () => {
    expect(rotuloCampos(['nome', 'sobrenome', 'email'])).toBe('Campos: e-mail, nome, sobrenome');
    expect(rotuloCampos(['sobrenome', 'email'])).toBe('Campos: e-mail, sobrenome');
    expect(rotuloCampos(['sobrenome'])).toBe('Campos: sobrenome');
    expect(rotuloCampos([])).toBeNull();
  });
});
