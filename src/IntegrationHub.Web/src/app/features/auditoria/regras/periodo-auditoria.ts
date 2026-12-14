// Período da auditoria em dias UTC ("2026-12-04"), sem depender do fuso do navegador.
export interface Periodo {
  de: string;
  ate: string;
}

const umDiaMs = 24 * 60 * 60 * 1000;

// Os últimos 7 dias, contando hoje.
export function periodoPadrao(hoje: Date): Periodo {
  const inicioDeHoje = Date.UTC(hoje.getUTCFullYear(), hoje.getUTCMonth(), hoje.getUTCDate());

  return { de: dia(inicioDeHoje - 6 * umDiaMs), ate: dia(inicioDeHoje) };
}

// Os dias viram os limites da consulta: "de" às 00:00:00Z, inclusive; "ate" às 00:00:00Z do dia seguinte, exclusive.
export function limitesUtc(de: string, ate: string): Periodo {
  return { de: inicioDoDia(de), ate: inicioDoDia(dia(Date.parse(`${ate}T00:00:00Z`) + umDiaMs)) };
}

// O seletor de datas entrega o dia escolhido à meia-noite local: o dia é o do calendário, em qualquer fuso.
export function diaDoCalendario(data: Date): string {
  return `${data.getFullYear()}-${doisDigitos(data.getMonth() + 1)}-${doisDigitos(data.getDate())}`;
}

// O contrário: "2026-12-04" vira 4 de dezembro à meia-noite local, para o seletor mostrar esse dia.
export function dataDoCalendario(dia: string): Date {
  const [ano, mes, numero] = dia.split('-').map(Number);

  return new Date(ano, mes - 1, numero);
}

function doisDigitos(valor: number): string {
  return String(valor).padStart(2, '0');
}

function dia(instanteMs: number): string {
  return new Date(instanteMs).toISOString().slice(0, 10);
}

function inicioDoDia(dia: string): string {
  return `${dia}T00:00:00Z`;
}
