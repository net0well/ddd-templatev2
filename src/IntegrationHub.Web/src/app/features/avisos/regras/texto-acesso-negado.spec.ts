import { TrechoAcessoNegado, textoAcessoNegado } from './texto-acesso-negado';

function frase(trechos: TrechoAcessoNegado[]): string {
  return trechos.map((trecho) => trecho.texto).join('');
}

function comEstilo(trechos: TrechoAcessoNegado[], estilo: TrechoAcessoNegado['estilo']): string[] {
  return trechos.filter((trecho) => trecho.estilo === estilo).map((trecho) => trecho.texto);
}

describe('textoAcessoNegado', () => {
  it('deve escrever o papel exigido so quando for um papel conhecido', () => {
    for (const papel of ['hub.admin', 'hub.analista']) {
      const trechos = textoAcessoNegado('consulta.teste', papel);

      expect(frase(trechos)).toBe(`O usuário consulta.teste não tem o papel ${papel}, necessário para acessar esta página.`);
      expect(comEstilo(trechos, 'login')).toEqual(['consulta.teste']);
      expect(comEstilo(trechos, 'papel')).toEqual([papel]);
    }

    // O papel vem do endereço: qualquer outro valor não vai para a tela.
    for (const papel of [null, '', 'hub.outro', 'HUB.ADMIN', ' hub.admin', '<b>hub.admin</b>']) {
      const trechos = textoAcessoNegado('consulta.teste', papel);

      expect(frase(trechos)).toBe('O usuário consulta.teste não tem o papel necessário para acessar esta página.');
      expect(comEstilo(trechos, 'login')).toEqual(['consulta.teste']);
      expect(comEstilo(trechos, 'papel')).toEqual([]);
    }
  });
});
