# ADR-0012: Controllers + mediator

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

A API precisa de endpoints familiares ao time e que mantenham o `Application` isolado.

## Decisão

- **Controllers da API:** em `Controllers/v1`, herdando `ApiControllerBase`. Cada action monta o `<Acao>Request` e chama
  `IMessageBus.InvokeAsync`.
- **Respostas das ações enfileiradas:** quando a ação só coloca trabalho na fila (sincronismo, lote de atualização,
  exportação), a resposta é 202 com `Location`.
- **Validação:** pelo middleware FluentValidation do Wolverine.

## Consequências

**Positivas:** controllers finos; autorização declarativa; o mesmo estilo de chamada nos controllers e nos jobs.

**Negativas e riscos:** um pouco mais de cerimônia que Minimal API.

## Alternativas consideradas

- Minimal API: o time prefere controllers.
- Wolverine.HTTP: mistura a entrada HTTP com o caso de uso.
