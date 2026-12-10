# Roadmap

Cada fase termina com tudo compilando, testes verdes e a documentação atualizada. Cada item com mais de um arquivo
passa pelo fluxo de [SDD.md](SDD.md) (spec → plano → tarefas).

## Fase 0: Fundação e spikes

- [x] Repositório: `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `BannedSymbols.txt`, `.editorconfig`
      e `IntegrationHub.slnx`.
- [x] Escolher a ferramenta de SDD: TLC Spec-Driven ([SDD.md](SDD.md#1-ferramenta)); as funcionalidades 001 e 002
      usaram o GitHub Spec Kit.
- [x] Projetos com as referências permitidas e `IntegrationHub.ArchitectureTests`.
- [x] Interfaces de ciclo de vida + `AddInjectableServices` (Scrutor).
- [x] AppHost: PostgreSQL, RabbitMQ, Keycloak (realm `integrationhub`) e WireMock, com tags de imagem fixas
      ([ADR-0032](adr/0032-aspire-17-ambiente-local.md)).
- [x] **Org Salesforce Developer Edition** com usuário de integração e External Client App (client credentials); as
      respostas reais viraram mapeamentos do WireMock
      ([DESENVOLVIMENTO-LOCAL.md](DESENVOLVIMENTO-LOCAL.md#org-developer-edition)).
- [x] **Spike do Wolverine** ([FILAS.md](FILAS.md#9-pontos-validados-no-spike-da-fase-0)), comparando a 6.67.0 e a 7.0:
      os nove pontos passaram nas duas; escolhida a 6.67.0 ([ADR-0033](adr/0033-wolverinefx-6-67.md)).
- [x] **Spike do Salesforce** (na org de desenvolvimento), com os resultados em
      [CONECTORES.md](CONECTORES.md#14-pontos-validados-no-spike-da-fase-0) e o job abortado no
      [ADR-0034](adr/0034-nao-processados-de-job-bulk-abortado.md):
  - resposta do token (sem `expires_in`) e tempo de sessão efetivo;
  - `queryAll` com o filtro `SystemModstamp >= x AND (SystemModstamp > x OR Id > y)` e `ORDER BY SystemModstamp, Id`;
  - precisão do `SystemModstamp` devolvido;
  - `PATCH` com `null` num campo (limpa o campo?) e `PATCH` em registro na lixeira (status HTTP e código
    `ENTITY_IS_DELETED`), que o guia da REST não descreve;
  - sObject Collections: ordem dos resultados e falha sem `id`;
  - Bulk API 2.0: ciclo com `update`, `failedResults`, `unprocessedrecords` e abortar um job `Open`.
- [x] Confirmar que o Swashbuckle 11 lê o `[EndpointSummary]` e os documentos por versão (confirmado na Fase 1, com o
      `GET /api/v1/status`).

## Fase 1: Núcleo, persistência e API base

- [x] `SharedKernel` (`Entity`, regras e exceções de domínio) e `Domain/Crm` (`ObjetoCrm`), com nada solto na raiz dos
      projetos ([ADR-0036](adr/0036-sharedkernel-e-organizacao-de-pastas.md)).
- [x] `Persistence`: `IntegrationHubDbContext`, `SchemaHelper`, `LikeHelper`, factory (com as mesmas opções do runtime).
- [x] `Api`:
  - autenticação Keycloak, policies (`crm.leitura`, `crm.atualizacao`, `crm.sincronizacao`, `crm.exportacao` e
    `hub.admin`), rate limit (429), CORS, forwarded headers e ProblemDetails;
  - versionamento e Swagger por ambiente;
  - telemetria e health checks anônimos (`/alive` e `/health`);
  - `GET /api/v1/status` ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md)).
- [x] `Application/Common`: exceções, `PagedResponse`, `RuleBuilderExtensions`, options, FluentValidation em pt-BR.

## Página de status (projeto Web)

Vem logo depois da base da Fase 1, numa funcionalidade própria
([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md)).

- [ ] `IntegrationHub.Web` (Blazor) no AppHost, com login OIDC pelo Keycloak (client `integrationhub-web`) e o papel
      `hub.admin`.
- [ ] Página `/rest` com os dados do `GET /api/v1/status` e o link do Swagger fora de produção.
- [ ] Tela do Swagger servida pelo Web, chamando o JSON da Api com o token do usuário.
- [ ] Lugar do painel do Hangfire preparado para a Fase 4 (armazenamento sem servidor de jobs, usuário de banco restrito
      ao schema `hangfire`).

## Fase 2: Conector Salesforce, consultas na hora e atualização imediata

- [ ] `Connectors.Salesforce`: options, `SalesforceTokenProvider` com HybridCache (`DisableDistributedCache`),
      `SalesforceAutenticacaoHandler` (renova no 401), `SalesforceUsoDaApiHandler`, `SalesforceClient`, `SoqlHelper` e
      resiliência.
- [ ] Ports, adapters e endpoints de leads, casos e produtos/preços (200, 404, 400 de página, 503).
- [ ] Atualização imediata (`PATCH`) de contas, contatos e oportunidades (204, 404, 422, 503).
- [ ] Testes de conector com WireMock (token, SOQL, escape, `PATCH`, resiliência).

## Fase 3: Filas e sincronismo

- [ ] `Infrastructure`: Wolverine com RabbitMQ, filas quorum, DLQ, políticas de erro, circuit breaker e consumidor único
      nas filas de sincronismo.
- [ ] Executável `Jobs` consumindo as filas.
- [ ] Entidades `Conta`, `Contato`, `Oportunidade` e `ExecucaoSincronizacao`, com configurações, repositórios, queries e
      a migration.
- [ ] Leitura incremental nos adapters; `Sincronizar<Objetos>`, `Gravar<Objetos>Sincronizadas` e
      `ConcluirSincronizacaoDe<Objetos>`; sincronização completa.
- [ ] Endpoints: `POST /<objeto>/sincronizacoes`, `GET /sincronizacoes`, consultas da cópia local.
- [ ] Testes: carga inicial em páginas, alteração, exclusão, volta da lixeira, completa com registro sumido, 409,
      execução sem progresso.

## Fase 4: Lotes, exportações e jobs do Hangfire

- [ ] Armazenamento do Hangfire no PostgreSQL; servidor no `Jobs`; painel no projeto Web, com o papel `hub.admin`
      ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md)).
- [ ] `SincronizarCrmJob` (a cada 15 min) e `IniciarSincronizacoesAgendadas`.
- [ ] `AtualizacaoEmLote` com a migration; formatador (JSON e CSV); adapter de sObject Collections e do Bulk API 2.0.
- [ ] Endpoints `POST /<objeto>/atualizacoes-em-lote` (Collections), `POST /<objeto>/atualizacoes-em-massa` (Bulk) e
      `GET /atualizacoes-em-lote` (com falhas).
- [ ] Fila `enviar-atualizacao-em-lote`, `AcompanharAtualizacoesEmLoteJob`, envio interrompido e expiração.
- [ ] `Exportacao` com a migration, `IGeradorCsv`, fila `gerar-exportacao`, endpoints e `ExpirarExportacoesJob`.
- [ ] Testes: lote por Collections e por Bulk (concluído, com falhas, rejeitado, interrompido, expirado); exportação
      (filtro, limite, download por outro usuário); painel sem credencial.

## Fase 5: Endurecimento

- [ ] Observabilidade: demais métricas próprias (as do Salesforce entram na Fase 2), painéis e alertas no Grafana, e amostragem
      no Collector.
- [ ] Imagens de container da Api e do Jobs (com ICU, para os fusos horários).
- [ ] CI: build, testes, testes de arquitetura, script idempotente de migrations e pacotes vulneráveis.
- [ ] Produção: HTTPS, restrição de rede do `/hangfire` e do `/health` (só a rede interna), `AllowedHosts` com o domínio
      real, org e usuário de integração de produção, retenção (logs, DLQ,
      histórico do Hangfire, execuções, lotes e exportações).
- [ ] Revisão de segurança e de dados pessoais.

## Definição de pronto (qualquer tarefa)

- Compila sem warnings e sem símbolos proibidos.
- Testes de unidade das regras, handlers e adapters novos; integração quando muda endpoint, banco, fila ou job.
- `IntegrationHub.ArchitectureTests` verde.
- Código simples, nomes no padrão (`Command` ou `Request`) e um tipo por arquivo.
- Tabela nova declarada no `SchemaHelper`, com mapeamento em `Configurations/`.
- Migration gerada quando muda o banco, e nunca aplicada fora do ambiente local.
- Nenhuma chamada nova ao Salesforce sem pensar no custo de cota.
- [Checklist de revisão](GUIA-DE-IMPLEMENTACAO.md#12-checklist-de-revisão) cumprido.
- Documentação e ADR atualizados quando a decisão muda.

## Decisões em aberto

| Tema | Quando decidir |
|---|---|
| Migração para o WolverineFx 7.x (papel "só HTTP" na Api, gravação antecipada do outbox, `EnableRelayOfUserName`) | Quando a 7.x sair estável, com ADR |
| Campos de cada objeto (cópias locais, consultas na hora e campos atualizáveis) | Antes da Fase 2, com o negócio |
| Intervalo do sincronismo agendado (proposta: 15 min) e limite de registros por endpoint de lote (propostas: 2 mil em `atualizacoes-em-lote` e 10 mil em `atualizacoes-em-massa`) | Antes da Fase 3 |
| Contato excluído no Salesforce: apagar os dados pessoais ao marcar, ou remover a linha depois de um prazo (LGPD) | Antes da Fase 3 |
| Sincronização completa também agendada (por exemplo, semanal) ou só manual | Depois da Fase 3, olhando o custo de API |
| Tabelas do Wolverine e do Hangfire em produção: criadas na subida (exige permissão de DDL) ou por script aplicado pelo pipeline | Fase 5 |
| Org Salesforce de produção e quem administra o usuário de integração | Antes da Fase 5 |
| Como o Web registra o armazenamento do Hangfire sem referenciar o `Infrastructure` (o Web não referencia nenhum projeto de `src/`) | Fase 4, antes do painel |
| Plataforma de deploy (containers, Kubernetes, nuvem) | Fase 5 |
| RabbitMQ em produção: gerenciado (CloudAMQP, Amazon MQ), Kubernetes (Cluster Operator) ou VMs; cluster de 3 nós ou nó único | Fase 5, junto com o deploy |
| Grafana auto-hospedado ou Grafana Cloud | Fase 5 |
| Prazos de retenção | Fase 5 |
