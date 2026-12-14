# ADR-0019: Consultas na cópia local para objetos sincronizados e na hora para os demais

- **Status:** Aceita; o 503 do Salesforce indisponível foi substituído pelo [ADR-0041](0041-gestao-de-usuarios-papeis-e-auditoria.md): cada sistema externo responde com o próprio código, `<assunto>.<sistema>_indisponivel`, e o texto dele (no Salesforce, `comum.salesforce_indisponivel`, pelo [ADR-0042](0042-conector-salesforce-sincrono.md))
- **Data:** 2026-12-03

## Contexto

A API expõe consultas de contas, contatos, oportunidades, leads, casos e produtos/preços, que vivem no Salesforce. Cada
consulta ao Salesforce gasta uma chamada da cota diária (15 mil na Developer Edition) e falha se ele estiver fora.
Contas, contatos e oportunidades já são sincronizados numa cópia local ([ADR-0020](0020-sincronismo-incremental-por-systemmodstamp.md)).

## Decisão

- **Objetos sincronizados** (contas, contatos, oportunidades): a consulta lê a **cópia local**, por query service
  (`AsNoTracking`). Todo DTO traz `modificadoNoCrmEm` e `sincronizadoEm`. Excluídos no CRM ficam fora das listagens,
  salvo `incluirExcluidos=true`.
- **Demais objetos** (leads, casos, produtos e preços): **consulta na hora**, pelo port, com SOQL de campos fixos e
  valores escapados. Salesforce indisponível → 503 `comum.sistema_externo_indisponivel`.
- **Paginação única** em todas as listagens: `pagina` e `tamanhoPagina` (até 100), resposta com `temProximaPagina` e
  **sem total**. A consulta busca um registro a mais para saber se há próxima página.
- **Limite do Salesforce:** `OFFSET` de no máximo 2.000; o validator recusa páginas além disso.

## Consequências

**Positivas:**
- as consultas mais usadas não gastam cota e funcionam com o Salesforce fora;
- os objetos menos usados não precisam de tabela nem de sincronismo;
- o mesmo formato de paginação para os dois casos.

**Negativas e riscos:**
- a cópia local pode estar até um ciclo de sincronismo atrasada (15 min);
- sem total de registros;
- nas consultas na hora, não dá para navegar além dos 2.000 primeiros registros sem filtrar.

## Alternativas consideradas

- Tudo na hora: dado sempre atual, mas cada tela gasta cota e depende do Salesforce.
- Tudo com cópia local: mais tabelas e sincronismos para objetos pouco consultados.
- Paginação por cursor do Salesforce (`nextRecordsUrl`): sem limite de 2.000, mas não permite pular para uma página e
  obrigaria o cliente a guardar o cursor do Salesforce entre requisições.
- Total com `COUNT()`: uma chamada a mais por página.

## Referências

- [SOQL OFFSET](https://developer.salesforce.com/docs/atlas.en-us.soql_sosl.meta/soql_sosl/sforce_api_calls_soql_select_offset.htm)
- [Query](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/resources_query.htm)
