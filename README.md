# IntegrationHub (V3)

Aplicação em **.NET 10** que integra com o **Salesforce**, com **DDD**, **arquitetura hexagonal**, **CQRS com mediator**,
**filas de comando no RabbitMQ** e **jobs agendados com Hangfire**. Um único PostgreSQL.

> **Status:** Fase 0, base da Fase 1, página de status, front-end em Angular, gestão de usuários e Fase 2 concluídos: Api
> com autenticação pelo Keycloak, dois papéis (`hub.analista` e `hub.admin`), Swagger por ambiente, ProblemDetails,
> health checks, `GET /api/v1/status`, gestão de usuários pela Admin API do Keycloak (projeto `IntegrationHub.Identity`)
> e auditoria; conector do Salesforce (projeto `IntegrationHub.Connectors.Salesforce`) com as consultas na hora de leads,
> casos, produtos e preços e a atualização imediata de contas, contatos e oportunidades, gravadas na auditoria; app
> Angular com a `/rest`, usuários e auditoria, servido pelo Bff, que faz o login pelo Keycloak e serve a tela do Swagger.
> A próxima é a Fase 3 (filas e sincronismo). O que falta construir está em [docs/ROADMAP.md](docs/ROADMAP.md) e o fluxo
> de desenvolvimento em [docs/SDD.md](docs/SDD.md).

## Visão rápida

```
 Bff (app Angular) / outros sistemas                             Salesforce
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

**Front-end** (`https://localhost:7110` no dev): o app Angular **`IntegrationHub.Web`**, com Angular Material, entregue
pelo **`IntegrationHub.Bff`**, um host sem telas que faz o login pelo Keycloak, guarda a sessão em cookie e repassa as
chamadas do app para a Api com o token do usuário, que nunca vai para o navegador. O app mostra a página `/rest` (versão,
ambiente, dependências e conectores da Api, atualizada sozinha) para quem tem o papel `hub.analista`, e as telas de
usuários (listar, criar com senha temporária, editar, trocar o perfil, desativar, reativar, redefinir a senha e excluir) e
de auditoria para quem tem o `hub.admin`; o Bff serve também a tela do Swagger, só para `hub.admin`, com o "Try it out"
chamando a Api com o token do usuário, em `Development` e `Production`.

**O que a aplicação faz:**

| Recurso | Como |
|---|---|
| **Consultar** contas, contatos e oportunidades | Lidos da **cópia local**, mantida pelo sincronismo |
| **Consultar** leads, casos e produtos/preços (hoje) | Lidos **na hora** do Salesforce, com o `hub.analista`, uma chamada da cota por requisição e o registro na auditoria |
| **Sincronizar** contas, contatos e oportunidades | Incremental: busca só o que mudou (`SystemModstamp`), grava ou atualiza a cópia e marca quando sincronizou; excluídos no Salesforce ficam marcados. Por endpoint ou a cada 15 min. Completa (manual): relê tudo e reconcilia exclusões |
| **Atualizar** um registro (hoje) | Na hora, pela API REST do Salesforce: `PATCH` de contas, contatos e oportunidades, com o `hub.admin`, só com os campos informados e o registro na auditoria |
| **Atualizar em lote** | Um endpoint por via: até 2.000 registros por sObject Collections (200 por chamada, resultado em segundos) ou até 10.000 pelo Bulk API 2.0 (atualização em massa, acompanhada a cada minuto). Resultado por registro |
| **Exportar** em CSV | Da cópia local, em segundo plano; arquivo disponível por 24 h para quem pediu |
| **Reaproveitar o token** do Salesforce (hoje) | Em cache em memória (HybridCache), renovado quando expira |
| **Gerenciar usuários** (hoje) | Pela Admin API do Keycloak, com uma conta de serviço restrita, só para `hub.admin`; travas contra tirar o próprio acesso e o último administrador; primeiro administrador criado na subida |
| **Auditar** (hoje) | Cada ação na gestão de usuários, cada atualização imediata e cada consulta ao Salesforce (sucesso ou falha) vão para a tabela de auditoria, com a tela "Auditoria" no app |

As linhas sem "(hoje)" chegam nas Fases 3 e 4: a consulta da cópia local e o sincronismo na Fase 3; a atualização em
lote e a exportação na Fase 4.

