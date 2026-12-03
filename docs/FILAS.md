# Filas (RabbitMQ com Wolverine)

Todo trabalho assíncrono é um **comando** enviado para uma **fila com nome próprio** no RabbitMQ, consumida por um
handler no processo `Jobs`. Não há eventos nem pub/sub ([ADR-0005](adr/0005-sem-eventos-somente-comandos.md),
[ADR-0006](adr/0006-rabbitmq-filas-de-comando.md)).

## 1. Modelo

```
quem envia (Api ou handler no Jobs)          RabbitMQ                    quem consome (Jobs)
await bus.SendAsync(new XCommand(...)) ──► outbox ──► fila x ──► XHandler.Handle(XCommand)
```

- **Uma fila por comando,** com o nome do comando em kebab-case.
- **Quem envia** sabe exatamente para onde vai o trabalho; não existe "quem quiser ouvir".
- **Quem consome** é sempre o processo `Jobs`. A Api só envia.
- **Várias réplicas do `Jobs`** dividem as mensagens de cada fila (consumidores concorrentes), exceto nas filas de
  sincronismo, que processam uma mensagem por vez em todo o cluster.
- **Mensagens pequenas:** levam só IDs (`ExecucaoId`, `AtualizacaoEmLoteId`). Os dados ficam no banco.

## 2. Filas

| Fila | Command | Handler | Configuração |
|---|---|---|---|
| `sincronizar-contas` | `SincronizarContasCommand(ExecucaoId)` | `SincronizarContasHandler` | Uma por vez no cluster, circuit breaker |
| `sincronizar-contatos` | `SincronizarContatosCommand(ExecucaoId)` | `SincronizarContatosHandler` | Uma por vez no cluster, circuit breaker |
| `sincronizar-oportunidades` | `SincronizarOportunidadesCommand(ExecucaoId)` | `SincronizarOportunidadesHandler` | Uma por vez no cluster, circuit breaker |
| `enviar-atualizacao-em-lote` | `EnviarAtualizacaoEmLoteCommand(AtualizacaoEmLoteId)` | `EnviarAtualizacaoEmLoteHandler` (sObject Collections ou Bulk API) | Paralelismo 2, circuit breaker |
| `gerar-exportacao` | `GerarExportacaoCommand(ExportacaoId)` | `GerarExportacaoHandler` (lê só o banco) | Paralelismo 2 |

- **Tipo:** filas **quorum** (duráveis e replicadas no cluster do RabbitMQ).
- **DLQ por fila:** cada fila tem a sua fila de erros, com o mesmo nome mais `-erros` (por exemplo
  `sincronizar-contas-erros`). Visível no painel do RabbitMQ.
- **As que chamam o Salesforce** têm circuit breaker e paralelismo baixo. Se o Salesforce começa a falhar, essas filas
  pausam em vez de gastar tentativas e cota. A `gerar-exportacao` não chama o Salesforce e não pausa junto.
- **Sincronismo uma mensagem por vez:** duas leituras do mesmo objeto ao mesmo tempo só gastariam cota. A fila de cada
  objeto tem um único consumidor ativo no cluster (`ListenWithStrictOrdering`); objetos diferentes rodam em paralelo.

## 3. Transação e outbox

A transação é a **automática do Wolverine** ([ADR-0007](adr/0007-transacao-e-outbox-do-wolverine.md)):

1. O Wolverine abre a transação antes do handler.
2. O handler altera dados pelo repositório e envia comandos com `bus.SendAsync`.
3. No fim, o Wolverine faz o `SaveChangesAsync` **e grava os comandos no outbox, na mesma transação**.
4. Depois do commit, os comandos vão para o RabbitMQ. Se o RabbitMQ estiver fora, ficam no banco e são reenviados.

Resultado: o comando só existe se o dado foi salvo (a `ExecucaoSincronizacao` ou a `AtualizacaoEmLote`), e nenhum
comando salvo se perde.

- **Handler `[NonTransactional]`** (o que chama o Salesforce ou faz trabalho longo) não abre transação. Cada resultado é
  gravado por um `Request` chamado com `bus.InvokeAsync`, que tem a sua própria transação curta (por exemplo, uma página
  do sincronismo) ([ADR-0030](adr/0030-salesforce-fora-da-transacao.md)).
