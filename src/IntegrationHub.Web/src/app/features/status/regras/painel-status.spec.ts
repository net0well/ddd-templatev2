import { Dependencia, ResultadoConsulta, Status } from '../dados/status';
import { PainelStatus } from './painel-status';

const verificadoEm = new Date('2026-12-09T23:40:12Z');

function conectada(nome: string, tempoDeRespostaEmMs: number): Dependencia {
  return { nome, situacao: 'Conectado', tempoDeRespostaEmMs };
}

function comErro(nome: string, tempoDeRespostaEmMs: number): Dependencia {
  return { nome, situacao: 'Erro', tempoDeRespostaEmMs };
}

function status(...dependencias: Dependencia[]): Status {
  return {
    aplicacao: 'IntegrationHub',
    ambiente: 'Production',
    versao: '1.0.0+0de3ba1',
    dataDaVersao: '2026-12-09T21:14:03+00:00',
    dependencias,
    conectores: ['Salesforce'],
  };
}

function painel(comStatus: Status | null, intervaloSegundos = 30): PainelStatus {
  const resultado: ResultadoConsulta = comStatus
    ? { situacao: 'ok', status: comStatus, verificadoEm }
    : { situacao: 'api-indisponivel', verificadoEm };

  return new PainelStatus(resultado, intervaloSegundos);
}

