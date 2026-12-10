import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Dependencia, ResultadoConsulta } from '../dados/status';
import { HistoricoSessao } from '../regras/historico-sessao';
import { GraficoTempoRespostaComponent } from './grafico-tempo-resposta.component';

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

function conectada(nome: string, tempoDeRespostaEmMs: number): Dependencia {
  return { nome, situacao: 'Conectado', tempoDeRespostaEmMs };
}

describe('GraficoTempoRespostaComponent', () => {
  let fixture: ComponentFixture<GraficoTempoRespostaComponent>;

  async function mostrar(verificacoes: ResultadoConsulta[]): Promise<void> {
    fixture = TestBed.createComponent(GraficoTempoRespostaComponent);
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

  it('deve desenhar uma serie por dependencia com a hora no eixo', async () => {
    const verificacoes = [verificacao(0, conectada('PostgreSQL', 12), conectada('RabbitMQ', 8))];
    for (let indice = 1; indice < 12; indice++)
      verificacoes.push(verificacao(indice, conectada('PostgreSQL', 49), conectada('RabbitMQ', 10)));
    // A Api sem resposta não entra no gráfico; o Keycloak aparece só na última.
    verificacoes.push(verificacao(12));
    verificacoes.push(verificacao(13, conectada('PostgreSQL', 20), conectada('RabbitMQ', 10), conectada('Keycloak', 41)));
    await mostrar(verificacoes);

    const linhas = Array.from(tela().querySelectorAll('svg g[data-dependencia]')).map((grupo) => ({
      dependencia: grupo.getAttribute('data-dependencia'),
      cor: grupo.getAttribute('stroke'),
      trechos: Array.from(grupo.querySelectorAll('polyline')).map((linha) => linha.getAttribute('points')?.split(' ').length),
    }));
    const legenda = Array.from(tela().querySelectorAll('.legenda li')).map((item) => ({
      nome: item.textContent?.trim(),
      cor: (item.querySelector('.marca') as HTMLElement | null)?.style.backgroundColor,
    }));

    expect(textos('.painel-titulo')).toEqual(['Tempo de resposta (ms) · últimos 30 min desta aba']);
    // Uma linha por dependência, na ordem em que cada uma apareceu, com um ponto por verificação respondida.
    expect(linhas).toEqual([
      { dependencia: 'PostgreSQL', cor: '#2979ff', trechos: [13] },
      { dependencia: 'RabbitMQ', cor: '#1de9b6', trechos: [13] },
      { dependencia: 'Keycloak', cor: '#ffc400', trechos: [1] },
    ]);
    // A hora (HH:mm UTC) da verificação a cada 10 pontos, e valores redondos no eixo y.
    expect(textos('.eixo-x span')).toEqual(['23:10', '23:15']);
    expect(textos('.eixo-y span')).toEqual(['0', '10', '20', '30', '40', '50']);
    expect(legenda).toEqual([
      { nome: 'PostgreSQL', cor: 'rgb(41, 121, 255)' },
      { nome: 'RabbitMQ', cor: 'rgb(29, 233, 182)' },
      { nome: 'Keycloak', cor: 'rgb(255, 196, 0)' },
    ]);
    expect(tela().querySelector('.vazio')).toBeNull();
  });

  it('deve posicionar as linhas e as marcas pela escala do grafico', async () => {
    await mostrar([
      verificacao(0, conectada('PostgreSQL', 12), conectada('RabbitMQ', 8)),
      verificacao(1, conectada('PostgreSQL', 49), conectada('RabbitMQ', 10)),
    ]);

    const pontos = Array.from(tela().querySelectorAll('svg polyline')).map((linha) => linha.getAttribute('points'));
    const marcasY = Array.from(tela().querySelectorAll<HTMLElement>('.eixo-y span')).map((marca) => marca.style.top);
    const grade = Array.from(tela().querySelectorAll('svg line')).map((linha) => linha.getAttribute('y1'));

    // A área do gráfico vai de 0 a 100 nos dois eixos; o y cresce para baixo.
    expect(pontos).toEqual(['0,76 100,2', '0,84 100,80']);
    expect(marcasY).toEqual(['100%', '80%', '60%', '40%', '20%', '0%']);
    expect(grade).toEqual(['100', '80', '60', '40', '20', '0']);
    expect(textos('.eixo-x span')).toEqual(['23:10']);
    // O eixo y tem a largura do maior valor: as linhas começam depois dele.
    expect(textos('.eixo-y .medida')).toEqual(['50']);
  });

  it('deve mostrar sem dados quando a api ainda nao respondeu nesta aba', async () => {
    await mostrar([verificacao(0), verificacao(1)]);
    const comFalhas = textos('.vazio');
    const desenhoComFalhas = tela().querySelector('svg, .eixo-x, .legenda');
    await mostrar([]);

    expect(comFalhas).toEqual(['Sem dados: a Api ainda não respondeu nesta aba.']);
    expect(desenhoComFalhas).toBeNull();
    expect(textos('.vazio')).toEqual(['Sem dados: a Api ainda não respondeu nesta aba.']);
    expect(tela().querySelector('svg, .eixo-x, .legenda')).toBeNull();
    expect(textos('.painel-titulo')).toEqual(['Tempo de resposta (ms) · últimos 30 min desta aba']);
  });
});
