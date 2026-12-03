# ADR-0006: RabbitMQ com uma fila por comando

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

O trabalho em segundo plano (sincronizar contas, contatos e oportunidades, enviar lotes ao Salesforce e gerar
exportações) precisa sair da Api e ser executado pelo processo `Jobs`, com várias réplicas dividindo a carga e sem
perder mensagens.

## Decisão

- **RabbitMQ**, operado pelo Wolverine.
- **Uma fila por comando**, com o nome do comando em kebab-case (`sincronizar-contas`), do tipo quorum (durável e
  replicada).
- **A Api só envia; o `Jobs` consome.**
- **Filas que chamam sistema externo** têm paralelismo limitado e circuit breaker.
- **Rotas explícitas:** cada `Command` é roteado com `PublishMessage<T>().ToRabbitQueue(...)`; nenhum comando é
  processado no processo que o enviou.
- **DLQ por fila:** cada fila tem a sua fila de erros (`<fila>-erros`). Esgotadas as tentativas, o Wolverine move a
  mensagem para lá pelo dead-lettering nativo do RabbitMQ.

## Consequências

**Positivas:**
- cada passo do fluxo é visível no painel do RabbitMQ (mensagens prontas, em processamento, taxa);
- réplicas do `Jobs` dividem o trabalho;
- um sistema externo fora do ar só pausa a fila dele.

**Negativas e riscos:** mais uma peça para operar (cluster, monitoramento, atualização).

## Alternativas consideradas

- Filas locais duráveis do Wolverine, sem RabbitMQ: menos infraestrutura, mas o trabalho fica preso ao processo que o
  criou e não dá para separar Api e Jobs com a mesma clareza.
- Hangfire para todo trabalho em segundo plano: mistura agendamento com processamento imediato.