describe('PainelStatus', () => {
  it('deve dizer a situacao geral operacional degradado ou indisponivel', () => {
    const operacional = painel(status(conectada('PostgreSQL', 12), conectada('RabbitMQ', 8), conectada('Keycloak', 41)));
    const degradado = painel(status(conectada('PostgreSQL', 12), comErro('RabbitMQ', 3002), conectada('Keycloak', 41)));
    const todasComErro = painel(status(comErro('PostgreSQL', 5000), comErro('RabbitMQ', 3002)));
    const indisponivel = painel(null);

    expect([operacional.situacaoGeral, operacional.textoDaSituacaoGeral]).toEqual(['operacional', 'Operacional']);
    expect([degradado.situacaoGeral, degradado.textoDaSituacaoGeral]).toEqual(['degradado', 'Degradado']);
    expect([todasComErro.situacaoGeral, todasComErro.textoDaSituacaoGeral]).toEqual(['degradado', 'Degradado']);
    expect([indisponivel.situacaoGeral, indisponivel.textoDaSituacaoGeral]).toEqual(['indisponivel', 'Indisponível']);
  });

  it('deve contar as dependencias conectadas e rotular o ambiente', () => {
    const comUmErro = painel(status(conectada('PostgreSQL', 12), comErro('RabbitMQ', 3002), conectada('Keycloak', 41)));
    const todasConectadas = painel(status(conectada('PostgreSQL', 12), conectada('RabbitMQ', 8), conectada('Keycloak', 41)));

    expect(comUmErro.dependenciasConectadas).toBe('2 de 3 conectadas');
    expect(todasConectadas.dependenciasConectadas).toBe('3 de 3 conectadas');
    expect(comUmErro.ambiente).toBe('Produção (Production)');
    expect(painel({ ...status(), ambiente: 'Development' }).ambiente).toBe('Desenvolvimento (Development)');
    // Sem rótulo em português, só o nome.
    expect(painel({ ...status(), ambiente: 'QA' }).ambiente).toBe('QA');
  });

  it('deve listar os conectores ou nenhum', () => {
    expect(painel({ ...status(), conectores: ['Salesforce'] }).conectores).toBe('Salesforce');
    expect(painel({ ...status(), conectores: ['Salesforce', 'Totvs'] }).conectores).toBe('Salesforce, Totvs');
    expect(painel({ ...status(), conectores: [] }).conectores).toBe('Nenhum');
  });

  it('deve avisar as dependencias com erro no singular e no plural', () => {
    const umaComErro = painel(status(conectada('PostgreSQL', 12), comErro('RabbitMQ', 3002), conectada('Keycloak', 41)));
    const duasComErro = painel(status(conectada('PostgreSQL', 12), comErro('RabbitMQ', 3002), comErro('Keycloak', 5000)));
    const naOrdemDaResposta = painel(status(comErro('PostgreSQL', 5000), comErro('RabbitMQ', 3002), conectada('Keycloak', 41)));
    const semErro = painel(status(conectada('PostgreSQL', 12), conectada('RabbitMQ', 8), conectada('Keycloak', 41)));

    expect(umaComErro.aviso).toBe('1 dependência com erro: RabbitMQ.');
    expect(duasComErro.aviso).toBe('2 dependências com erro: RabbitMQ, Keycloak.');
    expect(naOrdemDaResposta.aviso).toBe('2 dependências com erro: PostgreSQL, RabbitMQ.');
    expect(semErro.aviso).toBeNull();
  });

  it('deve listar as dependencias na ordem com situacao e tempo', () => {
    const comErroNoMeio = painel(status(conectada('PostgreSQL', 12), comErro('RabbitMQ', 3002), conectada('Keycloak', 41)));

    expect(comErroNoMeio.dependencias).toEqual([
      { nome: 'PostgreSQL', situacao: 'Conectado', tempo: '12 ms', conectada: true },
      { nome: 'RabbitMQ', situacao: 'Erro', tempo: '3002 ms', conectada: false },
      { nome: 'Keycloak', situacao: 'Conectado', tempo: '41 ms', conectada: true },
    ]);
  });

  it('deve avisar a nova tentativa com o intervalo quando a api nao responder', () => {
    expect(painel(null, 30).aviso).toBe('Não foi possível consultar a Api. Nova tentativa em 30 s.');
    expect(painel(null, 5).aviso).toBe('Não foi possível consultar a Api. Nova tentativa em 5 s.');
    expect(painel(null, 60).aviso).toBe('Não foi possível consultar a Api. Nova tentativa em 1 min.');
    expect(painel(null, 120).aviso).toBe('Não foi possível consultar a Api. Nova tentativa em 2 min.');
    expect(painel(null, 90).aviso).toBe('Não foi possível consultar a Api. Nova tentativa em 1 min 30 s.');
    expect(painel(null, 600).aviso).toBe('Não foi possível consultar a Api. Nova tentativa em 10 min.');
    expect(painel(status(), 90).intervaloDeAtualizacao).toBe('1 min 30 s');
  });

  it('deve mostrar traco nos campos da api quando a api nao responder', () => {
    const semResposta = painel(null);

    expect(semResposta.aplicacao).toBe('—');
    expect(semResposta.ambiente).toBe('—');
    expect(semResposta.versao).toBe('—');
    expect(semResposta.versaoCompleta).toBeNull();
    expect(semResposta.dataDaVersao).toBe('—');
    expect(semResposta.conectores).toBe('—');
    expect(semResposta.dependenciasConectadas).toBe('—');
    expect(semResposta.dependencias).toEqual([]);
    // A hora da verificação aparece mesmo sem resposta.
    expect(semResposta.verificadoEm).toBe('09/12/2026 23:40:12 UTC');
  });

  it('deve mostrar a hora da verificacao e a versao da resposta', () => {
    const completa = '1.0.0+5a613dc786a38e00d86c4b11df0cfbc5c673c148';
    const comCommitCompleto = painel({ ...status(), versao: completa, dataDaVersao: '2026-12-09T18:14:03-03:00' });
    const semVersaoNemData = painel({ ...status(), versao: '', dataDaVersao: null });

    expect(comCommitCompleto.verificadoEm).toBe('09/12/2026 23:40:12 UTC');
    expect(comCommitCompleto.aplicacao).toBe('IntegrationHub');
    expect(comCommitCompleto.versao).toBe('1.0.0+5a613dc');
    expect(comCommitCompleto.versaoCompleta).toBe(completa);
    expect(comCommitCompleto.dataDaVersao).toBe('09/12/2026 21:14:03 UTC');
    expect(semVersaoNemData.versao).toBe('não informada');
    expect(semVersaoNemData.versaoCompleta).toBeNull();
    expect(semVersaoNemData.dataDaVersao).toBe('não informada');
  });
});
