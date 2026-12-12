import { TestBed } from '@angular/core/testing';
import { DateAdapter } from '@angular/material/core';
import { providePtBrDateAdapter } from './pt-br-date-adapter';

describe('PtBrDateAdapter', () => {
  let adapter: DateAdapter<Date>;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [providePtBrDateAdapter()] });
    adapter = TestBed.inject(DateAdapter);
  });

  function dia(data: Date | null): string | null {
    return data && adapter.isValid(data) ? `${data.getFullYear()}-${data.getMonth() + 1}-${data.getDate()}` : null;
  }

  it('deve ler a data digitada como dia mes e ano', () => {
    expect(dia(adapter.parse('04/12/2026', null))).toBe('2026-12-4');
    expect(dia(adapter.parse(' 4/1/2027 ', null))).toBe('2027-1-4');
    expect(dia(adapter.parse('29/02/2028', null))).toBe('2028-2-29');
  });

  it('deve recusar a data que nao existe ou fora do formato', () => {
    const recusadas = ['31/02/2026', '04/13/2026', '00/12/2026', '2026-12-04', '04/12/26', 'ontem'];

    expect(recusadas.map((texto) => adapter.isValid(adapter.parse(texto, null) as Date))).toEqual(
      recusadas.map(() => false),
    );
    expect([adapter.parse('', null), adapter.parse('   ', null)]).toEqual([null, null]);
  });

  it('deve mostrar a data como dia mes e ano com dois digitos', () => {
    expect(adapter.format(new Date(2026, 11, 4), { year: 'numeric', month: 'numeric', day: 'numeric' })).toBe('04/12/2026');
  });
});
