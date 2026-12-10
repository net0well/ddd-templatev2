// Resposta de GET /bff/sessao: o que o app sabe do usuário, sem nenhum token do Keycloak.
export interface Sessao {
  login: string;
  papeis: string[];
  // Nome do ambiente do Web, como "Development" ou "Production".
  ambiente: string;
  intervaloDeAtualizacaoSegundos: number;
  // Vai no formulário de logout; não é token do Keycloak.
  tokenAntiforgery: string;
  links: LinkSessao[];
}

export interface LinkSessao {
  nome: string;
  // Nula para quem não tem o hub.admin: o link aparece desabilitado.
  url: string | null;
}
