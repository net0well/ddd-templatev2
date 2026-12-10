// Nome em português dos ambientes do ASP.NET Core, que não diferencia maiúsculas; outro ambiente aparece com o próprio
// nome.
const rotulos = new Map([
  ['development', 'Desenvolvimento'],
  ['production', 'Produção'],
]);

export function rotuloAmbiente(ambiente: string): string {
  return rotulos.get(ambiente.toLowerCase()) ?? ambiente;
}

// Cor do selo: azul no desenvolvimento e vermelho na produção e em qualquer outro ambiente.
export function corAmbiente(ambiente: string): 'dev' | 'prd' {
  return rotuloAmbiente(ambiente) === 'Desenvolvimento' ? 'dev' : 'prd';
}
