# Arquitetura

## 1. Objetivo

O IntegrationHub é o ponto de integração com o **Salesforce**:

- **consulta** dados do Salesforce, a partir de uma cópia local ou na hora;
- **sincroniza** contas, contatos e oportunidades numa cópia local, trazendo só o que mudou (ou tudo, na sincronização
  completa);
- **atualiza** registros no Salesforce: um registro na hora pela API REST, ou em lote, com um endpoint por via
  (sObject Collections até 2.000 registros, Bulk API 2.0 até 10.000), com o resultado de cada registro;
- **exporta** a cópia local em CSV, em segundo plano;
- **gerencia os usuários** do hub no Keycloak (perfil, acesso e senha), com a auditoria de quem fez o quê ([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)).

O Salesforce fica atrás de **ports** (arquitetura hexagonal): o núcleo não sabe que é o Salesforce. **Sem eventos**:
todo trabalho assíncrono é um comando numa fila com nome próprio ([ADR-0005](adr/0005-sem-eventos-somente-comandos.md)).

## 2. Visão geral

```
 Bff (repasse do app Angular) / outros sistemas
        │ HTTPS
        ▼
┌────────────────── IntegrationHub.Api (:5000) ───────────────────┐  REST (consultas na hora,  ┌────────────┐
│ Controllers v1 · Swagger por ambiente · /alive · /health        │──────────────────────────►│            │
│ JWT Keycloak · rate limit · CORS · ProblemDetails               │  atualização imediata)     │            │
│ Mediator (InvokeAsync): consultas, atualização imediata,        │                            │ Salesforce │
│   pedidos de sincronismo, lote e exportação                     │                            │            │
│ SendAsync ──► outbox ──► RabbitMQ                               │                            │            │
└──────────────────────────────────┬──────────────────────────────┘                            │            │
                                   │ filas de comando                                           │            │
                                   ▼                                                            │            │
┌──────────────────────────── IntegrationHub.Jobs ───────────────────────────────┐ queryAll    │            │
│ sincronizar-contas / -contatos / -oportunidades ───────────────────────────────────────────►│            │
│ enviar-atualizacao-em-lote ─────────────────────────────── Collections ou Bulk API 2.0 ────►│            │
│ gerar-exportacao (só banco)                                                    │            └────────────┘
│ Hangfire: SincronizarCrmJob (15 min) · AcompanharAtualizacoesEmLoteJob (1 min) │
│           ExpirarExportacoesJob (1 h)                                          │
└──────────────────────────────────┬─────────────────────────────────────────────┘
                                   ▼
        PostgreSQL "integrationhub": schema integrationhub (auditoria; cópias locais, execuções, lotes, exportações)
                                     schema wolverine (outbox, inbox)
                                     schema hangfire (jobs)
```

A Api também fala com o Keycloak: valida o token de quem chama (JWT) e, na gestão de usuários, chama a Admin API com a
conta de serviço, pelo projeto `IntegrationHub.Identity`. Hoje rodam a Api (status, usuários, auditoria e, pelo
conector do Salesforce, as consultas na hora e a atualização imediata), o Bff e o app; as filas, os jobs, as cópias locais
e os lotes chegam nas Fases 3 e 4, como no desenho.

| Processo | Faz | Não faz |
|---|---|---|
| `IntegrationHub.Api` | HTTP, Swagger (tela anônima no `Development`; em `Production`, só o JSON, com `hub.admin`), health checks, status, gestão de usuários pela Admin API do Keycloak (só ela tem a conta de serviço), auditoria, primeiro administrador na subida, consultas (locais e na hora), atualização imediata, pedidos de sincronismo, lote e exportação | Consumir filas, executar jobs |
| `IntegrationHub.Jobs` | Consome as filas, executa os jobs, sincroniza, envia lotes ao Salesforce e gera exportações | Atender HTTP |
| `IntegrationHub.Bff` ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md), [ADR-0040](adr/0040-front-end-angular-com-bff.md)) | Host do front-end, sem telas: login pelo Keycloak, sessão em cookie, entrega do app Angular, repasse de `/api/...` para a Api com o token do usuário (o token nunca vai para o navegador), tela do Swagger em `Development` e `Production`, só para `hub.admin`, e, na Fase 4, o painel do Hangfire | Regras de negócio, filas, jobs e telas |
| `IntegrationHub.Web` ([ADR-0040](adr/0040-front-end-angular-com-bff.md)) | App Angular, entregue pelo Bff e fora da `.slnx`: página `/rest` (status que se atualiza sozinho), usuários, auditoria, menu, tema e páginas de aviso; fala só com o Bff | Chamar a Api direto ou guardar token |

