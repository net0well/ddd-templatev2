// JSON do GET /api/v1/status da Api.
export interface Status {
  aplicacao: string;
  // Nome do ambiente da Api, como "Production".
  ambiente: string;
  versao: string | null;
  // Data em ISO 8601, com o fuso.
  dataDaVersao: string | null;
  dependencias: Dependencia[];
  conectores: string[];
}

export interface Dependencia {
  nome: string;
  situacao: 'Conectado' | 'Erro';
  tempoDeRespostaEmMs: number;
}

// Uma consulta da /rest: com o status quando a Api respondeu. A hora é a da chegada da resposta (ou da falha).
export type ResultadoConsulta =
  | { situacao: 'ok'; status: Status; verificadoEm: Date }
  | { situacao: 'api-indisponivel'; verificadoEm: Date };
