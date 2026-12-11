# Filas (RabbitMQ com Wolverine)

Todo trabalho assíncrono é um **comando** enviado para uma **fila com nome próprio** no RabbitMQ, consumida por um
handler no processo `Jobs`. Não há eventos nem pub/sub ([ADR-0005](adr/0005-sem-eventos-somente-comandos.md),
[ADR-0006](adr/0006-rabbitmq-filas-de-comando.md)).

**Hoje:** as filas chegam na Fase 3 (e a divisão dos processos será revista no início dela, pelo
[ROADMAP.md](ROADMAP.md#proposta-processos-api-workers-e-scheduler)). O que já está em uso é a persistência
(`PersistMessagesWithPostgresql`, no schema `wolverine`) e a transação automática (`UseEntityFrameworkCoreTransactions` e
`AutoApplyTransactions`) do Wolverine, sem o RabbitMQ, desde a gestão de usuários
([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)): a auditoria é gravada pelo `RegistrarAuditoriaRequest`,
com transação ([seção 3](#3-transação-e-outbox)).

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

**Em uso hoje, sem fila:** os handlers da gestão de usuários são `[NonTransactional]` (chamam o Keycloak) e gravam a
auditoria com `bus.InvokeAsync(new RegistrarAuditoriaRequest(...))`. O `RegistrarAuditoriaHandler` depende do
repositório, que depende do `DbContext`: o Wolverine abre a transação, o handler só adiciona o registro, e o Wolverine
faz o `SaveChangesAsync` e o commit no fim. Se o handler lançar, nada é gravado. O `ListarRegistrosAuditoriaHandler` (só
leitura) também roda na transação automática.

## 4. Configuração (Infrastructure/DependencyInjection.cs)

**Hoje** (sem o RabbitMQ; a Api chama o método, e o Jobs ainda não usa o Wolverine):

```csharp
public static void ConfigurarWolverineComum(this WolverineOptions opts, IConfiguration configuracao, IHostEnvironment ambiente)
{
    var banco = configuracao.GetConnectionString(IntegrationHubDbContextOptions.NomeDaConnectionString)!;

    opts.PersistMessagesWithPostgresql(banco, SchemaHelper.SchemaWolverine);
    opts.UseEntityFrameworkCoreTransactions();
    opts.Policies.AutoApplyTransactions();
    opts.UseFluentValidation();
    opts.Discovery.IncludeAssembly(typeof(Application.DependencyInjection).Assembly);

    if (ambiente.IsDevelopment())
        opts.Durability.Mode = DurabilityMode.Solo;
}
```

- **`DbContext` simples:** o `AddPersistence` registra o contexto com `AddDbContext` e
  `optionsLifetime: ServiceLifetime.Singleton`, a forma da documentação do Wolverine; com as opções `Scoped`, o Wolverine
  recusa gerar o handler com transação. O Jobs usa o mesmo registro sem depender do Wolverine.
- **A Api depende do PostgreSQL para subir:** na subida, o Wolverine cria o schema `wolverine` e registra o nó nele; sem o
  banco, a Api não sobe. Se o banco cair depois, a Api segue no ar, e o health check e a `/rest` mostram o erro.
- **Handler com `HttpClient` tipado:** o código que o Wolverine gera não sabe montar um serviço que vem de uma fábrica
  opaca, como o `KeycloakAdminClient`. A Api registra
  `opts.CodeGeneration.AlwaysUseServiceLocationFor<IUsuarioPort>()`, e o handler recebe o adapter pelo contêiner.

**Com as filas** (Fase 3), a configuração completa, com as APIs confirmadas no spike da Fase 0
([ADR-0033](adr/0033-wolverinefx-6-67.md)):

```csharp
private static readonly string[] Filas =
    ["sincronizar-contas", "sincronizar-contatos", "sincronizar-oportunidades", "enviar-atualizacao-em-lote", "gerar-exportacao"];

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

    var rabbitMq = opts.UseRabbitMq(new Uri(configuracao.GetConnectionString("rabbitmq")!))
        .AutoProvision()
        .UseQuorumQueues()
        .EnableWolverineControlQueues();

    // A fila é configurada uma vez, para a Api (que só publica) e o Jobs (que consome) declararem os mesmos argumentos.
    foreach (var fila in Filas)
        rabbitMq.DeclareQueue(fila, configuracaoDaFila =>
        {
            var queue = (RabbitMqQueue)configuracaoDaFila;
            queue.DeadLetterQueue = new DeadLetterQueue($"{fila}-erros");
            queue.DeliveryLimit = -1;
        });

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
- **Fila configurada na fila, não no listener:** a DLQ (`DeadLetterQueue`) e o limite de reentregas (`DeliveryLimit`) vão
  no `DeclareQueue` da configuração comum. Configurados só no listener (`DeadLetterQueueing`), a Api declara a fila sem
  esses argumentos e, se ela subir antes, o Jobs recebe `PRECONDITION_FAILED - inequivalent arg` do RabbitMQ e não
  consome. O `RabbitMqQueue` (namespace `Wolverine.RabbitMQ.Internal`) é o tipo real da fila; a interface
  `IRabbitMqQueue` não expõe essas duas propriedades.
- **Filas de controle:** `EnableWolverineControlQueues()` liga a comunicação entre os nós pelo RabbitMQ, usada na eleição
  do líder.
- **Geração de código:** os executáveis referenciam `WolverineFx.RuntimeCompilation`; sem ele o host não sobe ("no
  IAssemblyGenerator (Roslyn) is registered"). A alternativa é pré-gerar o código (`dotnet run -- codegen write`) e usar
  `TypeLoadMode.Static`.
- **`MaximumParallelMessages` só vale em consumidor durável ou com buffer.** Por padrão, as filas do RabbitMQ no Wolverine
  são `Inline` e ignoram o paralelismo; aqui todas são duráveis (`UseDurableInboxOnAllListeners`).
- **Modo de durabilidade:**
  - **desenvolvimento:** `Solo` (um processo de cada);
  - **demais ambientes:** `Balanced` (o padrão com persistência). É nele que existe a eleição de líder, que garante o
    consumidor único das filas de sincronismo (`ListenWithStrictOrdering`) e recupera o outbox de um processo que caiu.
    No `Solo`, cada processo abre todos os consumidores.
- **Api e Jobs no mesmo banco:** os dois processos usam o mesmo armazenamento do Wolverine, em `Balanced`. O spike
  confirmou na 6.67 que o Jobs entrega o outbox da Api tanto na parada normal quanto na queda dela, e que a fila com
  consumidor único nunca vai para a Api ([seção 9](#9-pontos-validados-no-spike-da-fase-0)). Na queda, a entrega
  acontece depois do `StaleNodeTimeout` (padrão de 1 min) e das checagens perdidas (`StaleNodeEjectionThreshold`, padrão
  2). A versão 7 do Wolverine acrescenta papéis de nó (`RunAsHttpOnlyNode`), que deixam isso explícito na configuração.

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
- **Limite de reentregas do RabbitMQ:** desde o RabbitMQ 4.0, uma fila quorum descarta a mensagem (ou a manda para a DLQ)
  na 21ª devolução, e cada reinício, reconexão ou parada do consumidor devolve as mensagens que estavam em processamento.
  Como o inbox durável já grava a mensagem antes de confirmar, as filas usam `DeliveryLimit = -1` (sem limite), como o
  próprio Wolverine recomenda; quem manda para a DLQ são as políticas de erro.
- **DLQ nativa:** a mensagem vai para a fila `<fila>-erros` do RabbitMQ. No modo `InteropFriendly`, com consumidor durável,
  ela iria para a tabela `wolverine_dead_letters` do banco; por isso o modo nativo (padrão) é mantido.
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

## 9. Pontos validados no spike da Fase 0

Validados com PostgreSQL 18.6, RabbitMQ 4.4 e três processos no mesmo armazenamento (Api e duas réplicas do Jobs), no
WolverineFx 6.67.0 e no 7.0.0-rc.5 ([ADR-0033](adr/0033-wolverinefx-6-67.md)).

- [x] **Api só envia e o Jobs consome, no mesmo banco, em `Balanced`:** o Jobs processa os comandos da Api.
- [x] **Transação automática em handler que só recebe o repositório:** a entidade é salva e o comando sai pelo outbox no
      mesmo commit. Repositório registrado por lambda: o Wolverine recusa gerar o handler
      (`InvalidServiceLocationException`).
- [x] **`[NonTransactional]` com query service e port:** sem transação em volta.
- [x] **`InvokeAsync` de `Request` de gravação dentro dele:** cada gravação tem o seu `DbContext` e a sua transação, e
      continua salva se o handler externo falhar depois.
- [x] **`ListenWithStrictOrdering` em `Balanced`:** um consumidor ativo por vez com duas réplicas do Jobs, nunca a Api,
      com a Api subindo antes ou depois.
- [x] **Outbox da Api recuperado pelo Jobs:** na parada normal e na queda da Api.
- [x] **Filas quorum, `CircuitBreaker` e `MaximumParallelMessages`:** filas quorum com `x-delivery-limit = -1`; pico de
      paralelismo igual ao configurado; consumidor `Paused` com o circuito aberto.
- [x] **DLQ por fila (`<fila>-erros`):** recebe a mensagem depois de esgotadas as tentativas, com a DLQ configurada na
      fila ([seção 4](#4-configuração-infrastructuredependencyinjectioncs)).
- [x] **Exceções do `InvokeAsync`:** chegam a quem chamou sem embrulho.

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