- **Sem gateway:** segurança, rate limit e CORS ficam na Api ([ADR-0016](adr/0016-sem-gateway.md)).
- **Token do Salesforce** em cache em cada processo ([ADR-0029](adr/0029-cache-do-token-do-salesforce.md)); o da conta de
  serviço do Keycloak, só na memória da Api.

## 3. Quem dispara o quê

| Gatilho | Como | Exemplo |
|---|---|---|
| Consulta de objeto sincronizado | Controller → mediator → tabela local | `GET /api/v1/contas?nome=Acme` |
| Consulta de objeto não sincronizado | Controller → mediator → Salesforce na hora | `GET /api/v1/leads/{idCrm}` |
| Atualização de um registro | Controller → mediator → Salesforce na hora (REST) | `PATCH /api/v1/contatos/{idCrm}` |
| Pedido de sincronismo | Controller → mediator → cria a execução → `SendAsync` → fila | `POST /api/v1/contas/sincronizacoes?completa=false` |
| Pedido de atualização em lote | Controller → mediator → grava o lote com a via do endpoint → `SendAsync` → fila | `POST /api/v1/contatos/atualizacoes-em-lote` (Collections) ou `/atualizacoes-em-massa` (Bulk) |
| Pedido de exportação | Controller → mediator → grava a exportação → `SendAsync` → fila | `POST /api/v1/contas/exportacoes?setor=Energy` |
| Ação na gestão de usuários | Controller → mediator → handler `[NonTransactional]` → Admin API do Keycloak; o registro de auditoria por `RegistrarAuditoriaRequest`, com transação própria | `POST /api/v1/usuarios/{id}/desativacoes` |
| Subida da Api | `AdministradorInicialHostedService` → mediator → Admin API do Keycloak | Cria o primeiro administrador quando o realm não tem `hub.admin` ativo |
| Horário | Job do Hangfire → mediator | Sincronismo a cada 15 min; acompanhamento dos lotes a cada 1 min; expiração das exportações a cada hora |

## 4. O hexágono

| Parte | Onde fica | Exemplos |
|---|---|---|
| Adapters de entrada | `Api` (controllers e o serviço da subida) e `Jobs` (jobs do Hangfire, consumidores das filas) | `UsuariosController`, `AdministradorInicialHostedService`; `ContasController`, `SincronizarCrmJob` |
| Ports de entrada | `Request` e `Command` do `Application` | `DesativarUsuarioRequest`, `ListarRegistrosAuditoriaRequest`; `ListarContasRequest`, `SincronizarContasCommand` |
| Núcleo | `SharedKernel` (base do domínio), `Domain` e handlers do `Application` | `RegistroAuditoria`, `TravaAcessoHelper`; `Conta`, `ExecucaoSincronizacao`, `AtualizacaoEmLote`, `Exportacao` |
| Ports de saída | `Application/Ports`, `Application/Abstractions` e repositórios no `Domain` | `IUsuarioPort`, `IRegistroAuditoriaQueries`, `IRegistroAuditoriaRepository`; `ICrmContaPort`, `ICrmAtualizacaoEmLotePort`, `IGeradorCsv`, `IContaQueries`, `IContaRepository` |
| Adapters de saída | `Persistence`, `Infrastructure`, `Identity` e `Connectors.Salesforce` | `IntegrationHubDbContext`, `RegistroAuditoriaRepository`, a configuração do Wolverine, `KeycloakUsuarioAdapter`; `GeradorCsv`, `SalesforceContaAdapter` |

