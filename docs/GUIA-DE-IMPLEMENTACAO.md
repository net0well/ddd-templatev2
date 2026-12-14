# Guia de implementação

Receitas passo a passo para cada tipo de mudança, com a ordem dos arquivos, os testes e o que conferir. É a base do
**plano** e das **tarefas** no fluxo de [SDD.md](SDD.md): um plano para este projeto deve seguir a receita do tipo de
mudança, sem pular passos.

**Exemplo de referência:** o objeto **Conta** tem todos os padrões das integrações (cópia local, sincronismo,
consulta, atualização imediata, lote e exportação). Na dúvida, abra o arquivo equivalente de Conta e copie a estrutura.
Até a Conta entrar no código (Fase 3), o desenho dela está nas [convenções](CONVENCOES-CODIGO.md) e no
[domínio](DOMINIO.md); o código que já existe é a gestão de usuários, a referência para port e adapter de sistema externo,
handler `[NonTransactional]`, ação auditada, controller com a policy do papel e tela do app.

## 0. Antes de começar

1. Leia os [princípios do README](../README.md#princípios-inegociáveis), as [convenções](CONVENCOES-CODIGO.md) e a seção do [domínio](DOMINIO.md) que a
   mudança toca. Use os termos do [glossário](GLOSSARIO.md).
2. Encontre a receita abaixo e o arquivo equivalente de Conta.
3. Confira as [decisões em aberto](ROADMAP.md#decisões-em-aberto): se a mudança depende de uma, ela precisa ser
   decidida antes.
4. Confira as [armadilhas](#11-armadilhas-conhecidas) do tema.
5. Se a mudança contraria um ADR, escreva um ADR novo antes do código.

## 1. Mapa: que receita usar

| Pedido | Receita |
|---|---|
| "Quero ter uma cópia local de outro objeto do Salesforce" | [2. Novo objeto sincronizado](#2-novo-objeto-sincronizado) |
| "Quero consultar outro objeto do Salesforce" (sem cópia) | [3. Novo objeto consultado na hora](#3-novo-objeto-consultado-na-hora) |
| "Quero filtrar a listagem por outro campo" | [4. Novo filtro numa cópia local](#4-novo-filtro-numa-cópia-local) |
| "Quero mais um campo de um objeto sincronizado" | [5. Novo campo num objeto sincronizado](#5-novo-campo-num-objeto-sincronizado) |
| "Quero alterar outro objeto (ou outro campo) no Salesforce" | [6. Novo objeto ou campo atualizável](#6-novo-objeto-ou-campo-atualizável) |
| "Quero processar algo em segundo plano" | [7. Nova fila](#7-nova-fila) |
| "Quero rodar algo todo dia às X" | [8. Novo job do Hangfire](#8-novo-job-do-hangfire) |
| "Isso não pode acontecer se..." | [9. Nova regra de negócio](#9-nova-regra-de-negócio) |
| "Quero saber quem fez essa ação" | [Ação auditada](#ação-auditada) |
| "Quero exportar outro objeto" | [10. Exportação de outro objeto](#10-exportação-de-outro-objeto) |

## 2. Novo objeto sincronizado

Exemplo: passar **Leads** para cópia local (hoje são consultados na hora). Siga a ordem: cada passo compila sobre o
anterior.

| # | Camada | Arquivo | O que fazer |
|---|---|---|---|
| 1 | Domain | `Crm/ObjetoCrm.cs` | Novo valor `Lead` |
| 2 | Domain | `Leads/DadosLead.cs` | Record com `IdCrm`, os campos, `ModificadoNoCrmEm` e `ExcluidoNoCrm` |
| 3 | Domain | `Leads/Lead.cs` | Copiar `Conta`: `Criar`, `AplicarDoCrm(dados, regravarIguais, agora)` e `Copiar` |
| 4 | Domain | `Leads/ILeadRepository.cs` | `ObterPorIdsCrmAsync`, `MarcarNaoSincronizadosComoExcluidosAsync`, `Adicionar` |
| 5 | Persistence | `Helpers/SchemaHelper.cs` | Constante `Leads = "leads"` |
| 6 | Persistence | `Configurations/LeadConfiguration.cs` | Tamanhos iguais aos do Salesforce; índices em `IdCrm` (único), `ModificadoNoCrmEm`, `SincronizadoEm`; `xmin` |
| 7 | Persistence | `Context/IntegrationHubDbContext.cs` | `DbSet<Lead> Leads` |
| 8 | Persistence | `Repositories/LeadRepository.cs`, `Queries/LeadQueries.cs` | Copiar os de Conta |
| 9 | Persistence | `Migrations/` | `dotnet ef migrations add CriarTabelaLeads ...`; revisar o SQL com `migrations script`; aplicar só no banco local |
| 10 | Application | `Ports/ICrmLeadPort.cs` | `ListarAlteradasAsync(desde, depoisDoIdCrm, limite)` |
| 11 | Application | `Abstractions/ILeadQueries.cs`, `TransferObjects/Leads/` | `ListarAsync`, `ObterAsync`, `ObterUltimaModificacaoNoCrmAsync`; `LeadDto`, `FiltroLeadsDto` |
| 12 | Application | `Commands/Leads/SincronizarLeads/` | Command (só `ExecucaoId`) + handler `[NonTransactional]`, copiado de Conta |
| 13 | Application | `Commands/Leads/GravarLeadsSincronizados/`, `ConcluirSincronizacaoDeLeads/` | Requests + handlers, copiados de Conta |
| 14 | Application | `Commands/Sincronizacoes/SincronizacaoCommands.cs` | Novo caso no `switch` |
| 15 | Application | `Queries/Leads/` | `ListarLeads`, `ObterLead` com validators (agora lendo a cópia local) |
| 16 | Connector | `ExternalModels/LeadRegistro.cs`, `Mappers/LeadMapper.cs` | JSON do Salesforce (com `SystemModstamp` e `IsDeleted`) e `ParaDados` |
| 17 | Connector | `Adapters/SalesforceLeadAdapter.cs` | Constante `Campos` e `ListarAlteradasAsync` com `SoqlHelper.FiltroAlteracao` |
| 18 | Infrastructure | `DependencyInjection.cs` | `PublishMessage<SincronizarLeadsCommand>().ToRabbitQueue("sincronizar-leads")`; no Jobs, `ListenToRabbitQueue` com `ListenWithStrictOrdering` e circuit breaker |
| 19 | Api | `Controllers/v1/LeadsController.cs` | `GET` (cópia local) e `POST sincronizacoes`, com policies e rate limit |
| 20 | Salesforce | Permission Set do usuário de integração | Leitura no objeto e nos campos usados |
| 21 | AppHost | `WireMock/mappings/salesforce-query-lead.json` | Resposta do `queryAll` com `FROM Lead` |

**Testes:** domínio (`AplicarDoCrm` nos 6 casos), handlers de sincronismo, gravação e conclusão, adapter com WireMock,
integração (sincronismo de ponta a ponta) e teste de arquitetura verde.

**Documentos:** [DOMINIO.md](DOMINIO.md) (campos e endpoints), [PADROES-API.md](PADROES-API.md),
[FILAS.md](FILAS.md) (tabela de filas), [SEGURANCA.md](SEGURANCA.md) (permissões), [ADR-0019](adr/0019-consultas-copia-local-ou-na-hora.md)
(o objeto saiu da consulta na hora).

**Na implantação:** aplicar a migration, subir Api e Jobs e rodar a primeira sincronização.

## 3. Novo objeto consultado na hora

Exemplo: consultar **Campanhas** (`Campaign`).

| # | Camada | Arquivo | O que fazer |
|---|---|---|---|
| 1 | Application | `Ports/ICrmCampanhaPort.cs` | `ListarAsync(filtros, pular, quantidade)`, `ObterAsync(idCrm)` (nulo quando não existe) |
| 2 | Application | `TransferObjects/Campanhas/CampanhaDto.cs` | Só os campos que quem chama precisa; com dado pessoal, `ToString()` só com o `IdCrm` |
| 3 | Application | `Queries/Campanhas/ListarCampanhas/`, `ObterCampanha/` | `Request` com o `AutorDto` antes dos parâmetros com valor padrão; handlers `[NonTransactional]` auditados (`Consultar`, `Sucesso` ou `Falha`, `CancellationToken.None` na gravação), como o `ListarLeadsHandler`; validators com as regras do `RuleBuilderExtensions` (`PaginaDentroDoLimiteDoCrm` e `IdCrm()`) |
| 4 | Domain e app | `ObjetoAuditoria` e `rotulos-auditoria` | O objeto novo na auditoria e o rótulo dele na tela |
| 5 | Connector | `ExternalModels/`, `Mappers/`, `Adapters/SalesforceCampanhaAdapter.cs` | `Campos` constante; filtros fixos com `SoqlHelper`; `ORDER BY ..., Id`; `LIMIT`/`OFFSET` de `int`; datas pelo `DataHoraHelper` |
| 6 | Api | `Controllers/v1/CampanhasController.cs` e `DependencyInjection.cs` | `GET` com a policy `hub.analista`, a política `salesforce` (`[EnableRateLimiting(RateLimitPolicies.Salesforce)]`), os filtros pelo `Filtro(...)` e, com dado pessoal, o `ResponseCache` com `NoStore`; o port no `AlwaysUseServiceLocationFor` do Wolverine |
| 7 | Salesforce | Permission Set | Leitura no objeto e nos campos |
| 8 | AppHost | Mapeamento do WireMock | `query` com `FROM Campaign`, com o `Sforce-Limit-Info` |

**Testes:** handler (paginação com o registro a mais, 404, registro `Sucesso` e `Falha`), adapter (SOQL gerado e
escapado, respostas montadas em código), integração (200, 400 sem chamada, 401, 403, 404, 429, 503 e a linha da
auditoria).

## 4. Novo filtro numa cópia local

1. Propriedade no `Listar<Objetos>Request` (e no `Filtro<Objetos>Dto`, se a exportação também filtrar).
2. Regra no validator (tamanho, formato).
3. Condição no método `Filtrar` do `<Objeto>Queries`; texto com `LikeHelper.ComecaCom`.
4. Índice no `Configuration` + migration, se o filtro for usado em listagens grandes.
5. Documentar a query string em [PADROES-API.md](PADROES-API.md).
6. Teste de integração com o filtro.

## 5. Novo campo num objeto sincronizado

| # | Arquivo | O que fazer |
|---|---|---|
| 1 | Salesforce | Dar ao usuário de integração **permissão de leitura no campo** antes de tudo. Sem ela, o SOQL falha com `INVALID_FIELD` e o sincronismo do objeto inteiro para |
| 2 | `Dados<Objeto>`, entidade (`Copiar` e propriedade) | Campo novo |
| 3 | `Configuration` + migration | Coluna com o tamanho do Salesforce |
| 4 | `ExternalModels/<Objeto>Registro`, `Mappers/<Objeto>Mapper.ParaDados` | Campo do JSON |
| 5 | Adapter | Campo na constante `Campos` |
| 6 | DTO de consulta e projeção `ParaDto` do `<Objeto>Queries` | Campo novo |
| 7 | Mapeamento do WireMock e testes | Campo nas respostas e nas verificações |
| 8 | [DOMINIO.md](DOMINIO.md) | Tabela de campos |

**Na implantação, nesta ordem:**
1. permissão do campo no Salesforce;
2. migration;
3. Api e Jobs;
4. **sincronização completa** do objeto (`POST /api/v1/<objeto>/sincronizacoes?completa=true`).

Sem o passo 4, só os registros alterados depois da implantação terão o campo preenchido.

**Não sincronize campo de fórmula que depende de outro objeto:** ele muda sem alterar o `SystemModstamp`.

## 6. Novo objeto ou campo atualizável

| # | Camada | Arquivo | O que fazer |
|---|---|---|---|
| 1 | Application | `TransferObjects/<Assunto>/Campos<Objeto>Dto.cs` (e, na Fase 4, `Atualizacao<Objeto>Dto.cs`) | Só os campos permitidos, todos opcionais; `ToString()` sem os valores |
| 2 | Application | `Commands/<Assunto>/Atualizar<Objeto>/` | `Request` plano (`Atualizar<Objeto>Request(IdCrm, campos..., Autor)`, com `ToString()` só com o `IdCrm` e o autor), handler auditado (`Atualizar`, o `ObjetoAuditoria`, `CancellationToken.None` no port e nas gravações, a métrica `RegistrarAtualizacaoImediata`) e validator (`IdCrm()`, pelo menos um campo, `TextoAlteravel(tamanho)`, `EmailAlteravel()`, formatos), copiados de Conta |
| 3 | Application | `Ports/ICrm<Objeto>Port.cs` | `AtualizarAsync(idCrm, campos)` → `ResultadoAtualizacaoRegistroDto` |
| 4 | Domain e app | `ObjetoAuditoria` e `rotulos-auditoria` | O objeto novo e os rótulos dos campos na tela de auditoria |
| 5 | Connector | `ExternalModels/<Objeto>Campos` e `Mappers/<Objeto>Mapper.ParaSalesforce` | Campo do hub → nome da API (`[JsonPropertyName]`), **só os preenchidos** |
| 6 | Connector | Adapter | `SalesforceClient.AtualizarAsync("<Objeto>", idCrm, campos)`, que faz o `PATCH /sobjects/...` sem `null` |
| 7 | Api | Controller e `DependencyInjection.cs` | `PATCH {idCrm}` com a policy `hub.admin` e a política `salesforce`, montando o `Request` com os textos aparados e o `Autor`; o port no `AlwaysUseServiceLocationFor` |
| 8 | Application e Api (Fase 4) | `Atualizar<Objetos>EmLote/`, formatador e controller | Lote pelas mesmas regras do `RuleBuilderExtensions`; sobrecarga do `GerarConteudo`; `POST atualizacoes-em-lote` (Collections) e `POST atualizacoes-em-massa` (Bulk) |
| 9 | Salesforce | Permission Set | **Edição** no objeto e em cada campo |
| 10 | AppHost | WireMock | `PATCH /sobjects` para o objeto (e, na Fase 4, `composite/sobjects` e Bulk) |

**Testes:** validator (vazio, `#N/A`, tamanho, formato), handler (204, 404, 422, 503 e 500, com o `Sucesso` ou a `Falha`
e a métrica), adapter (JSON só com os campos preenchidos, com os nomes da API), integração (rota, 400 sem chamada, 401,
403, 404, 422, 503 e a linha da auditoria); na Fase 4, o formatador (CSV com `LF` e JSON sem `null`) e o envio por
Collections e por Bulk.

## 7. Nova fila

1. `Commands/<Assunto>/<Acao>/<Acao>Command.cs`: `sealed record` só com IDs.
2. `<Acao>Handler`:
   - chama o Salesforce ou faz trabalho longo? `[NonTransactional]`, grava por `Request` com `InvokeAsync` e **não
     envia mensagem**;
   - senão: transação automática; pode enviar mensagens com `SendAsync`.
3. O handler é **idempotente**: confere o status no banco antes de agir e ignora mensagem repetida ou atrasada.
4. No `Infrastructure/DependencyInjection.cs`: `PublishMessage<...>().ToRabbitQueue("<acao-em-kebab>")` e, no Jobs,
   `ListenToRabbitQueue` com paralelismo e circuit breaker (se chamar o Salesforce).
5. Quem envia é um handler com transação, junto com o dado que dá origem ao trabalho (outbox).
6. Pense na recuperação: se a mensagem for para a DLQ, o que fica no banco e quem resolve? Documente em
   [FILAS.md](FILAS.md#7-quem-reprocessa-as-mensagens-com-erro).
7. Testes: handler (incluindo a repetição) e o teste de arquitetura (todo `Command` tem rota).

## 8. Novo job do Hangfire

1. Precisa mesmo de horário? Se o gatilho é um acontecimento, use uma fila.
2. `Application`: `<Acao>Request` + handler idempotente, com limite de itens por execução.
3. `Jobs/RecurringJobs/<Acao>Job.cs`: só chama o mediator; `[DisableConcurrentExecution(timeoutInSeconds)]` com espera
   **menor** que o intervalo; `[AutomaticRetry(Attempts = 0)]`.
4. `AgendaDeJobs.Registrar`: `AddOrUpdate` com ID fixo em kebab-case e cron no fuso configurado.
5. [JOBS.md](JOBS.md): tabela de jobs.
6. Testes no handler (o job não tem lógica).

## 9. Nova regra de negócio

1. `Domain/<Assunto>/Rules/<Descricao>Rule.cs`: `Code` (`<assunto>.<descricao>`), `Message` em pt-BR e `IsBroken()`.
2. `CheckRule(new ...Rule(...))` no método da entidade, antes de mudar o estado.
3. Regra que depende de outra tabela (por exemplo "já existe execução em andamento") fica no handler, com
   `ConflictException` ou `NotFoundException`.
4. Testes: a regra válida e a violada (com o `Code`).
5. [DOMINIO.md](DOMINIO.md): tabela de regras do assunto.

Regras que dependem do estado de um sistema externo (como as travas de acesso, que olham os administradores ativos no
Keycloak) ficam no domínio, sem dependência, e recebem os dados prontos; um `<Assunto>Helper` confere as que valem juntas
(`TravaAcessoHelper.ConferirRetirada`), e o handler o chama antes da ação.

### Ação auditada

Toda ação que muda dado a pedido de uma pessoa grava um `RegistroAuditoria`: hoje, a gestão de usuários e a atualização
imediata (as consultas ao Salesforce também, com a ação `Consultar`); nas Fases 3 e 4, os lotes, o sincronismo manual e
as exportações:

1. `Domain/Auditoria`: o valor novo em `AcaoAuditoria` (e em `ObjetoAuditoria`, se for outro assunto).
2. Handler `[NonTransactional]` da ação, no formato da ação auditada das
   [convenções](CONVENCOES-CODIGO.md#7-application): monta o `RegistrarAuditoriaRequest` antes, lê o alvo dentro do
   `try`, chama `bus.InvokeAsync` com `Sucesso` depois da ação e, no `catch`, com `Falha` (e `CancellationToken.None`),
   relançando a mesma exceção. A ação de usuário sem mudança sai antes, sem registro. A que chama o Salesforce usa
   `CancellationToken.None` na chamada e nas gravações, para o resultado ir para a auditoria mesmo se quem chamou
   desistir.
3. O controller passa o `Autor` (`ApiControllerBase.Autor`) no `Request`.
4. Nada de valor de campo nem senha no registro; só os nomes dos campos alterados.
5. `Request` e DTO com dado pessoal: `ToString()` sem ele.
6. Testes: handler com o registro `Sucesso` e o `Falha` de cada recusa (404, 409, 422, 503), sem registro na ação sem
   mudança; integração com a linha gravada em `registros_auditoria`.
7. A tela de auditoria do app ganha o rótulo da ação nova (`rotulos-auditoria`).

## 10. Exportação de outro objeto

1. `Filtro<Objetos>Dto` e `Exportar<Objetos>Request` + handler + validator (copiar de Conta).
2. `I<Objeto>Queries.ListarParaExportacaoAsync(filtro)` com `AsAsyncEnumerable`.
3. Novo caso no `switch` do `GerarExportacaoHandler`.
4. `POST /api/v1/<objeto>/exportacoes` com a policy `hub.analista`; o pedido vai para a auditoria.
5. Testes: geração com filtro, limite de linhas e download por outro usuário (404).

## 11. Armadilhas conhecidas

Cada linha foi conferida na documentação oficial (link na última coluna).

| Armadilha | O que acontece | Como evitar | Fonte |
|---|---|---|---|
| `DateTime.Now`, `Guid.NewGuid()` ou `Guid.CreateVersion7()` sem parâmetro | Hora fora do `TimeProvider`; teste impossível | O build falha (`BannedSymbols.txt`) | [TimeProvider](https://learn.microsoft.com/dotnet/standard/datetime/timeprovider-overview), [CreateVersion7](https://learn.microsoft.com/dotnet/api/system.guid.createversion7?view=net-10.0) |
| `DateTimeOffset` com offset diferente de zero no Npgsql | Exceção ao gravar em `timestamptz` | Sempre `relogio.GetUtcNow()` | [Npgsql date/time](https://www.npgsql.org/doc/types/datetime.html) |
| `SendAsync` dentro de handler `[NonTransactional]` | No Wolverine 6, a mensagem pode ser descartada se a gravação no outbox falhar | Enviar só em handler com transação | [Durable messaging](https://wolverinefx.net/guide/durability/) |
| `InvokeAsync` dentro de handler com transação | Segunda transação escondida | Só dentro de `[NonTransactional]` ([ADR-0030](adr/0030-salesforce-fora-da-transacao.md)) | [Best practices](https://wolverinefx.net/introduction/best-practices.html) |
| Handler que devolve valor chamado com `InvokeAsync` sem `<T>` | O valor vira mensagem em cascata | `InvokeAsync<T>` | [Message Bus](https://wolverinefx.net/guide/messaging/message-bus.html) |
| Repositório registrado por lambda ou não público | Por lambda: o Wolverine recusa gerar o handler (`InvalidServiceLocationException`, registro "opaco"). Não público: o Scrutor não registra | `public sealed` + marca `IInject*` | [Codegen e service location](https://wolverinefx.net/guide/codegen.html) |
| Executável sem `WolverineFx.RuntimeCompilation` | O host não sobe: "no IAssemblyGenerator (Roslyn) is registered" | Pacote nos executáveis (Api e Jobs) ou código pré-gerado (`codegen write` + `TypeLoadMode.Static`) | [Codegen](https://wolverinefx.net/guide/codegen.html) |
| DLQ configurada só no listener (`DeadLetterQueueing`) | A Api, que só publica, declara a fila sem `x-dead-letter-exchange`; se ela sobe antes, o Jobs recebe `PRECONDITION_FAILED - inequivalent arg` e não consome | `DeadLetterQueue` e `DeliveryLimit` na fila (`DeclareQueue`), na configuração comum | [Dead letter queues](https://wolverinefx.net/guide/messaging/transports/rabbitmq/deadletterqueues.html) |
| Fila quorum durável sem `x-delivery-limit` | O RabbitMQ 4 descarta (ou manda para a DLQ) na 21ª devolução, e cada reinício do consumidor devolve as mensagens em processamento | `DeliveryLimit = -1` na fila (o inbox durável já protege). O `DeliveryLimitForDurableQuorumQueues` do transporte só vale para quem consome | [Quorum Queues](https://www.rabbitmq.com/docs/quorum-queues) |
| DLQ `InteropFriendly` com consumidor durável | A mensagem vai para a tabela `wolverine_dead_letters`, não para a fila `<fila>-erros` | DLQ nativa (padrão) | [Dead letter queues](https://wolverinefx.net/guide/messaging/transports/rabbitmq/deadletterqueues.html) |
| `MaximumParallelMessages` em consumidor `Inline` | Paralelismo ignorado | Consumidores duráveis (`UseDurableInboxOnAllListeners`) | [RabbitMQ listening](https://wolverinefx.net/guide/messaging/transports/rabbitmq/listening.html) |
| `ListenWithStrictOrdering` em modo `Solo` | Cada processo consome a fila | `Balanced` fora do dev | [Exclusive node processing](https://wolverinefx.net/guide/messaging/exclusive-node-processing.html) |
| Fila quorum sem DLQ | Mensagem descartada após 20 reentregas | DLQ por fila (`<fila>-erros`) | [Quorum Queues](https://www.rabbitmq.com/docs/quorum-queues) |
| Chamada ao Salesforce dentro de transação | Conexão presa; progresso perdido | `[NonTransactional]` | [ADR-0030](adr/0030-salesforce-fora-da-transacao.md) |
| `AddStandardResilienceHandler` sem `DisableForUnsafeHttpMethods` | Repete `POST`/`PATCH`; alteração duplicada | Sempre desligar para métodos não seguros | [HTTP resilience](https://learn.microsoft.com/dotnet/core/resilience/http-resilience) |
| `HttpClient` tipado guardado num singleton | Conexões e DNS desatualizados | `IHttpClientFactory.CreateClient` dentro do singleton | [IHttpClientFactory](https://learn.microsoft.com/dotnet/core/extensions/httpclient-factory) |
| Token num `IDistributedCache` | Token sai da memória do processo | `HybridCacheEntryFlags.DisableDistributedCache` | [HybridCache](https://learn.microsoft.com/aspnet/core/performance/caching/hybrid?view=aspnetcore-10.0) |
| Valor do usuário concatenado no SOQL | Injeção de SOQL | `SoqlHelper.Texto`/`ComecaCom`; campos fixos | [Escape no SOQL](https://developer.salesforce.com/docs/atlas.en-us.soql_sosl.meta/soql_sosl/sforce_api_calls_soql_select_quotedstringescapes.htm) |
| Achar que `LIMIT 2000` vem numa resposta só | Página incompleta | Seguir `nextRecordsUrl` até `done: true` | [Query](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/resources_query.htm) |
| `OFFSET` acima de 2.000 | Erro `NUMBER_OUTSIDE_VALID_RANGE` | Validator com o limite de página do Salesforce (`PaginaDentroDoLimiteDoCrm`) | [OFFSET](https://developer.salesforce.com/docs/atlas.en-us.soql_sosl.meta/soql_sosl/sforce_api_calls_soql_select_offset.htm) |
| Campo sem permissão para o usuário de integração | SOQL falha com `INVALID_FIELD` | Permissão antes da implantação | [Integration User](https://help.salesforce.com/s/articleView?id=platform.integration_user.htm&type=5) |
| Campo novo sem sincronização completa | Registros antigos sem o campo | `?completa=true` depois da implantação | [Receita 5](#5-novo-campo-num-objeto-sincronizado) |
| Campo de fórmula de outro objeto | Muda sem `SystemModstamp`; cópia desatualizada | Não sincronizar | [System Fields](https://developer.salesforce.com/docs/atlas.en-us.object_reference.meta/object_reference/system_fields.htm) |
| `null` no JSON da REST | Responde 204 e apaga o campo no Salesforce (não descrito no guia da REST; confirmado no spike da Fase 0) | Mapper só escreve campos preenchidos | [Update a Record](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/dome_update_fields.htm) |
| Decidir pelo código do erro no `PATCH` de registro que não existe | O 404 vem com `NOT_FOUND` (id de outro objeto), `ENTITY_IS_DELETED` (lixeira ou apagado há pouco) ou `INVALID_CROSS_REFERENCE_KEY` (Id que nunca existiu); decidir pelo código deixa algum de fora | Decidir pelo status 404 | [CONECTORES.md](CONECTORES.md#7-atualização-imediata-um-registro) |
| `#N/A` ou fim de linha CRLF no CSV do Bulk | Apaga o campo ou quebra o job | Validator recusa `#N/A`; `NewLine = "\n"` | [Prepare CSV](https://developer.salesforce.com/docs/platform/api-asynch/guide/datafiles-prepare-csv.html) |
| Novo job do Bulk sem olhar o anterior | O mesmo lote aplicado duas vezes | Gravar o `JobIdCrm` antes do envio | [Job states](https://developer.salesforce.com/docs/platform/api-asynch/guide/bulk-api-2-job-states.html) |
| Job `Failed` sem baixar `unprocessedrecords` | Registros não aplicados somem em silêncio | Baixar e registrar como falha | [Bulk API 2.0](https://developer.salesforce.com/docs/platform/api-asynch/guide/asynch-api-intro.html) |
| `unprocessedrecords` de job `Aborted` | Responde 500 `UNKNOWN_EXCEPTION` sempre; repetir não resolve | Calcular pelos `IdsCrm` do lote menos `successfulResults` e `failedResults` | [ADR-0034](adr/0034-nao-processados-de-job-bulk-abortado.md) |
| Achar que cada processo tem a sua sessão no Salesforce | O client credentials devolve o mesmo token enquanto a sessão vale; expirar ou revogar atinge juntos todos os processos que usam o conector (hoje a Api; o Jobs a partir da Fase 3) | O 401 renova em cada processo; nunca revogar o token do hub em teste manual | [CONECTORES.md](CONECTORES.md#2-autenticação-e-cache-do-token) |
| `[DisableConcurrentExecution]` com espera longa | Execuções se acumulam; a que espera demais falha | Espera menor que o intervalo; jobs falhos não expiram | [Código do atributo](https://github.com/HangfireIO/Hangfire/blob/main/src/Hangfire.Core/DisableConcurrentExecutionAttribute.cs) |
| Rate limiter sem `RejectionStatusCode` | Responde 503 em vez de 429 | `RejectionStatusCode = 429` | [Rate limiting](https://learn.microsoft.com/aspnet/core/performance/rate-limit?view=aspnetcore-10.0) |
| `FallbackPolicy` ligada | Health checks pedem token | `AllowAnonymous()` nos health checks | [Policies](https://learn.microsoft.com/aspnet/core/security/authorization/policies?view=aspnetcore-10.0) |
| `ExecuteUpdateAsync` junto com alterações rastreadas da mesma tabela | Sobrescrita ou erro de concorrência | Passo separado, com transação própria | [DOMINIO.md](DOMINIO.md#2-sincronismo) |
| Design-time factory sem `UseSnakeCaseNamingConvention` | Migration com nomes errados | Repetir as opções do runtime | [Design-time DbContext](https://learn.microsoft.com/ef/core/cli/dbcontext-creation) |
| Fuso IANA em container sem ICU | Exceção em `FindSystemTimeZoneById` | Imagem com ICU; sem `InvariantGlobalization` | [Globalization and ICU](https://learn.microsoft.com/dotnet/core/extensions/globalization-icu) |
| Exemplo antigo do CsvHelper | Não compila na 34 | Seguir a documentação da 34 | [CsvHelper](https://joshclose.github.io/CsvHelper/writing.html) |
| `AddInjectableServices` chamado duas vezes no mesmo assembly | Registros duplicados | Uma vez por assembly | [Scrutor](https://github.com/khellang/Scrutor#scanning) |
| Mensagens do FluentValidation em inglês | Texto para o usuário em inglês | `ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("pt-BR")` | [Localization](https://docs.fluentvalidation.net/en/latest/localization.html) |
| Realm do Keycloak alterado e importado de novo | Importação pulada (o realm já existe): o login pelo e-mail, os papéis novos e a conta de serviço não existem, e a gestão de usuários dá 500 ("recusou a credencial") | Com o AppHost parado, apagar o volume do Keycloak no dev (`integrationhub.apphost-<hash>-keycloak-data`) | [Import/export](https://www.keycloak.org/server/importExport) |
| Testcontainers sem tag de imagem | Versão diferente do AppHost; o construtor sem imagem (`new PostgreSqlBuilder()`) também é obsoleto e vira erro de build | Construtor com a imagem e a tag do AppHost (`new PostgreSqlBuilder("postgres:18.6")`) | [Testcontainers](https://dotnet.testcontainers.org/modules/postgres/) |
| Chamada assíncrona em teste sem o token do xUnit | Analisador `xUnit1051` (warning, vira erro de build) | Passar `TestContext.Current.CancellationToken` | [xUnit1051](https://xunit.net/xunit.analyzers/rules/xUnit1051) |
| WireMock com `url` e parâmetro de consulta | O mapeamento não casa | `urlPath` + `queryParameters` | [Request matching](https://wiremock.org/docs/request-matching/) |
| `dotnet test` no modo VSTest com o `xunit.v3` atual | Erro "Testing with VSTest target is no longer supported by MTP on .NET 10 SDK" | `"test": { "runner": "Microsoft.Testing.Platform" }` no `global.json`; sem `xunit.runner.visualstudio` e `Microsoft.NET.Test.Sdk` | [MTP v1 para v2](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-migration-from-v1-to-v2), [dotnet test](https://learn.microsoft.com/dotnet/core/tools/dotnet-test) |
| `AddProject<T>()` ou `Aspire.AppHost.Sdk` no Aspire 17 | Aviso de obsoleto, que vira erro com `TreatWarningsAsErrors` | `AddDotnetProject(nome, caminho)` e AppHost `Microsoft.NET.Sdk` | [Migrar para AddDotnetProject](https://aspire.dev/integrations/dotnet/migrate-dotnet-project-resource/) |
| AppHost sem `Properties/launchSettings.json` | Roda fora de `Development`; os User Secrets não são lidos e os parâmetros ficam `ValueMissing` | Manter o `launchSettings.json` do AppHost com `DOTNET_ENVIRONMENT=Development` | [User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets?view=aspnetcore-10.0) |
| Volume do RabbitMQ (ou outro recurso com senha gerada) criado com outra senha | Recurso `Unhealthy` com credencial inválida | A senha gerada fica guardada (`aspire secret list`); se o volume é anterior a ela, apagar o volume no dev | [Volumes](https://aspire.dev/fundamentals/persist-data-volumes/) |
| `http://localhost:8080` no Keycloak do Aspire | Conexão cortada: com o certificado de desenvolvimento, o Aspire sobe o Keycloak em HTTPS | `https://localhost:8080` | [Código da integração (v17.0.0)](https://github.com/microsoft/aspire/blob/v17.0.0/src/Aspire.Hosting.Keycloak/KeycloakResourceBuilderExtensions.cs) |
| `clientScopes` no arquivo do realm | O Keycloak não cria os escopos padrão; o token sai sem `sub` ou `realm_access` se faltarem | Declarar no arquivo os escopos usados (`basic`, `roles`, `profile`) | [RealmManager (Keycloak 26.8.2)](https://github.com/keycloak/keycloak/blob/26.8.2/services/src/main/java/org/keycloak/services/managers/RealmManager.java) |
| Handler cujo `Handle` devolve tipo primitivo (`int`, `string`, `bool`) | O Wolverine 6.67 não descobre o método, sem erro na subida, e o `InvokeAsync<T>` falha por falta de handler | Devolver um DTO (`record`) ou nada; handler que devolve `Guid` precisa de teste com `InvokeAsync<Guid>` | Testes de integração da Fase 1 |
| Exceção tratada por um `IExceptionHandler` | No .NET 10 o middleware não registra mais no log a exceção que o handler tratou; o erro 500 some do log | O `ProblemDetailsExceptionHandler` registra os 500 (Error) e os 503 (Warning) | [Breaking change do .NET 10](https://learn.microsoft.com/dotnet/core/compatibility/aspnet-core/10/exception-handler-diagnostics-suppressed) |
| `UseForwardedHeaders` com `KnownProxies` e `KnownIPNetworks` vazios | O middleware aceita os cabeçalhos de qualquer origem: o cliente forja IP e esquema | Sem rede em `Seguranca:ProxyConfiavel:Redes`, `ForwardedHeaders.None` | [Proxy e load balancer](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0) |
| `WolverineFx.RuntimeCompilation` 6.67 com Roslyn mais novo no mesmo projeto | Erro NU1608: o pacote fixa o Roslyn 5.0.0 com versão exata | `Microsoft.CodeAnalysis` e `Microsoft.CodeAnalysis.Scripting` 5.12.0 só nos projetos de teste que precisam (arquitetura e integração) | Build da Fase 1 |
| Controller sem `[ApiVersion]` com versionamento só pelo caminho | Vira 1.0 implícito e a rota sem versão no caminho responde 404 | `[ApiVersion]` em todo controller de `Controllers/v<n>` (o `ControllersTests` confere); rota fora da API versionada (health checks, Swagger) é endpoint mapeado no `DependencyInjection.cs`, não controller | [Asp.Versioning](https://github.com/dotnet/aspnet-api-versioning/wiki) |
| `[Produces("application/json")]` no controller base | Troca o `application/problem+json` dos ProblemDetails gerados pelo MVC | Não declarar `Produces` na base; os erros ficam em `ProducesResponseType<ProblemDetails>(..., "application/problem+json")` | Testes da Fase 1 |
| `[EnableRateLimiting("por-usuario")]` | Exceção: `por-usuario` é o limitador global, não uma política com nome | Só uma política com nome (a `salesforce`, das rotas que chamam o Salesforce) vai por atributo | [Rate limiting](https://learn.microsoft.com/aspnet/core/performance/rate-limit?view=aspnetcore-10.0) |
| `UseOtlpExporter()` sem `OTEL_EXPORTER_OTLP_ENDPOINT` | Envia para `localhost:4317`; cada parada do host espera as novas tentativas (uns 9 s) | O Aspire preenche a variável; nos testes, apontar para um coletor simulado | [OTLP exporter](https://opentelemetry.io/docs/languages/dotnet/exporters/) |
| `RequireHttpsMetadata` ligado com `Authority` em HTTP | Exceção ao montar as opções do JwtBearer (fora do `Development`) | Nos testes, desligar com `Configure`, que roda antes do `PostConfigure` | Testes da Fase 1 |
| Esperar 404 em rota que não existe, sem token | A `FallbackPolicy` responde 401 antes do roteamento chegar ao 404 (inclusive `/swagger` da Api em `Production`) | Testar o 404 com token | [Policies](https://learn.microsoft.com/aspnet/core/security/authorization/policies?view=aspnetcore-10.0) |
| EF Core com `Microsoft.*` em `Information` | O SQL de cada health check vai para o log a cada `/health` e `GET /api/v1/status` | `Microsoft.*` e `System.*` em `Warning` no `appsettings.json` | [Logging](https://learn.microsoft.com/aspnet/core/fundamentals/logging/?view=aspnetcore-10.0) |
| Mapper `realm roles` do Keycloak só no access token | O Bff, que lê os papéis do id token, não vê o `hub.admin`, e o app mostra "Acesso negado" | `id.token.claim: true` no mapper do escopo `roles` do realm | [Keycloak: protocol mappers](https://www.keycloak.org/docs/latest/server_admin/index.html#_protocol-mappers) |
| YARP com logs em `Information` | O caminho de cada chamada repassada, com a query, vai para o log | Categoria `Yarp` em `Warning` no `DependencyInjection.cs` do Bff | [YARP: direct forwarding](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/direct-forwarding?view=aspnetcore-10.0) |
| Chamada do app ou da tela do Swagger sem sessão ou sem papel no Bff | O cookie redireciona para o login ou para a `/acesso-negado`, e quem chamou recebe HTML no lugar do erro | Policies só com o esquema de cookie (`HubAdminApi` no repasse e no JSON do Swagger, `SessaoApi` no `/bff/sessao`) e eventos do cookie que devolvem 401 e 403 nos endpoints com essas policies | [Cookie authentication](https://learn.microsoft.com/aspnet/core/security/authentication/cookie?view=aspnetcore-10.0) |
| Cache longo só para nome de arquivo com hash em maiúsculas (`main-OYNI6G5M.js`) | Os chunks lazy do Angular levam hash base64url, com letras misturadas, `-` e `_` (`chunk-CaprhUjt.js`, `chunk-Ca_rhUjt.js`), e ficam sem cache longo | Oito letras, dígitos, `_` ou `-` antes da extensão, com ao menos um que não seja minúscula; um nome comum todo em minúsculas (`x-outlined.woff2`) continua sem cache longo. O cache é `private`: com `public`, um cache compartilhado entregaria o arquivo sem sessão | Testes do Bff (`SpaEndpointsTests`) |
| `MapFallbackToFile` sem padrão (usa `{*path:nonfile}`) | Rota do app com ponto no último trecho (`/usuarios/joao.silva`) responde 404 vazio, sem o app | Padrão com a restrição `rotaapp` (`RotaAppConstraint`), que só deixa de fora as extensões dos arquivos do build: arquivo que não existe continua com 404 | [MapFallbackToFile](https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.builder.staticfilesendpointroutebuilderextensions.mapfallbacktofile?view=aspnetcore-10.0) |
| `/bff/...` sem endpoint no Bff | Cai no fallback do app: sem sessão vai ao login (302) em vez de 401; com sessão recebe o `index.html` | `/bff/{**resto}` com a policy `SessaoApi`, respondendo 404 | Testes do Bff (`SpaEndpointsTests`) |
| Desafio do OIDC numa rota aberta sem sessão | O handler guarda o caminho pedido como destino depois do login; `//site-externo/x` leva o navegador a outro site | `OnRedirectToIdentityProvider` troca por `/rest` o destino que não passa no `RedirectHttpResult.IsLocalUrl` | [Prevent open redirect attacks](https://learn.microsoft.com/aspnet/core/security/preventing-open-redirects?view=aspnetcore-10.0) |
| Logout do app por `fetch`, com o Bff devolvendo a URL do end_session | A URL leva o `id_token_hint`, e o id token passa pelo JavaScript | Formulário (navegação do navegador) com o token antiforgery de `/bff/sessao`; o Bff redireciona ao Keycloak | [Prevent CSRF attacks](https://learn.microsoft.com/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0) |
| `FaultType.EMPTY_RESPONSE` do WireMock.Net para simular um serviço sem resposta | Ele devolve o status configurado com o corpo vazio, sem derrubar a conexão | Segurar a resposta com `WithDelay` por mais tempo do que o cliente espera (no Bff, o `BackchannelTimeout` do OIDC, encurtado no teste) | Testes do Bff (`CookieOidcRefresherTests`) |
| `AddDbContext` com as opções `Scoped` (o padrão) e a transação automática do Wolverine | O Wolverine recusa gerar o handler que depende do `DbContext` (`InvalidServiceLocationException`) | `AddDbContext` com o `optionsLifetime` em `ServiceLifetime.Singleton` no `AddPersistence` | [Wolverine e EF Core](https://wolverinefx.net/guide/durability/efcore/) |
| Handler que depende, por um port, de um `HttpClient` tipado (`KeycloakAdminClient`, `SalesforceClient`) | O Wolverine 6 não monta o código do handler: o `HttpClient` tipado vem de uma fábrica opaca | `opts.CodeGeneration.AlwaysUseServiceLocationFor<IUsuarioPort>()` e o mesmo para cada `ICrm*Port`, na Api: o port vem do contêiner | [Codegen e service location](https://wolverinefx.net/guide/codegen.html) |
| Record com nome, e-mail ou senha numa mensagem do Wolverine | Quando o handler falha, o Wolverine escreve a mensagem no log de erro com o `ToString()` gerado, com todos os campos | `ToString()` sobrescrito sem dado pessoal em todo `Request` e DTO que leva esses dados; o teste com o `ColetorLogs` confere | Testes de integração da gestão de usuários |
| Usuário importado com login curto num realm com `registrationEmailAsUsername` | Qualquer `PUT` no usuário (editar, desativar, reativar) troca o login curto pelo e-mail, e o login curto deixa de valer | Usuários do realm com o e-mail como login (`admin.teste@integrationhub.local`) | [Keycloak: Server Administration Guide](https://www.keycloak.org/docs/latest/server_admin/index.html) |
| Token da conta de serviço sem o escopo `kc-admin-api` | A Admin API do Keycloak 26.8 responde 401 a qualquer token sem a audiência dela, mesmo com os papéis certos; vincular o escopo pelo arquivo do realm não resolve na importação (`invalid_scope`) | Pedir `scope=kc-admin-api` e declarar no realm o client scope `kc-admin-api` com o mapper `oidc-admin-api-audience-mapper` | [AdminRoot (Keycloak 26.8.2)](https://github.com/keycloak/keycloak/blob/26.8.2/services/src/main/java/org/keycloak/services/resources/admin/AdminRoot.java) |
| `CreatedAtAction` com `version = "1.0"` nos valores da rota | O `Location` sai `/api/v1.0/...` | Não passar a versão: o valor da rota atual completa o `v1` | Testes de integração da gestão de usuários |
| Exceção que escapa de um `BackgroundService` | No .NET, o host para (a Api cairia na subida com o Keycloak fora) | `try/catch` no `ExecuteAsync`, com `Warning` só com o tipo da exceção, e novas tentativas pelo Polly | [Worker services](https://learn.microsoft.com/dotnet/core/extensions/workers) |
| Vários hosts de teste da Api no mesmo banco, com a persistência do Wolverine | Os hosts em paralelo criam o schema `wolverine` ao mesmo tempo ("already exists"); dezenas de hosts esgotam as 100 conexões do PostgreSQL | Um banco por host (`CriarBancoAsync`) e `ConnectionIdleLifetime` curto nos testes | Testes de integração da gestão de usuários |
| `dotnet-ef` numa versão diferente do EF Core do projeto | Aviso de ferramentas mais antigas que o runtime, ou falha ao gerar a migration | `dotnet tool update --global dotnet-ef --version <versão do EF Core>` | [EF Core tools](https://learn.microsoft.com/ef/core/cli/dotnet) |
| Data do Salesforce lida direto pelo System.Text.Json | O `CreatedDate` vem como `2026-12-09T16:21:33.000+0000`, com o offset sem dois-pontos: a leitura dá `JsonException`, e a consulta inteira responde 500 | Guardar a data como texto no modelo externo e converter no mapper pelo `DataHoraHelper` (`ParseExact` com `yyyy-MM-dd'T'HH:mm:ss.fffzzz`, em UTC) | [CONECTORES.md](CONECTORES.md#15-pontos-validados-na-fase-2) |
| Mensagem do Salesforce dentro da exceção | A recusa do `PATCH` repete o valor enviado (`Email: invalid email address: ...`), e a recusa de uma consulta traz o SOQL; a exceção iria para o log de erro do Wolverine | `RejeitadoPeloCrmException` com mensagem fixa e os erros só no `detail` do 422; da recusa de uma consulta, só o código do erro | [CONECTORES.md](CONECTORES.md#7-atualização-imediata-um-registro) |
| Achar que o 404, o 409 e o 422 não vão para o log | O Wolverine registra em `Error` toda falha de um handler chamado pelo mediator ("Invocation of <mensagem> failed!"), com a exceção e o `ToString()` da mensagem | Exceção com mensagem fixa, sem corpo, SOQL ou valor enviado, e `ToString()` sobrescrito sem dado pessoal; o teste com o `ColetorLogs` confere | Testes de integração da gestão de usuários e do conector |
| Número entre aspas no corpo (`"valor": "10"`) | O ASP.NET Core lê o JSON com as opções web, que aceitam número entre aspas, e o valor passa pela validação | `NumberHandling = JsonNumberHandling.Strict` no `ConfigurarJson` da Api: o texto dá 400 | [Quoted numbers](https://learn.microsoft.com/dotnet/core/compatibility/serialization/5.0/jsonserializer-allows-reading-numbers-as-strings) |
| Limite `salesforce` em testes com várias chamadas do mesmo usuário | O limitador roda antes do handler: o 400 da validação também gasta a vez, e o teste recebe 429 | Um usuário (`sub`) por rota nos testes em que o limite importa | Testes de integração do conector |
| `[Range(typeof(TimeSpan), "...", "...")]` validado por vários hosts no mesmo processo (testes) | O atributo converte os limites na primeira validação sem trava, e a instância dele é a mesma no processo inteiro: hosts subindo em paralelo falham de vez em quando com `InvalidCastException` ao validar as options | Na aplicação, `ValidateOnStart` valida uma vez na subida; nos projetos de teste com vários hosts, a fixture do assembly `RangeAttributesFixture` converte os limites antes de qualquer host | [dotnet/runtime#110917](https://github.com/dotnet/runtime/issues/110917) |

## 12. Checklist de revisão

Antes de abrir o PR (e na revisão de quem aprova):

- [ ] Segue a receita do tipo de mudança, sem passos pulados.
- [ ] Nomes no padrão (`Command` para fila, `Request` para mediator), um tipo por arquivo, pastas certas.
- [ ] Handler que chama um sistema externo (Salesforce, Keycloak) ou faz trabalho longo tem `[NonTransactional]` e não
      envia mensagem.
- [ ] Ação que muda dado a pedido de uma pessoa grava a auditoria pelo `RegistrarAuditoriaRequest` (`Sucesso` e
      `Falha`).
- [ ] Toda chamada ao Salesforce tem custo de API pensado (e documentado se for nova).
- [ ] SOQL com campos fixos e valores escapados.
- [ ] Toda operação pode ser repetida sem efeito duplicado (mensagem, job, chamada ao Salesforce).
- [ ] Nada de `DateTime.Now`, `Guid.NewGuid()` ou `Guid.CreateVersion7()` sem parâmetro (o build garante).
- [ ] Tabela nova no `SchemaHelper`, mapeamento em `Configurations/`, migration gerada e revisada, nunca aplicada fora
      do ambiente local.
- [ ] Dados pessoais fora dos logs; nada de SOQL, CSV ou corpo de resposta no log; `Request` e DTO com dado pessoal
      ou senha com `ToString()` sem eles.
- [ ] Resposta com dado pessoal ou segredo com `Cache-Control: no-store`.
- [ ] Endpoint novo com a policy de um dos dois papéis, `[EndpointSummary]`, `ProducesResponseType` e o limite próprio
      se gasta cota do Salesforce.
- [ ] Toda rota nova ou alterada (Api, Bff ou tela do app) declara a policy do papel que exige (nunca só a
      `FallbackPolicy`), o papel está no realm e na tabela de papéis e rotas do [SEGURANCA.md](SEGURANCA.md#1-keycloak),
      e há teste de 401 e 403.
- [ ] Testes de unidade das regras, handlers e adapters; integração quando muda endpoint, banco, fila ou job.
- [ ] `dotnet build` sem warnings e `dotnet test` verde (incluindo `IntegrationHub.ArchitectureTests`).
- [ ] Mudança no front-end: `npm --prefix src/IntegrationHub.Web run build`, `run lint -- --max-warnings 0`, `run knip`
      e `test -- --watch=false` verdes, sem warnings, e o código segue a seção do Angular das
      [convenções](CONVENCOES-CODIGO.md#14-front-end-angular).
- [ ] Documentação e ADR atualizados; termo novo no glossário.
