import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Dependencia, ResultadoConsulta } from '../dados/status';
import { HistoricoSessao } from '../regras/historico-sessao';
import { HistoricoVerificacoesComponent } from './historico-verificacoes.component';

const inicio = new Date('2026-12-09T23:10:30Z');

// Uma verificação a cada 30 s a partir de 23:10:30 UTC; sem dependências, a Api não respondeu.
function verificacao(indice: number, ...dependencias: Dependencia[]): ResultadoConsulta {
  const verificadoEm = new Date(inicio.getTime() + 30_000 * indice);
  if (dependencias.length === 0) return { situacao: 'api-indisponivel', verificadoEm };

  return {
    situacao: 'ok',
    status: { aplicacao: 'IntegrationHub', ambiente: 'Production', versao: null, dataDaVersao: null, dependencias, conectores: [] },
    verificadoEm,
  };
}

function conectada(nome: string): Dependencia {
  return { nome, situacao: 'Conectado', tempoDeRespostaEmMs: 12 };
}

function comErro(nome: string): Dependencia {
  return { nome, situacao: 'Erro', tempoDeRespostaEmMs: 3002 };
}

describe('HistoricoVerificacoesComponent', () => {
  let fixture: ComponentFixture<HistoricoVerificacoesComponent>;

  async function mostrar(verificacoes: ResultadoConsulta[]): Promise<void> {
    fixture = TestBed.createComponent(HistoricoVerificacoesComponent);
    fixture.componentRef.setInput(
      'historico',
      verificacoes.reduce((historico, item) => historico.registrar(item), new HistoricoSessao()),
    );
    fixture.componentRef.setInput('janela', 'últimos 30 min desta aba');
    await fixture.whenStable();
  }

  function tela(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function textos(seletor: string): string[] {
    return Array.from(tela().querySelectorAll(seletor)).map((elemento) => elemento.textContent?.trim() ?? '');
  }

  // Cada linha como o nome e a cor de cada célula.
  function linhas(): { nome: string; celulas: string[] }[] {
    const cores: Record<string, string> = { 'celula-ok': 'verde', 'celula-erro': 'vermelha', 'celula-sem': 'cinza' };

    return Array.from(tela().querySelectorAll('.linha')).map((linha) => ({
      nome: linha.querySelector('.nome')?.textContent?.trim() ?? '',
      celulas: Array.from(linha.querySelectorAll('.celulas .celula')).map(
        (celula) => cores[Array.from(celula.classList).find((classe) => classe in cores) ?? ''] ?? '',
      ),
    }));
  }

  // Cada marca do eixo como o texto e a coluna da célula sob a qual fica.
  function eixo(): [string, string][] {
    return Array.from(tela().querySelectorAll<HTMLElement>('.eixo span')).map((marca) => [
      marca.textContent?.trim() ?? '',
      marca.style.gridColumn,
    ]);
  }

  it('deve mostrar uma celula por verificacao com a cor da situacao', async () => {
    await mostrar([
      verificacao(0, conectada('PostgreSQL'), comErro('RabbitMQ')),
      verificacao(1),
      verificacao(2, conectada('PostgreSQL'), conectada('RabbitMQ'), conectada('Keycloak')),
    ]);

    expect(textos('.painel-titulo')).toEqual(['Histórico das verificações · últimos 30 min desta aba']);
    // Verde para Conectado, vermelha para Erro e cinza sem a dependência na resposta (Api sem resposta).
    expect(linhas()).toEqual([
      { nome: 'PostgreSQL', celulas: ['verde', 'cinza', 'verde'] },
      { nome: 'RabbitMQ', celulas: ['vermelha', 'cinza', 'verde'] },
      { nome: 'Keycloak', celulas: ['cinza', 'cinza', 'verde'] },
    ]);
    // Poucas verificações: só o "agora", da primeira coluna até a da mais recente.
    expect(eixo()).toEqual([['agora', '1 / 4']]);
    expect(textos('.legenda > span')).toEqual(['Conectado', 'Erro', 'Api sem resposta']);
    expect(tela().querySelector('.vazio')).toBeNull();
  });

  it('deve marcar a hora no eixo e o agora no fim com 60 verificacoes', async () => {
    const verificacoes = Array.from({ length: 60 }, (_, indice) => verificacao(indice, conectada('PostgreSQL')));
    await mostrar(verificacoes);

    expect(linhas()).toEqual([{ nome: 'PostgreSQL', celulas: Array<string>(60).fill('verde') }]);
    // A hora fica sob a célula da sua verificação; o "agora" termina sob a mais recente.
    expect(eixo()).toEqual([
      ['23:10', '1'],
      ['23:20', '21'],
      ['23:30', '41'],
      ['agora', '1 / 61'],
    ]);
  });

  it('deve mostrar sem dados quando a api ainda nao respondeu nesta aba', async () => {
    await mostrar([verificacao(0), verificacao(1)]);

    expect(textos('.vazio')).toEqual(['Sem dados: a Api ainda não respondeu nesta aba.']);
    expect(tela().querySelector('.linha, .eixo, .legenda')).toBeNull();
    expect(textos('.painel-titulo')).toEqual(['Histórico das verificações · últimos 30 min desta aba']);
  });
});
