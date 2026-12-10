import { janelaHistorico } from './janela-historico';

describe('janelaHistorico', () => {
  it('deve dizer a janela real das 60 verificacoes', () => {
    // 60 verificações guardadas vezes o intervalo de atualização, em segundos.
    expect(janelaHistorico(30)).toBe('últimos 30 min desta aba');
    expect(janelaHistorico(5)).toBe('últimos 5 min desta aba');
    expect(janelaHistorico(60)).toBe('última hora desta aba');
    expect(janelaHistorico(90)).toBe('últimos 90 min desta aba');
    expect(janelaHistorico(600)).toBe('últimas 10 h desta aba');
    expect(janelaHistorico(120)).toBe('últimas 2 h desta aba');
    expect(janelaHistorico(150)).toBe('últimas 2 h 30 min desta aba');
  });
});
