import { RegistroAuditoria } from '../dados/registro-auditoria';
import { acoesAuditoria, alvoRegistro, rotuloAcao, rotuloCampos, rotuloObjeto, rotuloResultado } from './rotulos-auditoria';

const usuario: RegistroAuditoria = {
  id: '01938a52-3b1d-7c9e-8a7f-1d2c3b4a5e60',
  quando: '2026-12-10T15:22:25.123+00:00',
  acao: 'Desativar',
  objeto: 'Usuario',
  autorNome: 'Admin Teste',
  alvoId: '0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77',
  alvoNome: 'Tatiane Gomes',
  alvoEmail: 'tatiane.gomes@exemplo.com',
  resultado: 'Sucesso',
  camposAlterados: [],
  perfil: null,
  traceId: 'f17cf7c75511da9f565c73ad3e62217b',
};

describe('rotulosAuditoria', () => {
  it('deve rotular cada acao', () => {
    const acoes = [
      'Criar',
      'Editar',
      'TrocarPerfil',
      'Desativar',
      'Reativar',
      'RedefinirSenha',
      'Excluir',
      'Atualizar',
      'Consultar',
    ] as const;

    expect(acoes.map((acao) => rotuloAcao(acao))).toEqual([
      'Criar',
      'Editar',
      'Trocar perfil',
      'Desativar',
      'Reativar',
      'Redefinir senha',
      'Excluir',
      'Atualizar',
      'Consultar',
    ]);
  });

  it('deve oferecer as nove acoes no filtro com atualizar e consultar depois das acoes de usuario', () => {
    expect(acoesAuditoria.map(({ valor, rotulo }) => `${valor}:${rotulo}`)).toEqual([
      'Criar:Criar',
      'Editar:Editar',
      'TrocarPerfil:Trocar perfil',
      'Desativar:Desativar',
      'Reativar:Reativar',
      'RedefinirSenha:Redefinir senha',
      'Excluir:Excluir',
      'Atualizar:Atualizar',
      'Consultar:Consultar',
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

  it('deve rotular os campos da atualizacao em ordem alfabetica', () => {
    expect(rotuloCampos(['nome', 'telefone', 'site', 'setor'])).toBe('Campos: nome, setor, site, telefone');
    expect(rotuloCampos(['email', 'telefone', 'cargo'])).toBe('Campos: cargo, e-mail, telefone');
    expect(rotuloCampos(['etapa', 'valor', 'dataFechamento'])).toBe('Campos: data de fechamento, etapa, valor');
    expect(rotuloCampos(['nome', 'telefone', 'site', 'setor', 'email', 'cargo', 'etapa', 'valor', 'dataFechamento'])).toBe(
      'Campos: cargo, data de fechamento, e-mail, etapa, nome, setor, site, telefone, valor',
    );
  });

  it('deve rotular cada objeto', () => {
    const objetos = ['Usuario', 'Conta', 'Contato', 'Oportunidade', 'Lead', 'Caso', 'Produto', 'PrecoProduto'] as const;

    expect(objetos.map((objeto) => rotuloObjeto(objeto))).toEqual([
      'Usuário',
      'Conta',
      'Contato',
      'Oportunidade',
      'Lead',
      'Caso',
      'Produto',
      'Preços do produto',
    ]);
  });

  it('deve mostrar o usuario pelo nome e e-mail e o objeto do salesforce pelo rotulo e o id crm', () => {
    const doSalesforce = (objeto: RegistroAuditoria['objeto'], alvoId: string | null): RegistroAuditoria => ({
      ...usuario,
      objeto,
      alvoId,
      alvoNome: null,
      alvoEmail: null,
    });

    expect(alvoRegistro(usuario)).toEqual({ nome: 'Tatiane Gomes', detalhe: 'tatiane.gomes@exemplo.com' });
    expect(alvoRegistro({ ...usuario, alvoNome: null, alvoEmail: null })).toEqual({ nome: '—', detalhe: null });
    expect(alvoRegistro(doSalesforce('Conta', '001gL00002ICAD7QAP'))).toEqual({ nome: 'Conta', detalhe: '001gL00002ICAD7QAP' });
    expect(alvoRegistro(doSalesforce('Contato', '003gL00001MkfZGQAZ'))).toEqual({ nome: 'Contato', detalhe: '003gL00001MkfZGQAZ' });
    expect(alvoRegistro(doSalesforce('Oportunidade', '006gL00000aqXzFQAU'))).toEqual({
      nome: 'Oportunidade',
      detalhe: '006gL00000aqXzFQAU',
    });
    expect(alvoRegistro(doSalesforce('Lead', '00QgL00000m8lSjUAI'))).toEqual({ nome: 'Lead', detalhe: '00QgL00000m8lSjUAI' });
    expect(alvoRegistro(doSalesforce('Caso', '500gL00001naJnSQAU'))).toEqual({ nome: 'Caso', detalhe: '500gL00001naJnSQAU' });
    expect(alvoRegistro(doSalesforce('Produto', '01tgL00000WUBbVQAX'))).toEqual({ nome: 'Produto', detalhe: '01tgL00000WUBbVQAX' });
    expect(alvoRegistro(doSalesforce('PrecoProduto', '01tgL00000WUBbVQAX'))).toEqual({
      nome: 'Preços do produto',
      detalhe: '01tgL00000WUBbVQAX',
    });
    // A consulta de uma lista não tem idCrm: só o objeto.
    expect(alvoRegistro(doSalesforce('Lead', null))).toEqual({ nome: 'Lead', detalhe: null });
  });

  it('deve listar os campos alterados pelo nome da tela', () => {
    expect(rotuloCampos(['nome', 'sobrenome', 'email'])).toBe('Campos: e-mail, nome, sobrenome');
    expect(rotuloCampos(['sobrenome', 'email'])).toBe('Campos: e-mail, sobrenome');
    expect(rotuloCampos(['sobrenome'])).toBe('Campos: sobrenome');
    expect(rotuloCampos([])).toBeNull();
  });
});
