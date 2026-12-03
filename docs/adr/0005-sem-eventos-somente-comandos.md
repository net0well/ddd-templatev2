# ADR-0005: Sem eventos: somente comandos

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Arquiteturas orientadas a eventos (domain events, integration events, pub/sub) espalham o fluxo: quem publica não sabe
quem reage, e entender um processo exige seguir vários handlers. Para o IntegrationHub, o time prefere fluxos explícitos.

## Decisão

- **Sem eventos.** Nada de domain events, integration events ou pub/sub.
- **Trabalho assíncrono é um comando:** `<Acao>Command` com destino certo, ou seja, uma fila com nome próprio e um handler.
- **Quem envia decide o próximo passo,** explicitamente, com `bus.SendAsync(new ProximoPassoCommand(...))`.
- **Trabalho por horário** é um job do Hangfire ([ADR-0008](0008-hangfire-para-trabalho-por-horario.md)).
- **Efeitos colaterais de uma falha** (log, métrica) ficam no próprio handler que registra o resultado.

## Consequências

**Positivas:**
- para entender um fluxo basta ler os handlers em sequência;
- cada passo tem uma fila visível no RabbitMQ.

**Negativas e riscos:**
- acrescentar uma reação nova a algo exige alterar o handler que envia, porque não dá para só "assinar" um evento;
- se outro sistema precisar ser avisado do que acontece no hub, esta decisão precisa ser revista.

## Alternativas consideradas

- Domain events + integration events (como nas versões anteriores): mais desacoplado, porém mais difícil de seguir.
