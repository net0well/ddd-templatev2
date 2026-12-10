import { Dependencia, ResultadoConsulta } from '../dados/status';
import { HistoricoSessao } from './historico-sessao';

// Uma verificação a cada 30 s a partir de 23:10:30 UTC, com o horário de Brasília na hora da consulta (as horas do
// histórico saem em UTC).
const inicio = new Date('2026-12-09T20:10:30-03:00');

function hora(indice: number): Date {
  return new Date(inicio.getTime() + 30_000 * indice);
}

function respondida(indice: number, ...dependencias: Dependencia[]): ResultadoConsulta {
  return {
    situacao: 'ok',
    status: {
      aplicacao: 'IntegrationHub',
      ambiente: 'Production',
      versao: '1.0.0+0de3ba1',
      dataDaVersao: null,
      dependencias,
      conectores: ['Salesforce'],
    },
    verificadoEm: hora(indice),
  };
}

function apiSemResposta(indice: number): ResultadoConsulta {
  return { situacao: 'api-indisponivel', verificadoEm: hora(indice) };
}

function conectada(nome: string, tempoDeRespostaEmMs: number): Dependencia {
  return { nome, situacao: 'Conectado', tempoDeRespostaEmMs };
}

function comErro(nome: string, tempoDeRespostaEmMs: number): Dependencia {
  return { nome, situacao: 'Erro', tempoDeRespostaEmMs };
}

function registrar(...verificacoes: ResultadoConsulta[]): HistoricoSessao {
  return verificacoes.reduce((historico, verificacao) => historico.registrar(verificacao), new HistoricoSessao());
}

