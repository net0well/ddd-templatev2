# ADR-0004: WolverineFx como mediator e para as filas

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Precisamos de um mediator para o CQRS (consultas e ações imediatas) e de envio e consumo confiáveis de comandos pelo
RabbitMQ (outbox, retry, dead letter), sem biblioteca comercial. Na época:
- MediatR 13+ e MassTransit 9+ são comerciais;
- o MediatR 12.5 está congelado;
- o suporte do MassTransit 8 termina em 31/12/2026.

## Decisão

**WolverineFx** (MIT) para os dois papéis:
- **mediator:** `IMessageBus.InvokeAsync` nos controllers e jobs;
- **filas:** `IMessageBus.SendAsync` para enviar comandos ao RabbitMQ e handlers para consumi-los.

**Handlers** são classes `sealed` com construtor e método `Handle`, encontradas pelo Wolverine.

**Versão:** escolhida no spike da Fase 0, comparando a 6.67.0 (estável) e a 7.0, e registrada num ADR novo.

## Consequências

**Positivas:**
- uma biblioteca só para mediator, outbox, filas, retry, agendamento e circuit breaker;
- o consumidor de uma fila é o próprio handler, sem camada de repasse.

**Negativas e riscos:**
- convenções do Wolverine (nomes `Handler` e `Handle`, geração de código) para o time aprender;
- lançamentos frequentes: fixar a versão.

## Alternativas consideradas

- MediatR 12.5 + Wolverine nas filas: duas bibliotecas, uma congelada, e consumidores que só repassam para o mediator.
- `Mediator` 3.x (MIT) + Wolverine: mesma duplicação.
- RabbitMQ.Client direto: publicador, consumidor e garantia de entrega escritos por nós.
