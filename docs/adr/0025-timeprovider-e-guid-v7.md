# ADR-0025: `TimeProvider` como relógio único e IDs Guid v7

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Código que lê o relógio direto (`DateTime.UtcNow`) é difícil de testar. IDs precisam existir antes de salvar, porque vão
nos comandos enviados na mesma transação, e Guid aleatório fragmenta índices.

## Decisão

- **`TimeProvider`** (abstração oficial do .NET) é o relógio único:
  - registrado uma vez (`TimeProvider.System`) na Api e no Jobs;
  - injetado em handlers e jobs;
  - o domínio recebe `DateTimeOffset agora` por parâmetro;
  - os testes usam `FakeTimeProvider`.
- **IDs Guid v7,** gerados no domínio sempre com a data por parâmetro: `Guid.CreateVersion7(agora)`, onde `agora` vem
  do `TimeProvider`. Coluna `uuid`, com `ValueGeneratedNever()`.
- **Proibido na compilação**, pelo `Microsoft.CodeAnalysis.BannedApiAnalyzers` e o `BannedSymbols.txt`:
  `DateTime.Now`, `DateTime.UtcNow`, `DateTimeOffset.Now`, `DateTimeOffset.UtcNow`, `Guid.NewGuid` e
  `Guid.CreateVersion7()` **sem parâmetro**, que lê o relógio do sistema. A entrada `M:System.Guid.CreateVersion7`
  proíbe só essa sobrecarga; `Guid.CreateVersion7(DateTimeOffset)` continua liberada.

## Consequências

**Positivas:**
- testes determinísticos;
- IDs ordenáveis e disponíveis antes do commit;
- ninguém escapa da regra sem a compilação avisar.

**Negativas e riscos:** o Guid v7 revela o instante de criação, o que é aceitável para fichas de sincronização.

## Alternativas consideradas

- Interface própria de relógio (`IRelogio`): duplicaria o que o .NET já oferece.
- Guid v4 ou sequência do banco: fragmentação, ou ID só depois de salvar.
