import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Dependencia, ResultadoConsulta, Status } from '../dados/status';
import { HistoricoSessao } from '../regras/historico-sessao';
import { PainelStatus } from '../regras/painel-status';
import { TabelaDependenciasComponent } from './tabela-dependencias.component';

const inicio = new Date('2026-12-09T23:10:30Z');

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
    dataDaVersao: null,
    dependencias,
    conectores: [],
  };
}

// Verificações a cada 30 s a partir de 23:10:30 UTC; nulo é a Api sem resposta.
function verificacoes(...comStatus: (Status | null)[]): ResultadoConsulta[] {
  return comStatus.map((item, indice) => {
    const verificadoEm = new Date(inicio.getTime() + 30_000 * indice);

    return item ? { situacao: 'ok', status: item, verificadoEm } : { situacao: 'api-indisponivel', verificadoEm };
  });
}

describe('TabelaDependenciasComponent', () => {
  let fixture: ComponentFixture<TabelaDependenciasComponent>;

  async function mostrar(...lista: ResultadoConsulta[]): Promise<void> {
    fixture = TestBed.createComponent(TabelaDependenciasComponent);
    fixture.componentRef.setInput('painel', new PainelStatus(lista[lista.length - 1], 30));
    fixture.componentRef.setInput(
      'historico',
      lista.reduce((historico, verificacao) => historico.registrar(verificacao), new HistoricoSessao()),
    );
    await fixture.whenStable();
  }

  function tela(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  it('deve listar as dependencias na ordem com situacao em texto e tempo em ms', async () => {
    await mostrar(
      ...verificacoes(
        status(conectada('PostgreSQL', 10), conectada('RabbitMQ', 8), conectada('Keycloak', 40)),
        status(conectada('PostgreSQL', 12), comErro('RabbitMQ', 3002), conectada('Keycloak', 41)),
      ),
    );

    const cabecalho = Array.from(tela().querySelectorAll('thead th')).map((celula) => celula.textContent?.trim());
    const linhas = Array.from(tela().querySelectorAll('tbody tr')).map((linha) =>
      Array.from(linha.querySelectorAll('td')).map((celula) => celula.textContent?.trim()),
    );
    const situacoes = Array.from(tela().querySelectorAll('tbody .situacao')).map((situacao) =>
      situacao.classList.contains('situacao-ok') ? 'verde' : situacao.classList.contains('situacao-erro') ? 'vermelha' : '',
    );

    expect(cabecalho).toEqual(['Dependência', 'Situação', 'Tempo', 'Disponibilidade']);
    // Na ordem da resposta, com a situação em texto e a disponibilidade da sessão.
    expect(linhas).toEqual([
      ['PostgreSQL', 'Conectado', '12 ms', '100%'],
      ['RabbitMQ', 'Erro', '3002 ms', '50%'],
      ['Keycloak', 'Conectado', '41 ms', '100%'],
    ]);
    expect(situacoes).toEqual(['verde', 'vermelha', 'verde']);
    expect(tela().querySelector('.vazio')).toBeNull();
  });

  it('deve mostrar sem dados quando a api nao respondeu na ultima verificacao', async () => {
    await mostrar(...verificacoes(status(conectada('PostgreSQL', 12)), null));

    expect(tela().querySelector('.painel-titulo')?.textContent?.trim()).toBe('Dependências');
    expect(tela().querySelector('.vazio')?.textContent?.trim()).toBe('Sem dados: a Api não respondeu na última verificação.');
    expect(tela().querySelector('table')).toBeNull();
  });
});