**Sem eventos:** todo trabalho assíncrono é um **comando** numa fila com nome próprio.

## Stack

| Tema | Escolha | ADR |
|---|---|---|
| Runtime | .NET 10 (LTS) | [0002](docs/adr/0002-dotnet-10-lts.md) |
| Arquitetura | DDD + hexagonal: Api e Jobs, mais o Bff e o app Angular; base do domínio no SharedKernel | [0003](docs/adr/0003-ddd-hexagonal-dois-processos.md), [0035](docs/adr/0035-pagina-de-status-e-acesso-administrativo.md), [0036](docs/adr/0036-sharedkernel-e-organizacao-de-pastas.md) |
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
| Conector síncrono | 10 s por tentativa e 30 s no total, 503 e 422 próprios, limite de 30 requisições por minuto por usuário, consultas e atualizações na auditoria | [0042](docs/adr/0042-conector-salesforce-sincrono.md) |
| Exportação | Assíncrona, arquivo no PostgreSQL | [0031](docs/adr/0031-exportacao-assincrona-com-arquivo-no-postgresql.md) |
| API | Controllers + mediator, Swagger com versões, ProblemDetails | [0012](docs/adr/0012-controllers-e-mediator.md), [0013](docs/adr/0013-swagger-e-versionamento.md), [0014](docs/adr/0014-problemdetails-excecoes-tipadas.md) |
| Identidade | Keycloak (OIDC); dois papéis (`hub.analista` e `hub.admin`, composto); usuários geridos pela Api com conta de serviço restrita (projeto `IntegrationHub.Identity`) e auditoria | [0015](docs/adr/0015-keycloak-oidc.md), [0041](docs/adr/0041-gestao-de-usuarios-papeis-e-auditoria.md) |
| Front-end | Angular com Angular Material e BFF (`IntegrationHub.Bff`); client confidencial, tokens só no servidor | [0035](docs/adr/0035-pagina-de-status-e-acesso-administrativo.md), [0040](docs/adr/0040-front-end-angular-com-bff.md) |
| Observabilidade | OpenTelemetry → Grafana, Loki, Tempo e Prometheus | [0028](docs/adr/0028-observabilidade-opentelemetry-grafana.md) |

A lista completa está em [docs/adr/README.md](docs/adr/README.md).

## Rodar

Pré-requisitos (.NET 10, Node.js 24 com o npm, Docker e o CLI do Aspire) e detalhes em
[docs/DESENVOLVIMENTO-LOCAL.md](docs/DESENVOLVIMENTO-LOCAL.md). Com o Docker rodando:

