import { escalaGrafico } from './escala-grafico';
import { SerieTempo } from './historico-sessao';

function serie(dependencia: string, temposEmMs: (number | null)[]): SerieTempo {
  return { dependencia, temposEmMs };
}

// Hora (HH:mm) de 60 verificações a cada 30 s a partir de 23:10:30.
const rotulosDe60 = Array.from({ length: 60 }, (_, indice) => {
  const segundos = 23 * 3600 + 10 * 60 + 30 + 30 * indice;
  const horas = Math.floor(segundos / 3600);
  const minutos = Math.floor((segundos % 3600) / 60);

  return `${horas}:${String(minutos).padStart(2, '0')}`;
});

describe('escalaGrafico', () => {
  it('deve arredondar as marcas do eixo y', () => {
    const ate49 = escalaGrafico(['23:10', '23:11'], [serie('PostgreSQL', [12, 49]), serie('RabbitMQ', [8, 10])], 100, 200);
    const comTimeout = escalaGrafico(['23:10', '23:11'], [serie('RabbitMQ', [8, 3002])], 100, 200);
    const ate12 = escalaGrafico(['23:10'], [serie('PostgreSQL', [12])], 100, 200);
    const tudoZero = escalaGrafico(['23:10'], [serie('PostgreSQL', [0])], 100, 200);

    // Até cinco intervalos de 1, 2 ou 5 vezes uma potência de 10, do zero até o primeiro valor redondo acima do maior.
    expect(ate49.marcasY).toEqual([
      { valor: 0, y: 200 },
      { valor: 10, y: 160 },
      { valor: 20, y: 120 },
      { valor: 30, y: 80 },
      { valor: 40, y: 40 },
      { valor: 50, y: 0 },
    ]);
    expect(comTimeout.marcasY.map((marca) => marca.valor)).toEqual([0, 1000, 2000, 3000, 4000]);
    expect(ate12.marcasY.map((marca) => marca.valor)).toEqual([0, 5, 10, 15]);
    expect(tudoZero.marcasY.map((marca) => marca.valor)).toEqual([0, 1]);
  });

  it('deve marcar a hora no eixo x a cada 10 verificacoes', () => {
    const escala = escalaGrafico(rotulosDe60, [serie('PostgreSQL', Array<number>(60).fill(12))], 590, 200);
    const comUma = escalaGrafico(['23:10'], [serie('PostgreSQL', [12])], 590, 200);

    expect(escala.marcasX).toEqual([
      { texto: '23:10', x: 0 },
      { texto: '23:15', x: 100 },
      { texto: '23:20', x: 200 },
      { texto: '23:25', x: 300 },
      { texto: '23:30', x: 400 },
      { texto: '23:35', x: 500 },
    ]);
    expect(comUma.marcasX).toEqual([{ texto: '23:10', x: 0 }]);
  });

  it('deve posicionar os pontos de cada serie e quebrar a linha sem o tempo', () => {
    const escala = escalaGrafico(
      ['23:10', '23:11', '23:12'],
      [serie('PostgreSQL', [10, 20, 30]), serie('Redis', [null, 40, 50]), serie('Keycloak', [10, null, 30])],
      100,
      100,
    );

    // Uma linha por dependência, na ordem das séries; sem o tempo numa verificação, a linha para ali.
    expect(escala.linhas).toEqual([
      { dependencia: 'PostgreSQL', trechos: ['0,80 50,60 100,40'] },
      { dependencia: 'Redis', trechos: ['50,20 100,0'] },
      { dependencia: 'Keycloak', trechos: ['0,80', '100,40'] },
    ]);
  });
});