describe('HistoricoSessao', () => {
  it('deve guardar as ultimas 60 verificacoes', () => {
    let com60 = registrar(respondida(0, conectada('PostgreSQL', 12), comErro('RabbitMQ', 3002)));
    for (let indice = 1; indice < 60; indice++)
      com60 = com60.registrar(respondida(indice, conectada('PostgreSQL', 12), conectada('RabbitMQ', 8)));

    const com61 = com60.registrar(respondida(60, conectada('PostgreSQL', 12), conectada('RabbitMQ', 8)));

    expect(com60.quantidade).toBe(60);
    expect(com60.celulas('RabbitMQ')).toHaveLength(60);
    expect(com60.celulas('RabbitMQ')[0]).toBe('erro');
    expect(com60.verificacoesNaSessao).toBe('60 (desde 23:10:30 UTC)');
    expect(com60.disponibilidadeGeral).toBe('98,3% (59 de 60 verificações)');
    // A 61ª tira a mais antiga, que tinha o erro.
    expect(com61.quantidade).toBe(60);
    expect(com61.celulas('RabbitMQ')).toEqual(Array<string>(60).fill('conectado'));
    expect(com61.verificacoesNaSessao).toBe('60 (desde 23:11:00 UTC)');
    expect(com61.disponibilidadeGeral).toBe('100% (60 de 60 verificações)');
    expect(com61.rotulosDasSeries).toHaveLength(60);
    expect(com61.rotulosDasSeries[0]).toBe('23:11');
    expect(com61.rotulosDasSeries[59]).toBe('23:40');
    // Registrar devolve um histórico novo; o anterior fica como estava.
    expect(com60.verificacoesNaSessao).toBe('60 (desde 23:10:30 UTC)');
    // Uma aba nova (ou a página recarregada) começa do zero.
    expect(new HistoricoSessao().quantidade).toBe(0);
  });

  it('deve calcular a disponibilidade de cada dependencia', () => {
    let sessaoCheia = new HistoricoSessao();
    for (let indice = 0; indice < 60; indice++) {
      sessaoCheia = sessaoCheia.registrar(
        respondida(
          indice,
          conectada('PostgreSQL', 12),
          indice === 10 || indice === 20 ? comErro('RabbitMQ', 3002) : conectada('RabbitMQ', 8),
          indice % 2 === 0 ? comErro('Keycloak', 5000) : conectada('Keycloak', 41),
        ),
      );
    }
    const comApiSemResposta = registrar(
      respondida(0, conectada('PostgreSQL', 10), conectada('RabbitMQ', 6)),
      respondida(1, conectada('PostgreSQL', 12), comErro('RabbitMQ', 3001)),
      apiSemResposta(2),
      respondida(3, conectada('PostgreSQL', 11), conectada('RabbitMQ', 7), conectada('Redis', 3)),
    );
    const semRespostaNaUltima = comApiSemResposta.registrar(apiSemResposta(4));

    expect(sessaoCheia.disponibilidadeDe('PostgreSQL')).toBe('100%');
    expect(sessaoCheia.disponibilidadeDe('RabbitMQ')).toBe('96,7%');
    expect(sessaoCheia.disponibilidadeDe('Keycloak')).toBe('50%');
    // Só contam as verificações em que a Api respondeu trazendo a dependência.
    expect(comApiSemResposta.disponibilidadeDe('PostgreSQL')).toBe('100%');
    expect(comApiSemResposta.disponibilidadeDe('RabbitMQ')).toBe('66,7%');
    expect(comApiSemResposta.disponibilidadeDe('Redis')).toBe('100%');
    expect(comApiSemResposta.disponibilidadeDe('Outra')).toBe('—');
    expect(comApiSemResposta.semDadosNaTabela).toBeNull();
    expect(semRespostaNaUltima.semDadosNaTabela).toBe('Sem dados: a Api não respondeu na última verificação.');
  });

  it('deve calcular a disponibilidade na sessao', () => {
    let sessaoCheia = new HistoricoSessao();
    for (let indice = 0; indice < 60; indice++) {
      sessaoCheia = sessaoCheia.registrar(
        indice === 15
          ? respondida(indice, conectada('PostgreSQL', 12), comErro('RabbitMQ', 3002))
          : indice === 40
            ? apiSemResposta(indice)
            : respondida(indice, conectada('PostgreSQL', 12), conectada('RabbitMQ', 8)),
      );
    }

    // Conta a verificação em que a Api respondeu com todas as dependências conectadas.
    expect(sessaoCheia.disponibilidadeGeral).toBe('96,7% (58 de 60 verificações)');
    expect(registrar(respondida(0, conectada('PostgreSQL', 12))).disponibilidadeGeral).toBe('100% (1 de 1 verificação)');
    expect(registrar(apiSemResposta(0)).disponibilidadeGeral).toBe('0% (0 de 1 verificação)');
    expect(
      registrar(respondida(0, conectada('PostgreSQL', 12)), respondida(1, comErro('PostgreSQL', 5000))).disponibilidadeGeral,
    ).toBe('50% (1 de 2 verificações)');
  });

  it('deve calcular o tempo medio e as verificacoes na sessao', () => {
    const historico = registrar(
      apiSemResposta(0),
      respondida(1, conectada('PostgreSQL', 10), conectada('RabbitMQ', 6), conectada('Keycloak', 32)),
      respondida(2, conectada('PostgreSQL', 12), comErro('RabbitMQ', 3001), conectada('Keycloak', 40)),
    );
    const meioMilissegundo = registrar(respondida(0, conectada('PostgreSQL', 10), conectada('RabbitMQ', 11)));
    const soSemResposta = registrar(apiSemResposta(0));
    const semRespostaNaAtual = historico.registrar(apiSemResposta(3));

    // (10 + 6 + 32 + 12 + 3001 + 40) / 6 = 516,8; a verificação sem resposta não entra.
    expect(historico.tempoMedio).toBe('517 ms');
    expect(historico.verificacoesNaSessao).toBe('3 (desde 23:10:30 UTC)');
    expect(meioMilissegundo.tempoMedio).toBe('11 ms');
    expect(soSemResposta.tempoMedio).toBe('—');
    expect(soSemResposta.verificacoesNaSessao).toBe('1 (desde 23:10:30 UTC)');
    // Sem resposta na verificação atual, o tempo médio fica com traço, como os outros campos da Api.
    expect(semRespostaNaAtual.tempoMedio).toBe('—');
    expect(semRespostaNaAtual.verificacoesNaSessao).toBe('4 (desde 23:10:30 UTC)');
  });

  it('deve montar uma serie por dependencia com a hora', () => {
    const historico = registrar(
      respondida(0, conectada('PostgreSQL', 10), conectada('RabbitMQ', 6), conectada('Keycloak', 32)),
      apiSemResposta(1),
      respondida(2, conectada('PostgreSQL', 12), comErro('RabbitMQ', 3001), conectada('Keycloak', 40)),
      respondida(3, conectada('PostgreSQL', 11), conectada('RabbitMQ', 7), conectada('Keycloak', 35), conectada('Redis', 3)),
    );

    expect(historico.rotulosDasSeries).toEqual(['23:10', '23:11', '23:12']);
    expect(historico.dependencias).toEqual(['PostgreSQL', 'RabbitMQ', 'Keycloak', 'Redis']);
    expect(historico.series).toEqual([
      { dependencia: 'PostgreSQL', temposEmMs: [10, 12, 11] },
      { dependencia: 'RabbitMQ', temposEmMs: [6, 3001, 7] },
      { dependencia: 'Keycloak', temposEmMs: [32, 40, 35] },
      // Sem a dependência na resposta, o tempo fica nulo.
      { dependencia: 'Redis', temposEmMs: [null, null, 3] },
    ]);
  });

  it('deve marcar as celulas por situacao', () => {
    const historico = registrar(
      respondida(0, conectada('PostgreSQL', 10), conectada('RabbitMQ', 6)),
      respondida(1, conectada('PostgreSQL', 12), comErro('RabbitMQ', 3001)),
      apiSemResposta(2),
      respondida(3, conectada('PostgreSQL', 11), conectada('RabbitMQ', 7), comErro('Redis', 2000)),
    );

    expect(historico.celulas('PostgreSQL')).toEqual(['conectado', 'conectado', 'sem-resposta', 'conectado']);
    expect(historico.celulas('RabbitMQ')).toEqual(['conectado', 'erro', 'sem-resposta', 'conectado']);
    expect(historico.celulas('Redis')).toEqual(['sem-resposta', 'sem-resposta', 'sem-resposta', 'erro']);
  });

  it('deve marcar as horas e agora no eixo', () => {
    let cheio = new HistoricoSessao();
    for (let indice = 0; indice < 60; indice++)
      cheio = cheio.registrar(indice % 2 === 0 ? respondida(indice, conectada('PostgreSQL', 12)) : apiSemResposta(indice));
    const comTreze = registrar(...Array.from({ length: 13 }, (_, indice) => respondida(indice, conectada('PostgreSQL', 12))));
    const comDoze = registrar(...Array.from({ length: 12 }, (_, indice) => respondida(indice, conectada('PostgreSQL', 12))));

    // Horas de todas as verificações guardadas, com ou sem resposta da Api, como as células; a hora que ficaria em cima
    // de "agora" sai.
    expect(cheio.marcasDoEixo).toEqual([
      { posicao: 0, texto: '23:10' },
      { posicao: 20, texto: '23:20' },
      { posicao: 40, texto: '23:30' },
      { posicao: 59, texto: 'agora' },
    ]);
    expect(comTreze.marcasDoEixo).toEqual([
      { posicao: 0, texto: '23:10' },
      { posicao: 12, texto: 'agora' },
    ]);
    expect(comDoze.marcasDoEixo).toEqual([{ posicao: 11, texto: 'agora' }]);
    expect(registrar(apiSemResposta(0)).marcasDoEixo).toEqual([{ posicao: 0, texto: 'agora' }]);
    expect(new HistoricoSessao().marcasDoEixo).toEqual([]);
  });

  it('deve ficar sem valores quando nao houver verificacoes', () => {
    const vazio = new HistoricoSessao();
    const soSemResposta = registrar(apiSemResposta(0), apiSemResposta(1));
    const comResposta = registrar(apiSemResposta(0), respondida(1, conectada('PostgreSQL', 12)));

    expect(vazio.quantidade).toBe(0);
    expect(vazio.apiRespondeu).toBe(false);
    expect(vazio.dependencias).toEqual([]);
    expect(vazio.rotulosDasSeries).toEqual([]);
    expect(vazio.series).toEqual([]);
    expect(vazio.celulas('PostgreSQL')).toEqual([]);
    expect(vazio.disponibilidadeDe('PostgreSQL')).toBe('—');
    expect(vazio.disponibilidadeGeral).toBe('—');
    expect(vazio.tempoMedio).toBe('—');
    expect(vazio.verificacoesNaSessao).toBe('—');
    // Sem nenhuma resposta da Api na aba, o gráfico e o histórico mostram o aviso no lugar das linhas.
    expect(vazio.semDadosNosGraficos).toBe('Sem dados: a Api ainda não respondeu nesta aba.');
    expect(soSemResposta.apiRespondeu).toBe(false);
    expect(soSemResposta.semDadosNosGraficos).toBe('Sem dados: a Api ainda não respondeu nesta aba.');
    expect(comResposta.apiRespondeu).toBe(true);
    expect(comResposta.semDadosNosGraficos).toBeNull();
  });
});
