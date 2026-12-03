# ADR-0011: Leitura com query services

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Consultas da cópia local e telas de acompanhamento não precisam carregar a entidade para alterar.

## Decisão

- **Interface:** `I<Entidade>Queries` (`IContaQueries`, `IExecucaoSincronizacaoQueries`) em `Application/Abstractions`.
- **Implementação:** no `Persistence`, com `AsNoTracking` e projeção direta para DTO.
- **Objetos sem cópia local** (leads, casos, produtos): não passam por query service; são consultados na hora pelos ports
  ([ADR-0019](0019-consultas-copia-local-ou-na-hora.md)).

## Consequências

**Positivas:** consultas rápidas; `Application` sem EF Core.

**Negativas e riscos:** dois caminhos de acesso à mesma tabela.

## Alternativas consideradas

- Ler pelo repositório e mapear: mais lento e acopla a tela ao domínio.
