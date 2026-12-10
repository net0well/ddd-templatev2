// Nomes dos ambientes do ASP.NET Core, que não diferencia maiúsculas: o rótulo em português vai no Resumo da /rest e a
// sigla no selo da barra. Outro ambiente aparece com o próprio nome nos dois.
const rotulos = new Map([
  ['development', 'Desenvolvimento'],
  ['production', 'Produção'],
]);

const siglas = new Map([
  ['development', 'DEV'],
  ['production', 'PRD'],
]);

export function rotuloAmbiente(ambiente: string): string {
  return rotulos.get(ambiente.toLowerCase()) ?? ambiente;
}

export function seloAmbiente(ambiente: string): string {
  return siglas.get(ambiente.toLowerCase()) ?? ambiente;
}

// Cor do selo: azul no desenvolvimento e vermelho na produção e em qualquer outro ambiente.
export function corAmbiente(ambiente: string): 'dev' | 'prd' {
  return seloAmbiente(ambiente) === 'DEV' ? 'dev' : 'prd';
}
