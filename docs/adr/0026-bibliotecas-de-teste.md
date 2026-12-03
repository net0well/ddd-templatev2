# ADR-0026: xUnit v3, FakeItEasy e Shouldly

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Bibliotecas de teste gratuitas e conhecidas pelo time. O FluentAssertions 8+ é comercial.

## Decisão

| Uso | Biblioteca |
|---|---|
| Framework | xUnit v3 |
| Fakes | FakeItEasy |
| Asserções | Shouldly |
| Tempo | `FakeTimeProvider` |
| Integração | Testcontainers (PostgreSQL e RabbitMQ) e Alba |
| Sistemas externos | WireMock.Net |
| Arquitetura | ArchUnitNET |

- **Nomes:** métodos `Deve<Resultado>_Quando<Condicao>` e classes `<Alvo>Tests`.
- **Corpo:** sem comentários de seção.

## Consequências

**Positivas:** tudo gratuito; o Alba devolve o host real para as sessões rastreadas do Wolverine.

**Negativas e riscos:** Shouldly, Alba e WireMock podem ser novos para parte do time.

## Alternativas consideradas

- NSubstitute ou Moq: o time já conhece FakeItEasy.
