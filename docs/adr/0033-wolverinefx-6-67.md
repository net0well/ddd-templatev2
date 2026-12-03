# ADR-0033: WolverineFx 6.67

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

O ADR-0004 deixou a versão do WolverineFx para o spike da Fase 0, comparando a 6.67.0 (estável) e a 7.0 (RC). O spike
validou os nove pontos de [FILAS.md §9](../FILAS.md#9-pontos-validados-no-spike-da-fase-0) nas duas versões, com
PostgreSQL 18.6, RabbitMQ 4.4 e três processos no mesmo armazenamento (Api e duas réplicas do Jobs):

| Ponto | 6.67.0 | 7.0.0-rc.5 |
|---|---|---|
| Api só envia, Jobs consome | OK | OK |
| Transação automática pelo repositório | OK | OK |
| `[NonTransactional]` e `InvokeAsync` de gravação (transações separadas) | OK | OK |
| Um consumidor ativo no cluster, nunca a Api | OK (Api em `Balanced`, nas duas ordens de subida) | OK (também com `RunAsHttpOnlyNode`) |
| Outbox da Api entregue pelo Jobs, na parada e na queda | OK | OK |
| Quorum, paralelismo, circuit breaker, DLQ por fila | OK | OK |
| Exceção do `InvokeAsync` sem embrulho | OK | OK |

A 7.0 traz papéis de nó (`RunAsHttpOnlyNode`) e a gravação das mensagens de um handler sem transação antes de concluir
(`PersistOutgoingMessagesBeforeCompletion`). Ainda é RC e muda padrões que afetam o projeto:
- o nome do usuário vai em toda mensagem e fica gravado no outbox (`EnableRelayOfUserName`), que é dado pessoal;
- a geração de código estática passa a ser obrigatória em produção (`codegen write`);
- analisadores `WOLV0001` a `WOLV0004` ligados, que viram erro com warnings como erro;
- o inbox é reconstruído como tabela particionada no PostgreSQL na primeira subida.

## Decisão

- **WolverineFx 6.67.0** (e os pacotes `.RabbitMQ`, `.Postgresql`, `.EntityFrameworkCore`, `.FluentValidation` e
  `.RuntimeCompilation` na mesma versão). A estável passou nos nove pontos; a 7.0 não resolve nada que a 6.67 não
  resolva neste desenho.
- **Configuração confirmada** em [FILAS.md §4](../FILAS.md#4-configuração-infrastructuredependencyinjectioncs):
  - `WolverineFx.RuntimeCompilation` nos executáveis;
  - DLQ nativa e `DeliveryLimit = -1` configurados na fila (`DeclareQueue`), para a Api e o Jobs declararem igual;
  - `EnableWolverineControlQueues()` para a comunicação entre os nós.
- **Migração para a 7.x** depois que ela sair como estável, com ADR próprio. Pontos a decidir nela: `RunAsHttpOnlyNode`
  na Api, `PersistOutgoingMessagesBeforeCompletion` e `EnableRelayOfUserName = false`.

## Consequências

**Positivas:** versão estável, comportamento comprovado com o desenho do projeto; a configuração das filas e os pacotes
estão documentados.

**Negativas e riscos:**
- na 6.67 a Api participa da eleição de líder como qualquer nó; o spike não viu a fila exclusiva ir para ela, mas o papel
  "só HTTP" só chega com a 7.0;
- um handler `[NonTransactional]` que enviasse mensagem poderia perdê-la (regra já proibida pelo ADR-0030);
- haverá uma migração para a 7.x, com mudanças de padrão a revisar.

## Alternativas consideradas

- **7.0.0-rc.5:** passou nos mesmos pontos, mas é RC e muda padrões que exigem decisões (dado pessoal no outbox,
  geração de código estática, analisadores, DDL na primeira subida).