- **Handler `[NonTransactional]` não envia mensagem:** sem a transação, o Wolverine 6 grava a mensagem no outbox só
  depois que o handler termina e a descarta se essa gravação falhar. Quem precisa enviar é um `Request` com transação.
- **Inbox:** cada mensagem recebida é gravada antes do processamento, e uma mensagem repetida (mesmo ID) é descartada.

## 4. Configuração (Infrastructure/DependencyInjection.cs)

Esboço; os nomes exatos da API do Wolverine são confirmados na Fase 0.

```csharp
public static void ConfigurarWolverineComum(this WolverineOptions opts, IConfiguration configuracao, IHostEnvironment ambiente)
{
    var banco = configuracao.GetConnectionString("integrationhub-db")!;

    opts.PersistMessagesWithPostgresql(banco, SchemaHelper.SchemaWolverine);
    opts.UseEntityFrameworkCoreTransactions();
    opts.Policies.AutoApplyTransactions();
    opts.Policies.UseDurableOutboxOnAllSendingEndpoints();
    opts.Policies.UseDurableInboxOnAllListeners();
    opts.UseFluentValidation();
    opts.Discovery.IncludeAssembly(typeof(Application.DependencyInjection).Assembly);

    opts.UseRabbitMq(new Uri(configuracao.GetConnectionString("rabbitmq")!))
        .AutoProvision()
        .UseQuorumQueues()
        .ConfigureListeners(fila => fila.DeadLetterQueueing(new DeadLetterQueue($"{fila.QueueName}-erros")));

    opts.PublishMessage<SincronizarContasCommand>().ToRabbitQueue("sincronizar-contas");
    opts.PublishMessage<SincronizarContatosCommand>().ToRabbitQueue("sincronizar-contatos");
    opts.PublishMessage<SincronizarOportunidadesCommand>().ToRabbitQueue("sincronizar-oportunidades");
    opts.PublishMessage<EnviarAtualizacaoEmLoteCommand>().ToRabbitQueue("enviar-atualizacao-em-lote");
    opts.PublishMessage<GerarExportacaoCommand>().ToRabbitQueue("gerar-exportacao");

    ConfigurarPoliticasDeErro(opts);

    if (ambiente.IsDevelopment())
        opts.Durability.Mode = DurabilityMode.Solo;
}

public static void ConfigurarWolverineJobs(this WolverineOptions opts, IConfiguration configuracao, IHostEnvironment ambiente)
{
    opts.ConfigurarWolverineComum(configuracao, ambiente);

    foreach (var fila in new[] { "sincronizar-contas", "sincronizar-contatos", "sincronizar-oportunidades" })
        opts.ListenToRabbitQueue(fila)
            .ListenWithStrictOrdering()
            .CircuitBreaker(PausarQuandoOSalesforceFalhar);

    opts.ListenToRabbitQueue("enviar-atualizacao-em-lote")
        .MaximumParallelMessages(2)
        .CircuitBreaker(PausarQuandoOSalesforceFalhar);

    opts.ListenToRabbitQueue("gerar-exportacao").MaximumParallelMessages(2);
}

private static void PausarQuandoOSalesforceFalhar(CircuitBreakerOptions cb)
{
    cb.MinimumThreshold = 5;
    cb.FailurePercentageThreshold = 50;
    cb.TrackingPeriod = 5.Minutes();
    cb.PauseTime = 2.Minutes();
}
```

- **Api:** chama só `ConfigurarWolverineComum`. Envia comandos, mas não escuta nenhuma fila.
- **Jobs:** chama `ConfigurarWolverineJobs`, que acrescenta os consumidores.
- **`MaximumParallelMessages` só vale em consumidor durável ou com buffer.** Por padrão, as filas do RabbitMQ no Wolverine
  são `Inline` e ignoram o paralelismo; aqui todas são duráveis (`UseDurableInboxOnAllListeners`).
- **Modo de durabilidade:**
  - **desenvolvimento:** `Solo` (um processo de cada);
  - **demais ambientes:** `Balanced` (o padrão com persistência). É nele que existe a eleição de líder, que garante o
    consumidor único das filas de sincronismo (`ListenWithStrictOrdering`) e recupera o outbox de um processo que caiu.
    No `Solo`, cada processo abre todos os consumidores.
