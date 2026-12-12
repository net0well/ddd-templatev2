// Uma página de uma lista da Api, sem total: a Api diz só se há uma próxima.
export interface Pagina<T> {
  itens: T[];
  pagina: number;
  tamanhoPagina: number;
  temProximaPagina: boolean;
}
