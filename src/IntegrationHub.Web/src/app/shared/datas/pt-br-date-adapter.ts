import { Injectable, Provider } from '@angular/core';
import { DateAdapter, MAT_DATE_FORMATS, MAT_DATE_LOCALE, MAT_NATIVE_DATE_FORMATS, NativeDateAdapter } from '@angular/material/core';

// O NativeDateAdapter lê o texto digitado no formato americano ("04/12/2026" viraria 12 de abril); aqui vale
// dia/mês/ano. As datas são dias do calendário, à meia-noite local.
@Injectable()
class PtBrDateAdapter extends NativeDateAdapter {
  override parse(value: unknown, parseFormat?: unknown): Date | null {
    if (typeof value !== 'string') return super.parse(value, parseFormat);
    if (!value.trim()) return null;

    const partes = /^\s*(\d{1,2})\/(\d{1,2})\/(\d{4})\s*$/.exec(value);
    if (!partes) return this.invalid();

    const [dia, mes, ano] = partes.slice(1).map(Number);
    const data = new Date(ano, mes - 1, dia);

    // 31/02 passaria para março: só vale o dia que existe.
    return data.getFullYear() === ano && data.getMonth() === mes - 1 && data.getDate() === dia ? data : this.invalid();
  }
}

// Seletores de data com o texto em dia/mês/ano.
export function providePtBrDateAdapter(): Provider[] {
  return [
    { provide: DateAdapter, useClass: PtBrDateAdapter },
    { provide: MAT_DATE_FORMATS, useValue: MAT_NATIVE_DATE_FORMATS },
    { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' },
  ];
}
