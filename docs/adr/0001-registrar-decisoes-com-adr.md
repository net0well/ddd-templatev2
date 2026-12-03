# ADR-0001: Registrar decisões com ADR

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

O IntegrationHub vai crescer a cada sistema integrado. Quem chegar depois precisa saber o que foi decidido e por quê.

## Decisão

Toda decisão de arquitetura relevante vira um ADR em `docs/adr/`, numerado, com contexto, decisão, consequências e
alternativas. Mudança de decisão gera um novo ADR, que substitui o anterior.

## Consequências

**Positivas:** histórico junto do código; revisão de PR pode cobrar ADR em mudança estrutural.

**Negativas e riscos:** exige disciplina para escrever na hora da decisão.

## Alternativas consideradas

- Wiki externa: separa a decisão do código.
