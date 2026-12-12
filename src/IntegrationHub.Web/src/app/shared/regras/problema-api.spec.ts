import { ProblemaApi, problemaApi } from './problema-api';

describe('problemaApi', () => {
  it('deve ler os erros por campo do 400', () => {
    const porCampo = problemaApi(400, {
      status: 400,
      title: 'Dados inválidos',
      codigo: 'comum.validacao',
      traceId: '00-abc-01',
      errors: { nome: ['Informe o nome.'], email: ['Informe um e-mail válido.', 'Use até 254 caracteres.'] },
    });
    // O 400 do Keycloak vem com a chave vazia: o erro não é de um campo.
    const doKeycloak = problemaApi(400, { codigo: 'comum.validacao', errors: { '': ['O Keycloak recusou os dados do usuário.'] } });

    expect(porCampo).toEqual<ProblemaApi>({
      status: 400,
      codigo: 'comum.validacao',
      erros: { nome: ['Informe o nome.'], email: ['Informe um e-mail válido.', 'Use até 254 caracteres.'] },
    });
    expect(doKeycloak).toEqual<ProblemaApi>({
      status: 400,
      codigo: 'comum.validacao',
      erros: { '': ['O Keycloak recusou os dados do usuário.'] },
    });
  });

  it('deve ler o codigo do 409 do 422 e do 503', () => {
    const respostas = [
      [409, 'usuarios.email_em_uso'],
      [422, 'usuarios.proprio_acesso'],
      [422, 'usuarios.sem_administrador_ativo'],
      [503, 'usuarios.keycloak_indisponivel'],
    ] as const;

    const lidos = respostas.map(([status, codigo]) =>
      problemaApi(status, { status, title: 'Título', detail: 'Detalhe.', codigo, traceId: '00-abc-01' }),
    );

    expect(lidos).toEqual<ProblemaApi[]>(respostas.map(([status, codigo]) => ({ status, codigo, erros: {} })));
  });

  it('deve devolver sem codigo nem erros quando o corpo nao for problem details', () => {
    const corpos: unknown[] = [
      null,
      undefined,
      '',
      'Bad Gateway',
      ['usuarios.email_em_uso'],
      42,
      { message: 'erro' },
      { codigo: 42, errors: 'texto' },
      { errors: { nome: 'Informe o nome.', email: [1, 2] } },
    ];

    const lidos = corpos.map((corpo) => problemaApi(502, corpo));

    expect(lidos).toEqual<ProblemaApi[]>(corpos.map(() => ({ status: 502, codigo: null, erros: {} })));
  });
});
