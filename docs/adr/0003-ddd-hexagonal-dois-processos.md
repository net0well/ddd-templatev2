# ADR-0003: DDD + hexagonal, com dois processos (Api e Jobs)

- **Status:** Aceita; o painel do Hangfire na Api foi substituído pelo [ADR-0035](0035-pagina-de-status-e-acesso-administrativo.md) (painel no projeto Web); complementada pelo ADR-0035 (terceiro processo, o Web, para a parte administrativa) e pelo [ADR-0036](0036-sharedkernel-e-organizacao-de-pastas.md) (projeto SharedKernel)
- **Data:** 2026-12-03

## Contexto

O IntegrationHub atende HTTP (consultas e pedidos de sincronismo e de atualização) e faz trabalho em segundo plano
(filas e jobs por horário). O trabalho em segundo plano chama o Salesforce, que pode ser lento ou ficar indisponível,
e não deve disputar recursos com as requisições HTTP.

## Decisão

- **DDD + arquitetura hexagonal:**
  - núcleo em `Domain` e `Application`;
  - ports em `Application/Ports` e `Application/Abstractions`;
  - adapters em `Persistence`, `Infrastructure` e `Connectors.*`.
- **Dois executáveis, com o mesmo código de negócio:**
  - **`IntegrationHub.Api`**: HTTP, Swagger e painel do Hangfire. Envia comandos e não consome filas.
  - **`IntegrationHub.Jobs`**: consome as filas do RabbitMQ e executa os jobs do Hangfire. Não atende HTTP.
- **Sem módulos e sem microsserviços.** Os assuntos (Contas, Contatos, Oportunidades, Sincronizações,
  Atualizações em lote, Exportações) são pastas.

## Consequências

**Positivas:**
- o HTTP não sofre com picos de processamento;
- o `Jobs` escala sozinho (mais réplicas dividem as filas);
- o código de negócio é um só.

**Negativas e riscos:** dois deploys; a Api e o Jobs precisam da mesma versão do código.

## Alternativas consideradas

- Um processo só: menos deploys, mas HTTP e processamento disputam recursos.
- Três processos (Api, Worker de filas e Jobs): separação extra sem ganho claro agora.