Os exemplos depois do ponto e vírgula chegam nas Fases 3 e 4, menos os do Salesforce que já existem (`ICrmLeadPort`,
`ICrmContaPort` e `SalesforceContaAdapter` com a atualização imediata).

**Regra de ouro:** o núcleo nunca conhece o Salesforce nem o Keycloak. Os ports falam a língua do hub (`DadosConta`,
`CamposContatoDto`, `PerfilUsuario`); o conector traduz para SOQL, JSON e CSV do Salesforce, e o `Identity`, para os
papéis e as chamadas da Admin API do Keycloak.

## 5. Projetos e dependências

```
Api ─────┬──► Application ──► Domain ──► SharedKernel
Jobs ────┤        ▲
         ├──► Persistence ──┘
         ├──► Infrastructure   (Wolverine; depois, RabbitMQ, armazenamento do Hangfire e gerador de CSV)
         └──► Connectors.Salesforce ──► Application
Api ─────────► Identity ──► Application   (Admin API do Keycloak; só a Api)
```

O `Bff` e o app Angular (`Web`) ficam fora do diagrama: o Bff não referencia nenhum projeto e fala com a Api só por
HTTP, e o app fala só com o Bff ([ADR-0040](adr/0040-front-end-angular-com-bff.md)).

O `SharedKernel` guarda os tipos-base sem dependência (`Entity`, `IBusinessRule` e as exceções de domínio); o que é
compartilhado e precisa de pacote fica no `Application/Common`
([ADR-0036](adr/0036-sharedkernel-e-organizacao-de-pastas.md)). Detalhes em [ESTRUTURA-SOLUCAO.md](ESTRUTURA-SOLUCAO.md).

## 6. Fluxos

### Gestão de usuários (hoje)

`POST /api/v1/usuarios/{id}/desativacoes` (policy `hub.admin`; o app chega pelo repasse do Bff):
1. o controller monta o `DesativarUsuarioRequest` com o autor (o `sub` e o nome do token) e chama o mediator;
2. o `DesativarUsuarioHandler`, `[NonTransactional]`, lê o alvo e os administradores ativos pelo `IUsuarioPort`, confere
   as travas (`TravaAcessoHelper`) e desativa o usuário no Keycloak, encerrando as sessões dele;
3. depois da ação, `bus.InvokeAsync(RegistrarAuditoriaRequest)` grava o registro `Sucesso` na sua própria transação; se
   algo falha (404, 422, 503), o `catch` grava o registro `Falha` e relança a mesma exceção, que vira ProblemDetails;
4. resposta 204. Já desativado: 204 sem mudar nada e sem registro.

