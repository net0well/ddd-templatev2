// O que a tela precisa de uma resposta de erro da Api: o status, o código do ProblemDetails e os erros por campo.
export interface ProblemaApi {
  status: number;
  codigo: string | null;
  // Campo em camelCase → mensagens; a chave vazia é um erro que não é de um campo.
  erros: Record<string, string[]>;
}

// Corpo que não é ProblemDetails (vazio, texto, outro formato) fica só com o status.
export function problemaApi(status: number, corpo: unknown): ProblemaApi {
  if (!ehObjeto(corpo)) return { status, codigo: null, erros: {} };

  return {
    status,
    codigo: typeof corpo['codigo'] === 'string' ? corpo['codigo'] : null,
    erros: errosPorCampo(corpo['errors']),
  };
}

function errosPorCampo(errors: unknown): Record<string, string[]> {
  if (!ehObjeto(errors)) return {};

  return Object.fromEntries(
    Object.entries(errors).filter(
      (campo): campo is [string, string[]] =>
        Array.isArray(campo[1]) && campo[1].every((mensagem) => typeof mensagem === 'string'),
    ),
  );
}

function ehObjeto(valor: unknown): valor is Record<string, unknown> {
  return typeof valor === 'object' && valor !== null && !Array.isArray(valor);
}
