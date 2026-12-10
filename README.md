# IntegrationHub (V3)

Aplicação em **.NET 10** que integra com o **Salesforce**, com **DDD**, **arquitetura hexagonal**, **CQRS com mediator**,
**filas de comando no RabbitMQ** e **jobs agendados com Hangfire**. Um único PostgreSQL.

> **Status:** Fase 0, base da Fase 1 e página de status concluídas: Api com autenticação pelo Keycloak, Swagger por
> ambiente, ProblemDetails, health checks e `GET /api/v1/status`; projeto Web com login pelo Keycloak, a página
> `/rest` e a tela do Swagger. A próxima é a gestão de usuários e permissões no Web. O que falta construir está em
> [docs/ROADMAP.md](docs/ROADMAP.md) e o fluxo de desenvolvimento em [docs/SDD.md](docs/SDD.md).

## Visão rápida

```
 Front-end / outros sistemas                                     Salesforce
        │ HTTPS                                                   ▲  REST: consultas na hora, atualização imediata,
        ▼                                                         │        queryAll, sObject Collections
┌──────────── IntegrationHub.Api (:5000) ────────────┐   ┌───────┴────── IntegrationHub.Jobs ──────────┐  Bulk API 2.0
│ Consultas (cópia local ou Salesforce na hora)       │   │ Filas: sincronizar contas/contatos/oport.,  │
│ Atualização imediata · pedidos de sincronismo,      │   │        enviar atualização em lote,          │
│ lote e exportação                                   │   │        gerar exportação                     │
│ Swagger · status · Keycloak · ProblemDetails        │   │ Hangfire: sincronismo (15 min), lotes       │
│ Envia comandos ─────────► RabbitMQ ──────────────────►│ (1 min), expiração de exportações (1 h)      │
└────────────────────────┬────────────────────────────┘   └─────────────────┬───────────────────────────┘
                         └──────────────────► PostgreSQL ◄───────────────────┘
          (cópias locais · execuções · lotes · exportações · wolverine · hangfire)
```

**IntegrationHub.Web** (`https://localhost:7110` no dev): interface administrativa em Blazor, com login pelo Keycloak e o
papel `hub.admin`. Mostra a página `/rest` (versão, ambiente, dependências e conectores da Api, atualizada sozinha) e
a tela do Swagger com o "Try it out" chamando a Api com o token do usuário, em `Development` e `Production`. Fala com a
Api só por HTTP.

**O que a aplicação faz:**

| Recurso | Como |
|---|---|
| **Consultar** contas, contatos e oportunidades | Lidos da **cópia local**, mantida pelo sincronismo |
| **Consultar** leads, casos e produtos/preços | Lidos **na hora** do Salesforce |
| **Sincronizar** contas, contatos e oportunidades | Incremental: busca só o que mudou (`SystemModstamp`), grava ou atualiza a cópia e marca quando sincronizou; excluídos no Salesforce ficam marcados. Por endpoint ou a cada 15 min. Completa (manual): relê tudo e reconcilia exclusões |
| **Atualizar** um registro | Na hora, pela API REST do Salesforce |
| **Atualizar em lote** | Um endpoint por via: até 2.000 registros por sObject Collections (200 por chamada, resultado em segundos) ou até 10.000 pelo Bulk API 2.0 (atualização em massa, acompanhada a cada minuto). Resultado por registro |
| **Exportar** em CSV | Da cópia local, em segundo plano; arquivo disponível por 24 h para quem pediu |
| **Reaproveitar o token** do Salesforce | Em cache em memória (HybridCache), renovado quando expira |

**Sem eventos:** todo trabalho assíncrono é um **comando** numa fila com nome próprio.

## Stack