- **Api e Jobs no mesmo banco:** os dois processos usam o mesmo armazenamento do Wolverine. A versão 7 do Wolverine traz
  papéis de nó (*node roles*) justamente para um processo só HTTP ter o outbox recuperado por outro. Na 6.x, isso é
  validado no spike ([seção 9](#9-pontos-a-validar-na-fase-0-spike)).

## 5. Erros, retry e DLQ

```csharp
private static void ConfigurarPoliticasDeErro(WolverineOptions opts)
{
    opts.OnException<DbUpdateException>().Or<DbUpdateConcurrencyException>()
        .RetryWithCooldown(100.Milliseconds(), 250.Milliseconds(), 500.Milliseconds());

    opts.OnException<NpgsqlException>().Or<TimeoutException>()
        .RetryWithCooldown(1.Seconds(), 5.Seconds(), 15.Seconds())
        .Then.MoveToErrorQueue();

    opts.OnException<HttpRequestException>().Or<ExecutionRejectedException>()
        .ScheduleRetry(1.Minutes(), 5.Minutes(), 15.Minutes())
        .Then.MoveToErrorQueue();

    opts.OnException<DomainException>().MoveToErrorQueue();
    opts.OnException<NotFoundException>().MoveToErrorQueue();
}
```

| Situação | Comportamento |
|---|---|
| Conflito de concorrência (`xmin`) ou índice único | Retry curto e imediato |
| Banco instável | Retry curto → DLQ |
| Salesforce fora do ar, lento, com cota estourada ou com circuito aberto | Reagenda para 1, 5 e 15 min → DLQ |
| Regra de negócio ou dado inexistente | DLQ direto |
| Chamada pelo mediator na Api | A exceção chega ao controller e vira ProblemDetails |

**DLQ:**
- **Quem move:** esgotadas as tentativas (`MoveToErrorQueue`), o Wolverine move a mensagem para a **DLQ da própria fila**
  no RabbitMQ (`<fila>-erros`), usando o dead-lettering nativo do RabbitMQ. A mensagem fica lá com o conteúdo original,
  para investigação.
- **Limite de reentregas do RabbitMQ:** desde o RabbitMQ 4.0, uma fila quorum descarta a mensagem depois de **20
  reentregas**, a menos que exista uma DLQ configurada. Como cada fila tem a sua `-erros`, a mensagem vai para lá em vez
  de sumir.
- **Recuperação do fluxo:** nenhuma mensagem da DLQ precisa ser devolvida à fila; o banco guarda o estado e o fluxo se
  recupera sozinho ([seção 7](#7-quem-reprocessa-as-mensagens-com-erro)).
- **Alerta:** qualquer mensagem nova numa fila `-erros` gera alerta ([OBSERVABILIDADE.md](OBSERVABILIDADE.md#6-alertas-grafana)).

## 6. Durabilidade: onde a mensagem fica guardada

A mensagem nunca fica só na memória. São três pontos de gravação:

| Momento | Onde fica | O que garante |
|---|---|---|
| Antes de chegar ao RabbitMQ | Outbox no PostgreSQL (schema `wolverine`) | RabbitMQ fora do ar não perde o comando: ele espera no banco e é reenviado |
| Na fila | Fila **quorum** do RabbitMQ: gravada em disco e replicada entre os nós do cluster | Reinício ou queda de um nó do RabbitMQ não perde mensagens |
| Ao ser consumida | Inbox no PostgreSQL | O Jobs grava a mensagem antes de confirmar ao RabbitMQ; queda no meio do processamento não perde nada, e repetição é descartada |

- **Desenvolvimento:** o RabbitMQ do Aspire tem um nó só, com volume de dados. As filas são duráveis, mas sem réplica.
- **Produção:** cluster com 3 nós, para que a fila quorum continue funcionando com um nó fora.

**Fila quorum:**
- é o tipo de fila replicada do RabbitMQ, baseado no algoritmo Raft;
- um nó é o líder e os outros são seguidores, e uma mensagem só é confirmada quando a maioria (2 de 3) a gravou em disco;
- se o líder cair, outro assume, sem perder mensagem;
- desde o RabbitMQ 4.0, é o tipo recomendado para filas duráveis e críticas, porque o espelhamento de filas clássicas foi removido.

Usamos quorum desde o desenvolvimento porque o tipo de uma fila não muda sem recriá-la. Ao passar para o cluster,
`rabbitmq-queues grow` acrescenta as réplicas.

**Como montar o cluster em produção** (decidido junto com a plataforma de deploy, na Fase 5):

| Opção | Como | Quem opera |
|---|---|---|
| Serviço gerenciado | CloudAMQP ou Amazon MQ for RabbitMQ, em plano de cluster com 3 nós | O fornecedor |
| Kubernetes | RabbitMQ Cluster Operator (oficial): `RabbitmqCluster` com `replicas: 3`, volumes persistentes e um pod por nó do Kubernetes | O time de infraestrutura |
| Máquinas virtuais | 3 servidores RabbitMQ no mesmo cluster (mesmo Erlang cookie, descoberta entre nós) e um balanceador na frente | O time de infraestrutura |

- **Na aplicação** não muda nada além da connection string, que aponta para o balanceador ou DNS do cluster. O cliente
  do RabbitMQ reconecta sozinho em outro nó se um cair.
- **Sem cluster:** com um nó só, uma queda do RabbitMQ não perde comandos (eles esperam no outbox e as filas estão em
  disco), mas o processamento para até ele voltar.

## 7. Quem reprocessa as mensagens com erro

A DLQ (`<fila>-erros`) é o lugar onde a mensagem **para**: ninguém a reprocessa automaticamente. Reprocessar sozinho um
erro permanente (dado inválido, bug) criaria um ciclo sem fim. Como o estado de cada fluxo está no banco, a recuperação
não depende da mensagem morta:

| Mensagem na DLQ | O que ficou no banco | Quem recupera |
|---|---|---|
| `Sincronizar<Objetos>Command` | `ExecucaoSincronizacao` `EmAndamento`, sem progresso | **Automático:** o próximo `SincronizarCrmJob` (até 15 min) marca a execução como `Falhou` depois de 30 min sem progresso e inicia outra, que retoma pela marca d'água. O endpoint de sincronismo faz o mesmo na hora |
| `EnviarAtualizacaoEmLoteCommand` | `AtualizacaoEmLote` `Recebida` (com ou sem `JobIdCrm`) | **Automático:** depois de 1 h, o `AcompanharAtualizacoesEmLoteJob` resolve o lote sem aplicar nada duas vezes: sem job, marca `Falhou`; com job aberto, aborta o job e marca `Falhou`; com job já fechado, passa a acompanhá-lo ([DOMINIO.md](DOMINIO.md#envio-interrompido)) |
| `GerarExportacaoCommand` | `Exportacao` `Solicitada` | **Manual:** o usuário pede a exportação de novo; a antiga continua `Solicitada` e não é baixável |

**Mensagens antigas na DLQ:** ficam só como registro do erro. São removidas depois de analisadas, ou expiram pelo
prazo de retenção configurado nas filas de erros. Se for preciso devolver uma mensagem à fila original, isso é feito
pelo painel do RabbitMQ (plugin Shovel), depois de corrigida a causa.

## 8. Idempotência e ordem

- **Repetição da mesma mensagem:** o inbox descarta (mesmo ID).
- **Sincronismo:**
  - ler o mesmo registro duas vezes dá `Ignorado` (o `SystemModstamp` é igual);
  - uma tentativa atrasada de uma execução já encerrada é ignorada pelo handler.
- **Lote:**
  - o handler de envio só envia lote `Recebida`;
  - **Collections:** reenviar os grupos de 200 já aplicados repete a mesma alteração, com o mesmo resultado final;
  - **Bulk:** o `JobIdCrm` é gravado antes do envio do CSV. A nova tentativa consulta esse job: se ele já foi fechado,
    só passa a acompanhá-lo; se ficou aberto, aborta e cria outro. O mesmo job nunca é aplicado duas vezes.
- **Exportação:** o handler só gera exportação `Solicitada`; gerar de novo produz o mesmo arquivo.
- **Ordem:** não há garantia de ordem entre filas. Os handlers sempre buscam o estado atual no banco ou no Salesforce,
  em vez de confiar no conteúdo da mensagem.

## 9. Pontos a validar na Fase 0 (spike)

- [ ] A Api só enviando (sem consumir filas) e o Jobs consumindo, com o mesmo banco: o modo de durabilidade da Api
      (`Balanced` sem consumidores) e a recuperação de envios pendentes da Api pelo Jobs.
- [ ] Transação automática em handler que só recebe o repositório (detecção do `DbContext` indireto).
- [ ] `[NonTransactional]` em handler que usa query service e chama o Salesforce.
- [ ] `bus.InvokeAsync` de um `Request` de gravação **dentro** de um handler `[NonTransactional]`: o handler interno abre
      e confirma a sua própria transação, com o seu próprio `DbContext` (comportamento descrito na documentação; falta o
      teste com EF Core e PostgreSQL).
- [ ] `ListenWithStrictOrdering` no RabbitMQ em `Balanced`: um único consumidor ativo com duas réplicas do `Jobs`, e o
      consumidor **nunca** atribuído a um processo da Api (que não declara a fila).
- [ ] Api e Jobs com o mesmo armazenamento: outbox da Api recuperado pelo Jobs quando a Api cai. Comparar 6.67 e 7.0
      (*node roles*) e registrar a escolha da versão num ADR.
- [ ] Filas quorum, `CircuitBreaker` e `MaximumParallelMessages` nos consumidores do RabbitMQ.
- [ ] DLQ por fila (`<fila>-erros`) recebendo a mensagem depois de esgotadas as tentativas.
- [ ] Exceções do `InvokeAsync` chegando ao controller sem embrulho.

## 10. Referências

| Tema | Link oficial |
|---|---|
| Transação automática, `[NonTransactional]` e outbox | [EF Core transactional middleware](https://wolverinefx.net/guide/durability/efcore/transactional-middleware.html), [EF Core inbox/outbox](https://wolverinefx.net/guide/durability/efcore/outbox-and-inbox.html) |
| Mensagem guardada antes de o handler terminar (6.x e 7.0) | [Durable messaging](https://wolverinefx.net/guide/durability/) |
| `InvokeAsync` dentro de handler | [Best practices](https://wolverinefx.net/introduction/best-practices.html), [Message Bus](https://wolverinefx.net/guide/messaging/message-bus.html) |
| Modos de durabilidade e líder | [Leadership and troubleshooting](https://wolverinefx.net/guide/durability/leadership-and-troubleshooting.html), [Node roles (7.0, ainda só no repositório)](https://github.com/JasperFx/wolverine/blob/main/docs/guide/durability/node-roles.md) |
| `ListenWithStrictOrdering` e consumidores | [Listeners](https://wolverinefx.net/guide/messaging/listeners.html), [Exclusive node processing](https://wolverinefx.net/guide/messaging/exclusive-node-processing.html) |
| RabbitMQ no Wolverine | [Listening](https://wolverinefx.net/guide/messaging/transports/rabbitmq/listening.html), [Dead letter queues](https://wolverinefx.net/guide/messaging/transports/rabbitmq/deadletterqueues.html), [Object management (quorum)](https://wolverinefx.net/guide/messaging/transports/rabbitmq/object-management.html) |
| Políticas de erro | [Error handling](https://wolverinefx.net/guide/handlers/error-handling.html) |
| Filas quorum e limite de reentregas | [RabbitMQ: Quorum Queues](https://www.rabbitmq.com/docs/quorum-queues) |
| DLX | [RabbitMQ: Dead Letter Exchanges](https://www.rabbitmq.com/docs/dlx) |
| Cluster e réplicas | [Clustering Guide](https://www.rabbitmq.com/docs/clustering), [rabbitmq-queues](https://www.rabbitmq.com/docs/man/rabbitmq-queues.8) |
| Mover mensagens da DLQ | [Dynamic Shovels](https://www.rabbitmq.com/docs/shovel-dynamic) |
| Kubernetes | [RabbitMQ Cluster Operator](https://www.rabbitmq.com/kubernetes/operator/operator-overview) |
