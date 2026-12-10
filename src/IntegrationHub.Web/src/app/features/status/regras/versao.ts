import { formatarDataHoraUtc } from '../../../shared/formatos/formatos';

const naoInformada = 'não informada';

// "1.0.0+5a613dc786a3..." vira "1.0.0+5a613dc": o commit completo quebraria a linha do campo.
export function versaoCurta(versao: string | null): string {
  if (!versao?.trim()) return naoInformada;

  const separador = versao.indexOf('+');

  return separador >= 0 && versao.length - separador - 1 > 7 ? versao.slice(0, separador + 8) : versao;
}

// A versão inteira, para quem passar o mouse no campo; nula quando não há versão.
export function versaoCompleta(versao: string | null): string | null {
  return versao?.trim() ? versao : null;
}

export function dataDaVersao(data: string | null): string {
  return data ? formatarDataHoraUtc(new Date(data)) : naoInformada;
}
