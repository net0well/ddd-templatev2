// Um pedaço da frase: o login aparece em negrito e o papel em fonte de código.
export interface TrechoAcessoNegado {
  texto: string;
  estilo: 'normal' | 'login' | 'papel';
}

// O papel vem do endereço: só os papéis do hub entram no texto, para a query não pôr texto qualquer na tela.
const papeisConhecidos = ['hub.admin', 'hub.analista'];

export function textoAcessoNegado(login: string, papel: string | null): TrechoAcessoNegado[] {
  const inicio: TrechoAcessoNegado[] = [
    { texto: 'O usuário ', estilo: 'normal' },
    { texto: login, estilo: 'login' },
  ];

  return papel !== null && papeisConhecidos.includes(papel)
    ? [
        ...inicio,
        { texto: ' não tem o papel ', estilo: 'normal' },
        { texto: papel, estilo: 'papel' },
        { texto: ', necessário para acessar esta página.', estilo: 'normal' },
      ]
    : [...inicio, { texto: ' não tem o papel necessário para acessar esta página.', estilo: 'normal' }];
}
