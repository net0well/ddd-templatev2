# ADR-0002: .NET 10 (LTS)

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Há duas versões suportadas: .NET 10 (LTS) e .NET 11 (STS), ambas até novembro de 2028. As bibliotecas escolhidas
(Wolverine 6 e 7, Swashbuckle 11, Asp.Versioning 10, Hangfire 1.8) funcionam no .NET 10.

## Decisão

Usar **.NET 10** (`net10.0`) em todos os projetos, com o SDK fixado no `global.json`.

## Consequências

**Positivas:** versão LTS, com `TimeProvider`, `Guid.CreateVersion7` e OpenAPI 3.1.

**Negativas e riscos:** as novidades do .NET 11 ficam para a próxima LTS.

## Alternativas consideradas

- .NET 11 (STS): mesmo prazo, ecossistema menos maduro.