| Tema | Escolha | ADR |
|---|---|---|
| Runtime | .NET 10 (LTS) | [0002](docs/adr/0002-dotnet-10-lts.md) |
| Arquitetura | DDD + hexagonal: Api e Jobs, mais o projeto Web administrativo; base do domínio no SharedKernel | [0003](docs/adr/0003-ddd-hexagonal-dois-processos.md), [0035](docs/adr/0035-pagina-de-status-e-acesso-administrativo.md), [0036](docs/adr/0036-sharedkernel-e-organizacao-de-pastas.md) |
| Mediator e filas | WolverineFx (MIT) | [0004](docs/adr/0004-wolverinefx-mediator-e-filas.md) |
| Assíncrono | Comandos em filas do RabbitMQ, sem eventos | [0005](docs/adr/0005-sem-eventos-somente-comandos.md), [0006](docs/adr/0006-rabbitmq-filas-de-comando.md) |
| Transação | Transação e outbox automáticos do Wolverine; Salesforce fora da transação | [0007](docs/adr/0007-transacao-e-outbox-do-wolverine.md), [0030](docs/adr/0030-salesforce-fora-da-transacao.md) |
| Agendamento | Hangfire (só trabalho por horário) | [0008](docs/adr/0008-hangfire-para-trabalho-por-horario.md) |
| Banco | PostgreSQL + EF Core, `DbContext` único no projeto Persistence | [0009](docs/adr/0009-postgresql-ef-core-projeto-persistence.md) |
| Sistema externo | Salesforce, atrás de ports | [0018](docs/adr/0018-conectores-um-projeto-por-sistema.md) |
| Consultas | Cópia local para objetos sincronizados; na hora para os demais | [0019](docs/adr/0019-consultas-copia-local-ou-na-hora.md) |
| Sincronismo | Incremental por `SystemModstamp`, com sincronização completa manual | [0020](docs/adr/0020-sincronismo-incremental-por-systemmodstamp.md) |
| Atualizações | REST imediata; lote por sObject Collections ou Bulk API 2.0, cada via com o seu endpoint | [0021](docs/adr/0021-atualizacoes-rest-e-bulk.md) |
| Token | Cache com HybridCache | [0029](docs/adr/0029-cache-do-token-do-salesforce.md) |
| Exportação | Assíncrona, arquivo no PostgreSQL | [0031](docs/adr/0031-exportacao-assincrona-com-arquivo-no-postgresql.md) |
| API | Controllers + mediator, Swagger com versões, ProblemDetails | [0012](docs/adr/0012-controllers-e-mediator.md), [0013](docs/adr/0013-swagger-e-versionamento.md), [0014](docs/adr/0014-problemdetails-excecoes-tipadas.md) |
| Identidade | Keycloak (OIDC) | [0015](docs/adr/0015-keycloak-oidc.md) |
| Interface administrativa | Blazor Interactive Server com MudBlazor; client confidencial, tokens só no servidor | [0035](docs/adr/0035-pagina-de-status-e-acesso-administrativo.md), [0038](docs/adr/0038-projeto-web-administrativo.md) |
| Observabilidade | OpenTelemetry → Grafana, Loki, Tempo e Prometheus | [0028](docs/adr/0028-observabilidade-opentelemetry-grafana.md) |

A lista completa está em [docs/adr/README.md](docs/adr/README.md).

## Rodar

Pré-requisitos e detalhes em [docs/DESENVOLVIMENTO-LOCAL.md](docs/DESENVOLVIMENTO-LOCAL.md). Com o Docker rodando:

1. Na primeira vez, grave as senhas e o secret do client do Web nos User Secrets do AppHost:

   ```powershell
   dotnet user-secrets set "Parameters:postgres-senha" "<senha>" --project src/IntegrationHub.AppHost
   dotnet user-secrets set "Parameters:keycloak-senha-usuarios-teste" "<senha>" --project src/IntegrationHub.AppHost
   dotnet user-secrets set "Parameters:keycloak-segredo-client-web" "<valor longo e aleatório>" --project src/IntegrationHub.AppHost
   ```

2. Suba tudo pelo AppHost: `dotnet run --project src/IntegrationHub.AppHost` (PostgreSQL, RabbitMQ, Keycloak, WireMock,
   Api, Jobs e Web).
