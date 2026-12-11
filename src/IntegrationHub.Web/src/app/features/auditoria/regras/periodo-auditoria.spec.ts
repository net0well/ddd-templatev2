import { limitesUtc, periodoPadrao } from './periodo-auditoria';

describe('periodoAuditoria', () => {
  it('deve sugerir os ultimos 7 dias e converter os dias em limites utc', () => {
    const padrao = periodoPadrao(new Date('2026-12-10T16:02:57Z'));

    expect(padrao).toEqual({ de: '2026-12-04', ate: '2026-12-10' });
    // "de" é o começo do primeiro dia, inclusive; "ate" é o começo do dia seguinte ao último, exclusive.
    expect(limitesUtc(padrao.de, padrao.ate)).toEqual({ de: '2026-12-04T00:00:00Z', ate: '2026-12-11T00:00:00Z' });
    // Viradas de mês e de ano.
    expect(periodoPadrao(new Date('2026-12-03T08:00:00Z'))).toEqual({ de: '2026-11-27', ate: '2026-12-03' });
    expect(periodoPadrao(new Date('2027-01-02T08:00:00Z'))).toEqual({ de: '2026-12-27', ate: '2027-01-02' });
    expect(limitesUtc('2026-11-24', '2026-11-30')).toEqual({ de: '2026-11-24T00:00:00Z', ate: '2026-12-01T00:00:00Z' });
    expect(limitesUtc('2026-12-25', '2026-12-31')).toEqual({ de: '2026-12-25T00:00:00Z', ate: '2027-01-01T00:00:00Z' });
    expect(limitesUtc('2028-02-28', '2028-02-28')).toEqual({ de: '2028-02-28T00:00:00Z', ate: '2028-02-29T00:00:00Z' });
  });

  it('deve contar hoje pelo dia utc mesmo quando o dia local for outro', () => {
    // 23:30 do dia 10 em Brasília já é o dia 11 em UTC; 00:30 UTC do dia 11 ainda é dia 10 em Brasília.
    expect(periodoPadrao(new Date('2026-12-10T23:30:00-03:00'))).toEqual({ de: '2026-12-05', ate: '2026-12-11' });
    expect(periodoPadrao(new Date('2026-12-11T00:30:00Z'))).toEqual({ de: '2026-12-05', ate: '2026-12-11' });
    expect(periodoPadrao(new Date('2026-12-10T23:59:59.999Z'))).toEqual({ de: '2026-12-04', ate: '2026-12-10' });
  });
});