1. Na primeira vez, grave as senhas e os secrets dos clients `integrationhub-web` e `integrationhub-gestao-usuarios`
   nos User Secrets do AppHost, e aplique as migrations no banco local
   ([DESENVOLVIMENTO-LOCAL.md](docs/DESENVOLVIMENTO-LOCAL.md#6-migrations)):

   ```powershell
   dotnet user-secrets set "Parameters:postgres-senha" "<senha>" --project src/IntegrationHub.AppHost
   dotnet user-secrets set "Parameters:keycloak-senha-usuarios-teste" "<senha>" --project src/IntegrationHub.AppHost
   dotnet user-secrets set "Parameters:keycloak-segredo-client-web" "<valor longo e aleatório>" --project src/IntegrationHub.AppHost
   dotnet user-secrets set "Parameters:keycloak-segredo-client-gestao-usuarios" "<outro valor longo e aleatório>" --project src/IntegrationHub.AppHost
   ```

2. Suba tudo pelo AppHost: `dotnet run --project src/IntegrationHub.AppHost` (PostgreSQL, RabbitMQ, Keycloak, WireMock,
   Api, Jobs, o app Angular e o Bff). Na primeira vez, o Aspire instala as dependências do npm do app.
3. Abra `https://localhost:7110` e entre com um usuário de teste, pelo **e-mail** e com a senha gravada em
   `Parameters:keycloak-senha-usuarios-teste`:
   - `admin.teste@integrationhub.local` (tem `hub.admin`): chega à `/rest` e vê no menu Usuários, Auditoria e o
     Swagger;
   - `consulta.teste@integrationhub.local` (só `hub.analista`): chega à `/rest`, e Usuários, Auditoria e o Swagger
     aparecem desabilitados.

**Mudou o realm, a senha dos usuários de teste ou um secret de client?** O Keycloak só importa o
realm quando o volume dele é criado. Com o AppHost parado, apague o volume do Keycloak (`docker volume ls` mostra o nome,
`integrationhub.apphost-<hash>-keycloak-data`; `docker volume rm <nome>`) e suba de novo.

## Documentação

| Documento | Conteúdo |
|---|---|
| [SDD.md](docs/SDD.md) | **Comece aqui para desenvolver:** fluxo spec → plano → tarefas → implementação e modelo de spec |
| [GUIA-DE-IMPLEMENTACAO.md](docs/GUIA-DE-IMPLEMENTACAO.md) | Receitas passo a passo, checklists e armadilhas conhecidas |
| [ARQUITETURA.md](docs/ARQUITETURA.md) | Processos, hexágono, fluxos e temas transversais |
| [ESTRUTURA-SOLUCAO.md](docs/ESTRUTURA-SOLUCAO.md) | Projetos, referências permitidas e pacotes com versões |
| [CONVENCOES-CODIGO.md](docs/CONVENCOES-CODIGO.md) | Nomes, handlers, injeção por ciclo de vida, relógio, datas, regras do Angular e exemplos de código |
| [DOMINIO.md](docs/DOMINIO.md) | Cópias locais, sincronismo, atualizações, exportações, usuários, auditoria e regras |
| [CONECTORES.md](docs/CONECTORES.md) | Salesforce: token, SOQL, leitura incremental, REST, sObject Collections, Bulk API 2.0 e limites |
| [FILAS.md](docs/FILAS.md) | RabbitMQ com Wolverine: filas, outbox, retry, DLQ, durabilidade e spike |
| [JOBS.md](docs/JOBS.md) | Hangfire: jobs, agendamento e painel |
| [PADROES-API.md](docs/PADROES-API.md) | Endpoints, paginação, Swagger, respostas e ProblemDetails com exemplos |
| [SEGURANCA.md](docs/SEGURANCA.md) | Keycloak, os dois papéis e as rotas, a gestão de usuários e a conta de serviço, o Bff (login, sessão, repasse e arquivos do app), usuário de integração do Salesforce, segredos e LGPD |
| [OBSERVABILIDADE.md](docs/OBSERVABILIDADE.md) | OpenTelemetry, Grafana, métricas e alertas |
| [DESENVOLVIMENTO-LOCAL.md](docs/DESENVOLVIMENTO-LOCAL.md) | Aspire, Node e npm, entrada no app, comandos do Angular, Salesforce Developer Edition, WireMock, migrations e segredos |
| [TESTES.md](docs/TESTES.md) | Estratégia de testes, testes do Bff, do app Angular e de arquitetura |
| [ROADMAP.md](docs/ROADMAP.md) | Fases, definição de pronto e decisões em aberto |
| [GLOSSARIO.md](docs/GLOSSARIO.md) | Termos e o sentido de cada um no projeto |
| [REFERENCIAS.md](docs/REFERENCIAS.md) | Links oficiais por tema |

## Princípios inegociáveis

1. **Código simples e fácil de ler.**
2. **Sem eventos.** Trabalho imediato é comando numa fila do RabbitMQ; trabalho por horário é job do Hangfire.
3. **O domínio não conhece tecnologia.**
4. **O Salesforce só entra por port**, implementado no projeto do conector.
5. **Chamada ao Salesforce (ou a outro sistema externo, como o Keycloak) nunca acontece dentro de uma transação de
   banco.**
6. **Erro é exceção tipada, convertida em ProblemDetails num único lugar.**
7. **Um tipo por arquivo**, termo técnico em inglês e ação em português (`SincronizarContasCommand`, `ObterContaRequest`).
8. **Relógio único (`TimeProvider`)** e IDs Guid v7.
9. **Migrations só por comando `dotnet ef`.**
10. **Toda operação repetida dá o mesmo resultado** (mensagens, jobs e chamadas ao Salesforce podem rodar de novo).