3. Abra `https://localhost:7110` e entre com um usuário de teste, com a senha gravada em
   `Parameters:keycloak-senha-usuarios-teste`:
   - `admin.teste` (tem `hub.admin`): chega à `/rest` e vê o Swagger no menu;
   - `consulta.teste` (só `crm.leitura`): vê a página "Acesso negado".

**Mudou o realm, a senha dos usuários de teste ou o secret do client do Web?** O Keycloak só importa o realm quando o
volume dele é criado. Com o AppHost parado, apague o volume do Keycloak (`docker volume ls` mostra o nome,
`integrationhub.apphost-<hash>-keycloak-data`; `docker volume rm <nome>`) e suba de novo.

## Documentação

| Documento | Conteúdo |
|---|---|
| [SDD.md](docs/SDD.md) | **Comece aqui para desenvolver:** fluxo spec → plano → tarefas → implementação e modelo de spec |
| [GUIA-DE-IMPLEMENTACAO.md](docs/GUIA-DE-IMPLEMENTACAO.md) | Receitas passo a passo, checklists e armadilhas conhecidas |
| [ARQUITETURA.md](docs/ARQUITETURA.md) | Processos, hexágono, fluxos e temas transversais |
| [ESTRUTURA-SOLUCAO.md](docs/ESTRUTURA-SOLUCAO.md) | Projetos, referências permitidas e pacotes com versões |
| [CONVENCOES-CODIGO.md](docs/CONVENCOES-CODIGO.md) | Nomes, handlers, injeção por ciclo de vida, relógio, datas e exemplos de código |
| [DOMINIO.md](docs/DOMINIO.md) | Cópias locais, sincronismo, atualizações, exportações e regras |
| [CONECTORES.md](docs/CONECTORES.md) | Salesforce: token, SOQL, leitura incremental, REST, sObject Collections, Bulk API 2.0 e limites |
| [FILAS.md](docs/FILAS.md) | RabbitMQ com Wolverine: filas, outbox, retry, DLQ, durabilidade e spike |
| [JOBS.md](docs/JOBS.md) | Hangfire: jobs, agendamento e painel |
| [PADROES-API.md](docs/PADROES-API.md) | Endpoints, paginação, Swagger, respostas e ProblemDetails com exemplos |
| [SEGURANCA.md](docs/SEGURANCA.md) | Keycloak, papéis e rotas, login do projeto Web, usuário de integração do Salesforce, segredos e LGPD |
| [OBSERVABILIDADE.md](docs/OBSERVABILIDADE.md) | OpenTelemetry, Grafana, métricas e alertas |
| [DESENVOLVIMENTO-LOCAL.md](docs/DESENVOLVIMENTO-LOCAL.md) | Aspire, entrada no Web, Salesforce Developer Edition, WireMock, migrations e segredos |
| [TESTES.md](docs/TESTES.md) | Estratégia de testes, testes do projeto Web e de arquitetura |
| [ROADMAP.md](docs/ROADMAP.md) | Fases, definição de pronto e decisões em aberto |
| [GLOSSARIO.md](docs/GLOSSARIO.md) | Termos e o sentido de cada um no projeto |
| [REFERENCIAS.md](docs/REFERENCIAS.md) | Links oficiais por tema |

## Princípios inegociáveis

1. **Código simples e fácil de ler.**
2. **Sem eventos.** Trabalho imediato é comando numa fila do RabbitMQ; trabalho por horário é job do Hangfire.
3. **O domínio não conhece tecnologia.**
4. **O Salesforce só entra por port**, implementado no projeto do conector.
5. **Chamada ao Salesforce nunca acontece dentro de uma transação de banco.**
6. **Erro é exceção tipada, convertida em ProblemDetails num único lugar.**
7. **Um tipo por arquivo**, termo técnico em inglês e ação em português (`SincronizarContasCommand`, `ObterContaRequest`).
8. **Relógio único (`TimeProvider`)** e IDs Guid v7.
9. **Migrations só por comando `dotnet ef`.**
10. **Toda operação repetida dá o mesmo resultado** (mensagens, jobs e chamadas ao Salesforce podem rodar de novo).
