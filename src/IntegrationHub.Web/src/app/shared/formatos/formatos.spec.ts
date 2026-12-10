import {
  formatarDataHoraUtc,
  formatarHoraComSegundosUtc,
  formatarHoraUtc,
  formatarMs,
  formatarPercentual,
} from './formatos';

describe('formatos', () => {
  it('deve formatar a hora da verificacao em utc', () => {
    // Horário de Brasília na hora da consulta: a tela mostra em UTC.
    expect(formatarDataHoraUtc(new Date('2026-12-09T20:40:12-03:00'))).toBe('09/12/2026 23:40:12 UTC');
    // Dia, mês, hora, minuto e segundo com dois dígitos.
    expect(formatarDataHoraUtc(new Date('2026-01-05T08:03:09Z'))).toBe('05/01/2026 08:03:09 UTC');
  });

  it('deve formatar a data da versao em utc', () => {
    expect(formatarDataHoraUtc(new Date('2026-12-09T18:14:03-03:00'))).toBe('09/12/2026 21:14:03 UTC');
    // O fuso da data muda o dia em UTC.
    expect(formatarDataHoraUtc(new Date('2026-03-01T01:02:03+02:00'))).toBe('28/02/2026 23:02:03 UTC');
  });

  it('deve formatar a hora em utc com e sem segundos', () => {
    const verificadoEm = new Date('2026-12-09T20:10:30-03:00');

    expect(formatarHoraUtc(verificadoEm)).toBe('23:10');
    expect(formatarHoraComSegundosUtc(verificadoEm)).toBe('23:10:30');
    expect(formatarHoraUtc(new Date('2026-12-10T00:05:09Z'))).toBe('00:05');
    expect(formatarHoraComSegundosUtc(new Date('2026-12-10T00:05:09Z'))).toBe('00:05:09');
  });

  it('deve formatar o tempo em ms', () => {
    expect(formatarMs(12)).toBe('12 ms');
    expect(formatarMs(3002)).toBe('3002 ms');
    expect(formatarMs(0)).toBe('0 ms');
  });

  it('deve formatar o percentual com ate uma casa decimal', () => {
    expect(formatarPercentual(58, 60)).toBe('96,7%');
    expect(formatarPercentual(60, 60)).toBe('100%');
    expect(formatarPercentual(30, 60)).toBe('50%');
    expect(formatarPercentual(2, 3)).toBe('66,7%');
    expect(formatarPercentual(0, 1)).toBe('0%');
    // Meio décimo arredonda para cima, como no Resumo de hoje.
    expect(formatarPercentual(1, 16)).toBe('6,3%');
    expect(formatarPercentual(59, 60)).toBe('98,3%');
  });
});
