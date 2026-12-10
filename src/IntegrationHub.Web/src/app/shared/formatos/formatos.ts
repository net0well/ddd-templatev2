// Formatos da tela, sempre em UTC e sem depender do idioma ou do fuso do navegador.

function doisDigitos(valor: number): string {
  return String(valor).padStart(2, '0');
}

// "09/12/2026 23:40:12 UTC".
export function formatarDataHoraUtc(data: Date): string {
  const dia = `${doisDigitos(data.getUTCDate())}/${doisDigitos(data.getUTCMonth() + 1)}/${data.getUTCFullYear()}`;

  return `${dia} ${formatarHoraComSegundosUtc(data)} UTC`;
}

// "23:40".
export function formatarHoraUtc(data: Date): string {
  return `${doisDigitos(data.getUTCHours())}:${doisDigitos(data.getUTCMinutes())}`;
}

// "23:40:12".
export function formatarHoraComSegundosUtc(data: Date): string {
  return `${formatarHoraUtc(data)}:${doisDigitos(data.getUTCSeconds())}`;
}

// "12 ms".
export function formatarMs(ms: number): string {
  return `${ms} ms`;
}

// Parte ÷ total com até uma casa decimal e vírgula: "96,7%", "100%". O meio décimo arredonda para cima.
export function formatarPercentual(parte: number, total: number): string {
  const decimos = Math.round((1000 * parte) / total);

  return `${String(decimos / 10).replace('.', ',')}%`;
}