O token da conta de serviço fica em cache na memória da Api; o 401 da Admin API descarta o token e repete uma vez. O
Keycloak fora vira 503 `usuarios.keycloak_indisponivel` ([PADROES-API.md](PADROES-API.md#endpoints-da-v1)).

### Consulta local (objeto sincronizado)

`GET /api/v1/contas?nome=Acme&pagina=1&tamanhoPagina=50`:
1. mediator → `ListarContasHandler` → `IContaQueries`, com `AsNoTracking` na tabela `contas`;
2. só registros não excluídos no Salesforce;
3. resposta paginada com `temProximaPagina`.

Nenhuma chamada ao Salesforce.

### Consulta na hora (objeto não sincronizado)

`GET /api/v1/leads/{idCrm}` → `ObterLeadHandler` `[NonTransactional]` → `ICrmLeadPort` → SOQL `WHERE Id = '...'`. Se o
Salesforce estiver indisponível, a resposta é 503.

### Atualização imediata

`PATCH /api/v1/contatos/{idCrm}` → `AtualizarContatoHandler` `[NonTransactional]` → `ICrmContatoPort.AtualizarAsync` →
REST `PATCH /sobjects/Contact/{id}` → 204, 404, 422 (recusa do Salesforce) ou 503. A cópia local muda no próximo
sincronismo.

### Sincronismo

```
POST /api/v1/contas/sincronizacoes[?completa=true]  (ou SincronizarCrmJob a cada 15 min, sempre incremental)
  └ IniciarSincronizacaoHandler: execução de Conta em andamento e progredindo? → 409 (o agendado pula)
                                 senão: cria ExecucaoSincronizacao + SendAsync(SincronizarContasCommand)   ← mesmo commit
fila sincronizar-contas (Jobs, uma mensagem por vez no cluster) ─► SincronizarContasHandler [NonTransactional]
  incremental: desde = maior SystemModstamp em "contas" − 5 min · completa: desde = nenhum
  repete até vir uma página incompleta:
     página = queryAll "SELECT ... FROM Account WHERE <depois da posição> ORDER BY SystemModstamp, Id LIMIT 2000"
     bus.InvokeAsync(GravarContasSincronizadasRequest(página))   ← transação própria por página
         nova → insere · mais nova → atualiza · igual → ignora (regrava na completa) · IsDeleted → marca excluída
     posição = (SystemModstamp, Id) do último registro
  bus.InvokeAsync(ConcluirSincronizacaoDeContasRequest)   ← transação própria
     completa: marca como excluídas as contas que não vieram; execução Concluida com os totais
```

### Atualização em lote

```
POST /api/v1/contatos/atualizacoes-em-lote   (via Collections, até 2.000)
POST /api/v1/contatos/atualizacoes-em-massa  (via Bulk, até 10.000)
  └ valida o limite da via, gera o conteúdo, grava a AtualizacaoEmLote (Recebida, com a via)
    + SendAsync(EnviarAtualizacaoEmLoteCommand) → 202 + Location
fila enviar-atualizacao-em-lote (Jobs) ─► EnviarAtualizacaoEmLoteHandler [NonTransactional]
  Collections: grupos de 200 → resultado por registro → Concluida · ConcluidaComFalhas
  Bulk: cria o job → grava o JobIdCrm → envia o CSV → fecha o job → EnviadaAoCrm
AcompanharAtualizacoesEmLoteJob (Hangfire, a cada 1 min)
  lote Bulk EnviadaAoCrm: job terminou → baixa falhas (e não processados, se falhou) → finaliza o lote
  lote Recebida há mais de 1 h (mensagem foi para a DLQ): resolve sem aplicar o mesmo job duas vezes
```

### Exportação

```
POST /api/v1/contas/exportacoes?setor=Energy
  └ grava a Exportacao (Solicitada, com os filtros) + SendAsync(GerarExportacaoCommand) → 202 + Location
fila gerar-exportacao (Jobs) ─► GerarExportacaoHandler [NonTransactional]
  lê a cópia local em fluxo → CSV → bus.InvokeAsync(FinalizarExportacaoRequest) → Concluida (arquivo no banco por 24 h)
GET /api/v1/exportacoes/{id}/arquivo → download, só para quem pediu
ExpirarExportacoesJob (Hangfire, a cada hora) → apaga os arquivos vencidos
```

Regras em [DOMINIO.md](DOMINIO.md); Salesforce em [CONECTORES.md](CONECTORES.md); filas em [FILAS.md](FILAS.md); jobs em
[JOBS.md](JOBS.md).

## 7. Padrão para chamadas ao Salesforce e trabalho longo

**Nenhuma chamada ao Salesforce acontece dentro de uma transação de banco**
([ADR-0030](adr/0030-salesforce-fora-da-transacao.md)). A gestão de usuários segue o mesmo padrão com o Keycloak: os
handlers são `[NonTransactional]`, e a auditoria é gravada por um `Request` com transação própria.
- O handler que chama o Salesforce (ou faz trabalho longo, como gerar uma exportação) é `[NonTransactional]`.
- Ele grava cada resultado chamando um `Request` de gravação pelo mediator (`bus.InvokeAsync`), que roda na sua própria
  transação curta.
- Ele **não envia mensagens** para filas; quem envia é sempre um handler com transação.

Com isso:
- a conexão do PostgreSQL não fica presa enquanto o Salesforce responde;
- cada página ou resultado fica salvo, e uma falha no meio recomeça de onde parou;
- o código fica linear e fácil de seguir.

## 8. Temas transversais

| Tema | Padrão |
|---|---|
| Transação | Automática do Wolverine nos handlers que gravam ([ADR-0007](adr/0007-transacao-e-outbox-do-wolverine.md)), em uso desde a gestão de usuários, sem o RabbitMQ ([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)) |
| Auditoria | Tabela única `registros_auditoria`, gravada por `RegistrarAuditoriaRequest` depois de cada ação (sucesso ou falha); tela só para `hub.admin` |
| Observabilidade | OpenTelemetry → Grafana, Loki, Tempo e Prometheus, incluindo o uso da API do Salesforce ([OBSERVABILIDADE.md](OBSERVABILIDADE.md)) |
| Correlação | `traceparent` pelo HTTP, pelas mensagens e pelos jobs; `traceId` no ProblemDetails |
| Relógio e IDs | `TimeProvider` único; Guid v7 |
| Configuração | `appsettings` + Aspire; options validadas na subida |
| Segredos | User Secrets no dev, cofre de segredos em produção |
| Resiliência | Resiliência padrão do `HttpClient` no `Identity` e no conector, retry e DLQ do Wolverine, circuit breaker nas filas que chamam o Salesforce |
| Concorrência | Uma sincronização por objeto de cada vez; otimista com `xmin` nas entidades |

## 9. Fora do escopo da v1

- Outros sistemas externos além do Salesforce (o hexágono já permite acrescentar).
- Webhooks e Change Data Capture (o sincronismo é por consulta incremental).
- Bulk API 2.0 Query para carga inicial muito grande (a v1 usa a consulta REST paginada).
- Criar registros (`insert`/`upsert`) e limpar campos nas atualizações.
- Exportação de objetos sem cópia local (leads, casos, produtos) e arquivos acima de 200 mil linhas.
- Eventos, gateway e multi-tenancy.

## 10. Como evoluir

| Necessidade | Caminho |
|---|---|
| Sincronizar outro objeto (por exemplo Leads) | Receita em [GUIA-DE-IMPLEMENTACAO.md](GUIA-DE-IMPLEMENTACAO.md) |
| Atualizar outro objeto | `Campos<Objeto>Dto`, mapper, `AtualizarAsync` no port e endpoints |
| Carga inicial muito grande | Bulk API 2.0 Query no conector, mantendo o mesmo port |
| Dados quase em tempo real | Change Data Capture (Pub/Sub API) alimentando os mesmos handlers de gravação |
| Exportações grandes | Arquivo em armazenamento de objetos (S3, Azure Blob) atrás de um port |
| Outro CRM | Novo projeto de conector implementando os mesmos ports |

## 11. Referências

- Arquitetura hexagonal: [Hexagonal Architecture (Alistair Cockburn)](https://alistair.cockburn.us/hexagonal-architecture/).
- CQRS: [CQRS (Martin Fowler)](https://martinfowler.com/bliki/CQRS.html) e
  [CommandQuerySeparation](https://martinfowler.com/bliki/CommandQuerySeparation.html). Aqui o CQRS é leve: mesmo banco,
  escrita por repositório e leitura por query service.
- Wolverine: [Getting started](https://wolverinefx.net/introduction/getting-started.html),
  [transação com EF Core](https://wolverinefx.net/guide/durability/efcore/transactional-middleware.html).
- Lista completa em [REFERENCIAS.md](REFERENCIAS.md).
