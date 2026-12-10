import { corAmbiente, rotuloAmbiente } from './rotulos-ambiente';

describe('rotulosAmbiente', () => {
  it('deve traduzir o ambiente para o selo', () => {
    expect(rotuloAmbiente('Development')).toBe('Desenvolvimento');
    expect(rotuloAmbiente('Production')).toBe('Produção');
    // O ASP.NET Core não diferencia maiúsculas no nome do ambiente.
    expect(rotuloAmbiente('production')).toBe('Produção');
    // Sem rótulo em português, o ambiente aparece com o próprio nome.
    expect(rotuloAmbiente('Staging')).toBe('Staging');
    expect(rotuloAmbiente('QA')).toBe('QA');
    expect(rotuloAmbiente('constructor')).toBe('constructor');
  });

  it('deve dar a cor do selo', () => {
    expect(corAmbiente('Development')).toBe('dev');
    expect(corAmbiente('development')).toBe('dev');
    expect(corAmbiente('Production')).toBe('prd');
    // Ambiente desconhecido recebe a cor de produção, a mais cautelosa.
    expect(corAmbiente('Staging')).toBe('prd');
    expect(corAmbiente('QA')).toBe('prd');
  });
});
