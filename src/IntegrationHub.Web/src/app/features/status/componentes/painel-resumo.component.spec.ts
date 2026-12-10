import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Dependencia, ResultadoConsulta, Status } from '../dados/status';
import { HistoricoSessao } from '../regras/historico-sessao';
import { PainelStatus } from '../regras/painel-status';
import { PainelResumoComponent } from './painel-resumo.component';

const inicio = new Date('2026-12-09T23:10:30Z');

function conectada(nome: string, tempoDeRespostaEmMs: number): Dependencia {
  return { nome, situacao: 'Conectado', tempoDeRespostaEmMs };
}

function comErro(nome: string, tempoDeRespostaEmMs: number): Dependencia {
  return { nome, situacao: 'Erro', tempoDeRespostaEmMs };
}

function status(versao: string, ...dependencias: Dependencia[]): Status {
  return {
    aplicacao: 'IntegrationHub',
    ambiente: 'Production',
    versao,
    dataDaVersao: '2026-12-09T21:14:03+00:00',
    dependencias,
    conectores: ['Salesforce', 'Totvs'],
  };
}

// Verificações a cada 30 s a partir de 23:10:30 UTC; nulo é a Api sem resposta.
function verificacoes(...comStatus: (Status | null)[]): ResultadoConsulta[] {
  return comStatus.map((item, indice) => {
    const verificadoEm = new Date(inicio.getTime() + 30_000 * indice);

    return item ? { situacao: 'ok', status: item, verificadoEm } : { situacao: 'api-indisponivel', verificadoEm };
  });
}

describe('PainelResumoComponent', () => {
  let fixture: ComponentFixture<PainelResumoComponent>;

  async function mostrar(...lista: ResultadoConsulta[]): Promise<void> {
    fixture = TestBed.createComponent(PainelResumoComponent);
    fixture.componentRef.setInput('painel', new PainelStatus(lista[lista.length - 1], 30));
    fixture.componentRef.setInput(
      'historico',
      lista.reduce((historico, verificacao) => historico.registrar(verificacao), new HistoricoSessao()),
    );
    await fixture.whenStable();
  }

  // Cada campo do resumo como [rótulo, valor].
  function campos(): [string, string][] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('.campos > div')).map((campo) => [
      campo.querySelector('dt')?.textContent?.trim() ?? '',
      campo.querySelector('dd')?.textContent?.trim() ?? '',
    ]);
  }

  it('deve mostrar a versao curta com a completa no title', async () => {
    const completa = '1.0.0+5a613dc786a3b2f1c0d9e8f7a6b5c4d3e2f1a0b9';
    await mostrar(...verificacoes(status(completa, conectada('PostgreSQL', 12))));

    const versao = (fixture.nativeElement as HTMLElement).querySelector('.campos dd.mono');

    expect(versao?.textContent?.trim()).toBe('1.0.0+5a613dc');
    expect(versao?.getAttribute('title')).toBe(completa);
    expect((fixture.nativeElement as HTMLElement).querySelector('.situacao')?.className).toContain('situacao-ok');
  });

  it('deve mostrar os campos do resumo da verificacao', async () => {
    const comErroNoRabbit = status('1.0.0+0de3ba1', conectada('PostgreSQL', 12), comErro('RabbitMQ', 3002), conectada('Keycloak', 41));
    const tudoConectado = status('1.0.0+0de3ba1', conectada('PostgreSQL', 10), conectada('RabbitMQ', 8), conectada('Keycloak', 40));
    await mostrar(...verificacoes(tudoConectado, null, comErroNoRabbit));

    expect(campos()).toEqual([
      ['Aplicação', 'IntegrationHub'],
      ['Ambiente', 'Produção (Production)'],
      ['Versão', '1.0.0+0de3ba1'],
      ['Data da versão', '09/12/2026 21:14:03 UTC'],
      ['Conectores', 'Salesforce, Totvs'],
      ['Situação geral', 'Degradado'],
      ['Dependências', '2 de 3 conectadas'],
      ['Disponibilidade na sessão', '33,3% (1 de 3 verificações)'],
      ['Tempo médio de resposta', '519 ms'],
      ['Verificações na sessão', '3 (desde 23:10:30 UTC)'],
    ]);
    // A situação é dita em texto; a cor só acompanha.
    expect((fixture.nativeElement as HTMLElement).querySelector('.situacao')?.className).toContain('situacao-atencao');
    // Sem commit longo, a versão no title é a mesma.
    expect((fixture.nativeElement as HTMLElement).querySelector('.campos dd.mono')?.getAttribute('title')).toBe('1.0.0+0de3ba1');
  });

  it('deve mostrar traco nos campos da api quando a api nao respondeu na verificacao atual', async () => {
    await mostrar(...verificacoes(status('1.0.0+0de3ba1', conectada('PostgreSQL', 12)), null));

    expect(campos()).toEqual([
      ['Aplicação', '—'],
      ['Ambiente', '—'],
      ['Versão', '—'],
      ['Data da versão', '—'],
      ['Conectores', '—'],
      ['Situação geral', 'Indisponível'],
      ['Dependências', '—'],
      ['Disponibilidade na sessão', '50% (1 de 2 verificações)'],
      ['Tempo médio de resposta', '—'],
      ['Verificações na sessão', '2 (desde 23:10:30 UTC)'],
    ]);
    expect((fixture.nativeElement as HTMLElement).querySelector('.situacao')?.className).toContain('situacao-erro');
    expect((fixture.nativeElement as HTMLElement).querySelector('.campos dd.mono')?.hasAttribute('title')).toBe(false);
  });
});
