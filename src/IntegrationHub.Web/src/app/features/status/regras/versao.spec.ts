import { dataDaVersao, versaoCompleta, versaoCurta } from './versao';

describe('versao', () => {
  it('deve mostrar nao informada quando a versao ou a data vierem vazias', () => {
    expect(versaoCurta('')).toBe('não informada');
    expect(versaoCurta('   ')).toBe('não informada');
    expect(versaoCurta(null)).toBe('não informada');
    expect(versaoCompleta('')).toBeNull();
    expect(versaoCompleta(null)).toBeNull();
    expect(dataDaVersao(null)).toBe('não informada');
    expect(dataDaVersao('')).toBe('não informada');
    // Com as duas, nada de "não informada".
    expect(versaoCurta('1.0.0+0de3ba1')).toBe('1.0.0+0de3ba1');
    expect(dataDaVersao('2026-12-09T21:14:03+00:00')).toBe('09/12/2026 21:14:03 UTC');
  });

  it('deve abreviar o commit quando a versao trouxer o commit completo', () => {
    const completa = '1.0.0+5a613dc786a38e00d86c4b11df0cfbc5c673c148';

    expect(versaoCurta(completa)).toBe('1.0.0+5a613dc');
    expect(versaoCompleta(completa)).toBe(completa);
    expect(versaoCurta('1.0.0+0de3ba1')).toBe('1.0.0+0de3ba1');
    expect(versaoCurta('1.0.0')).toBe('1.0.0');
    expect(versaoCompleta('1.0.0')).toBe('1.0.0');
  });
});
