# Architecture Decision Records

Cada decisão relevante tem um ADR curto: contexto, decisão, consequências e alternativas. Um ADR aceito não é editado
para mudar a decisão. Cria-se um novo, que o substitui, e o antigo recebe o status "Substituída por ADR-XXXX".

> Os ADRs foram revisados em 03/12/2026 contra a documentação oficial, antes de existir código. A partir da Fase 0, vale
> a regra acima.

| # | Decisão | Status |
|---|---|---|
| [0001](0001-registrar-decisoes-com-adr.md) | Registrar decisões com ADR | Aceita |
| [0002](0002-dotnet-10-lts.md) | .NET 10 (LTS) | Aceita |
| [0003](0003-ddd-hexagonal-dois-processos.md) | DDD + hexagonal, com dois processos (Api e Jobs) | Aceita (painel substituído pelo 0035; complementada pelos 0035 e 0036) |
| [0004](0004-wolverinefx-mediator-e-filas.md) | WolverineFx como mediator e para as filas | Aceita |
| [0005](0005-sem-eventos-somente-comandos.md) | Sem eventos: somente comandos | Aceita |
| [0006](0006-rabbitmq-filas-de-comando.md) | RabbitMQ com uma fila por comando | Aceita |
| [0007](0007-transacao-e-outbox-do-wolverine.md) | Transação e outbox automáticos do Wolverine, sem `IUnitOfWork` | Aceita (complementada pelo 0041: em uso antes das filas) |
| [0008](0008-hangfire-para-trabalho-por-horario.md) | Hangfire só para trabalho por horário | Aceita (painel substituído pelo 0035; Fase 4 pelo 0038) |
| [0009](0009-postgresql-ef-core-projeto-persistence.md) | PostgreSQL + EF Core, `DbContext` único no projeto Persistence | Aceita |
| [0010](0010-repository-por-entidade.md) | Repositório por entidade, sem repositório genérico | Aceita |
| [0011](0011-leitura-com-query-services.md) | Leitura com query services | Aceita |
| [0012](0012-controllers-e-mediator.md) | Controllers + mediator | Aceita |
| [0013](0013-swagger-e-versionamento.md) | Swagger e versionamento de API | Aceita (disponibilidade do Swagger substituída pelos 0035 e 0038) |
| [0014](0014-problemdetails-excecoes-tipadas.md) | ProblemDetails e exceções tipadas | Aceita |
| [0015](0015-keycloak-oidc.md) | Keycloak como provedor de identidade | Aceita (complementada pelo 0035; papéis por assunto substituídos pelo 0041) |
| [0016](0016-sem-gateway.md) | Sem gateway | Aceita |
| [0017](0017-aspire-ambiente-local.md) | Aspire para o ambiente local | Substituída por ADR-0032 |
| [0018](0018-conectores-um-projeto-por-sistema.md) | Um projeto de conector por sistema externo; na v1, só o Salesforce | Aceita (complementada pelo 0041: Keycloak no projeto Identity) |
| [0019](0019-consultas-copia-local-ou-na-hora.md) | Consultas na cópia local para objetos sincronizados e na hora para os demais | Aceita (503 com o código de cada sistema pelo 0041) |
| [0020](0020-sincronismo-incremental-por-systemmodstamp.md) | Sincronismo incremental por `SystemModstamp` | Aceita |
| [0021](0021-atualizacoes-rest-e-bulk.md) | Atualização imediata pela REST e lotes em endpoints separados (sObject Collections e Bulk API 2.0) | Aceita (não processados de job abortado: ADR-0034) |
| [0022](0022-organizacao-do-codigo.md) | Organização do código e nomes Command e Request | Aceita (complementada pelo 0036) |
| [0023](0023-injecao-por-interfaces-de-ciclo-de-vida.md) | Injeção por interfaces de ciclo de vida (Scrutor) | Aceita |
| [0024](0024-nomes-em-portugues.md) | Ação em português, termo técnico em inglês | Aceita (complementada pelo 0039) |
| [0025](0025-timeprovider-e-guid-v7.md) | `TimeProvider` como relógio único e IDs Guid v7 | Aceita |
| [0026](0026-bibliotecas-de-teste.md) | xUnit v3, FakeItEasy e Shouldly | Aceita (arquitetura substituída pelo 0037) |
| [0027](0027-migrations-por-comando.md) | Migrations só por comando | Aceita |
| [0028](0028-observabilidade-opentelemetry-grafana.md) | OpenTelemetry com Grafana, Loki, Tempo e Prometheus | Aceita |
| [0029](0029-cache-do-token-do-salesforce.md) | Cache do token do Salesforce com HybridCache | Aceita |
| [0030](0030-salesforce-fora-da-transacao.md) | Salesforce fora da transação: handler `[NonTransactional]` e gravação por `Request` | Aceita |
| [0031](0031-exportacao-assincrona-com-arquivo-no-postgresql.md) | Exportação assíncrona pela fila, com o arquivo no PostgreSQL | Aceita (papel das exportações: `hub.analista`, pelo 0041) |
| [0032](0032-aspire-17-ambiente-local.md) | Aspire 17 para o ambiente local | Aceita |
| [0033](0033-wolverinefx-6-67.md) | WolverineFx 6.67 | Aceita |
| [0034](0034-nao-processados-de-job-bulk-abortado.md) | Não processados de job Bulk abortado calculados pelo hub (substitui um trecho do ADR-0021) | Aceita |
| [0035](0035-pagina-de-status-e-acesso-administrativo.md) | Página de status, papel `hub.admin`, Swagger por ambiente e projeto Web administrativo | Aceita (Swagger por ambiente substituído e projeto Web complementado pelo 0038; front-end em Angular com BFF pelo 0040; `/rest` com `hub.analista` pelo 0041) |
| [0036](0036-sharedkernel-e-organizacao-de-pastas.md) | SharedKernel com a base do domínio e nada solto na raiz dos projetos | Aceita |
| [0037](0037-testes-de-arquitetura-proprios.md) | Testes de arquitetura próprios, sem ArchUnitNET | Aceita |
| [0038](0038-projeto-web-administrativo.md) | Projeto Web: Blazor Interactive Server com MudBlazor, client confidencial, Swagger pelo Web em `Development` e `Production` com repasse para a Api e conectores sem health check | Substituída por ADR-0040 |
| [0039](0039-regras-de-nomes.md) | Regras de nomes: papel técnico como sufixo em inglês, peça genérica em inglês e compostos sem "de/da/do" | Aceita (R9, de nomes do Blazor, substituída pelo 0040) |
| [0040](0040-front-end-angular-com-bff.md) | Front-end em Angular com BFF: app Angular (`IntegrationHub.Web`) com Angular Material e host sem telas (`IntegrationHub.Bff`) com o login, a sessão e o repasse; o token fica no servidor | Aceita |
| [0041](0041-gestao-de-usuarios-papeis-e-auditoria.md) | Gestão de usuários, dois papéis e auditoria: `hub.analista` e `hub.admin` (composto), usuários geridos pela Api com a conta de serviço restrita do Keycloak no projeto `IntegrationHub.Identity`, primeiro administrador na subida, auditoria em tabela única e transação do Wolverine em uso | Aceita |
| [0042](0042-conector-salesforce-sincrono.md) | Conector Salesforce síncrono na Api: 10 s por tentativa e 30 s no total, só o `GET` repete, 503 `comum.salesforce_indisponivel` (também na cota esgotada e no 429), 422 "Recusado pelo CRM" com mensagem fixa, limite de 30 requisições por minuto por usuário, atualizações e consultas na auditoria sem os valores e o Jobs sem o conector até a Fase 3 | Aceita |

## Modelo

```markdown
# ADR-XXXX: Título curto da decisão

- **Status:** Proposta | Aceita | Substituída por ADR-YYYY
- **Data:** AAAA-MM-DD

## Contexto
## Decisão
## Consequências
## Alternativas consideradas
```
