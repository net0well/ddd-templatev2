# ADR-0024: Ação em português, termo técnico em inglês

- **Status:** Aceita; complementada pelo [ADR-0039](0039-regras-de-nomes.md) (regras de nomes)
- **Data:** 2026-12-03

## Contexto

O time e as áreas de negócio falam português, mas o ecossistema .NET usa termos técnicos em inglês.

## Decisão

- **Português** para a ação e os termos de negócio: `SincronizarContas`, `AtualizacaoEmLote`, `AplicarDoCrm()`,
  `ObterPorIdAsync`.
- **Inglês** para o termo técnico:
  - sufixos `Command`, `Request`, `Response`, `Handler`, `Validator`, `Dto`, `Repository`, `Port`, `Adapter`, `Job`, `Rule`;
  - pastas técnicas;
  - tipos-base;
  - genéricos e parâmetros técnicos (`TCommand command`).
- **Contratos visíveis em português:** rotas, JSON, códigos de erro, tabelas e nomes de fila.
- **Sem acentos nem cedilha** em identificadores, rotas, filas e tabelas.
- **Sistemas externos com o nome original** (`Salesforce`), e o formato das APIs deles no idioma original,
  dentro do conector.

## Consequências

**Positivas:** o código fala a língua do negócio, e o papel técnico de cada tipo fica claro.

**Negativas e riscos:** código misto exige seguir a tabela de nomes à risca.

## Alternativas consideradas

- Tudo em inglês ou tudo em português: um traduz o negócio, o outro destoa do ecossistema.
