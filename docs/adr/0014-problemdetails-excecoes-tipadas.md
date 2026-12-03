# ADR-0014: ProblemDetails e exceções tipadas

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

As respostas precisam de um padrão único. No Wolverine, exceção desfaz a transação, impede o envio do outbox e aciona
retry e dead letter; `Result<T>` não faz isso.

## Decisão

- **Sucesso:** DTO puro, com o status correto (200; 202 com `Location` para trabalho enfileirado). Listas usam
  `PagedResponse<T>`.
- **Erro:** ProblemDetails (RFC 9457) com `codigo` estável e `traceId`.
- **Conversão central:** um único `ProblemDetailsExceptionHandler` converte as exceções:
  - `ValidationException` → 400;
  - `NotFoundException` → 404;
  - `ConflictException` e concorrência → 409;
  - `BusinessRuleViolationException` e `RejeitadoPeloCrmException` (o Salesforce recusou uma alteração) → 422;
  - falha de sistema externo → 503;
  - qualquer outra → 500.
- **Desfecho esperado de integração** (registro ignorado no sincronismo, lote recusado ou com falhas no Salesforce) é
  resultado registrado na `ExecucaoSincronizacao` ou na `AtualizacaoEmLote`, não exceção.

## Consequências

**Positivas:** padrão de mercado; integração correta com transação e retry; front decide pelo `codigo`.

**Negativas e riscos:** é preciso distinguir desfecho esperado de falha (regras nas convenções).

## Alternativas consideradas

- `Result<T>`: risco de commit parcial e sem retry.
- Envelope próprio: fora do padrão e não cobre os erros do framework.
