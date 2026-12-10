// Resposta de GET /bff/sessao: o que o app sabe do usuário, sem nenhum token.
export interface Sessao {
  login: string;
  papeis: string[];
  // Nome do ambiente do Web, como "Development" ou "Production".
  ambiente: string;
  intervaloDeAtualizacaoSegundos: number;
  links: LinkSessao[];
}

export interface LinkSessao {
  nome: string;
  url: string;
}
