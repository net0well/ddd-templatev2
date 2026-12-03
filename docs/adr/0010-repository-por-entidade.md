# ADR-0010: Repositório por entidade, sem repositório genérico

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

O time prefere o padrão Repository para a escrita. Repositórios genéricos escondem quais operações o domínio usa.

## Decisão

- **Interface no `Domain`:** um por entidade (`IContaRepository`, `IAtualizacaoEmLoteRepository`), sem base comum, só com os métodos que os casos de uso usam.
- **Implementação no `Persistence`,** marcada com `IInjectScoped`.
- **Sem `SaveChanges` no repositório:** o commit é da transação do Wolverine ([ADR-0007](0007-transacao-e-outbox-do-wolverine.md)).

## Consequências

**Positivas:** intenção explícita; domínio isolado do EF Core; handlers fáceis de testar.

**Negativas e riscos:** interface e implementação para cada entidade nova.

## Alternativas consideradas

- `IRepository<T>` genérico: rejeitado pelo time.
- `DbContext` direto nos handlers: acopla o `Application` ao EF Core.
