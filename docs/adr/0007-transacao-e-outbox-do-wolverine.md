# ADR-0007: Transação e outbox automáticos do Wolverine, sem `IUnitOfWork`

- **Status:** Aceita; complementada pelo [ADR-0041](0041-gestao-de-usuarios-papeis-e-auditoria.md) (a persistência e a transação automática entram com a gestão de usuários, antes do RabbitMQ)
- **Data:** 2026-12-03

## Contexto

Gravar a `ExecucaoSincronizacao`, a `AtualizacaoEmLote` ou a `Exportacao` no PostgreSQL e enviar o comando ao
RabbitMQ são duas operações em sistemas diferentes. Sem cuidado, uma acontece sem a outra:
- o registro fica parado (`EmAndamento`, `Recebida` ou `Solicitada`) sem que nada o processe;
- ou o comando de uma operação desfeita é processado.

Foi avaliado um `IUnitOfWork` explícito, implementado sobre o outbox do Wolverine (`IDbContextOutbox`). O Wolverine já
oferece um unit of work implícito, que faz o mesmo sem código nosso.

## Decisão

- **Transação automática do Wolverine** (`AutoApplyTransactions`). Todo handler que usa o `DbContext`, inclusive por
  repositório, roda numa transação. No fim, o Wolverine faz o `SaveChangesAsync` e grava no outbox os comandos enviados
  com `bus.SendAsync`, tudo junto. Depois do commit, envia ao RabbitMQ e, se ele estiver fora, tenta de novo.
- **Sem `IUnitOfWork` e sem port de fila próprio.** O handler usa o `IMessageBus` do Wolverine.
- **Handler que chama sistema externo leva `[NonTransactional]`**, para não segurar uma transação durante a chamada HTTP.
  Um teste de arquitetura garante isso.
- **Inbox durável:** cada mensagem recebida é gravada antes do processamento, e repetições são descartadas.

## Consequências

**Positivas:**
- nenhum código de transação ou outbox nosso;
- caminho padrão e documentado do Wolverine;
- não existe o erro silencioso de esquecer o commit.

**Negativas e riscos:**
- o commit não aparece no código: a regra "o handler salva tudo no fim" está documentada nas convenções;
- esquecer o `[NonTransactional]` seria pego pelo teste de arquitetura.

## Alternativas consideradas

- `IUnitOfWork` explícito com `IDbContextOutbox`: commit visível, mas com código nosso, um ponto técnico a validar e o
  risco de esquecer o commit.
- Enviar ao RabbitMQ depois do commit, sem outbox: perde mensagens em queda, e a recuperação ficaria só com o job de
  reenfileirar.
