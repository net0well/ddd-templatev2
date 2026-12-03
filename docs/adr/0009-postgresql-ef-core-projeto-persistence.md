# ADR-0009: PostgreSQL + EF Core, `DbContext` único no projeto Persistence

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

A aplicação guarda as cópias locais de contas, contatos e oportunidades, as execuções de sincronismo, os lotes de
atualização e as exportações, além das tabelas do Wolverine e do Hangfire. O código de banco (contexto, mapeamentos,
repositórios, consultas e migrations) deve ficar separado da mensageria e do agendamento.

## Decisão

- **Banco:** um PostgreSQL (`integrationhub`) e um `DbContext` (`IntegrationHubDbContext`), com EF Core, Npgsql e
  snake_case.
- **Projeto `IntegrationHub.Persistence`** com:
  - `DbContext` e factory para o `dotnet ef`;
  - **`SchemaHelper`**, com todos os nomes de schema e tabela;
  - mapeamentos em **`Configurations/`**, um arquivo por entidade;
  - repositórios, query services e migrations.
- **Schemas:** `integrationhub` (aplicação), `wolverine` e `hangfire` (bibliotecas).
- **Concorrência:** otimista, com `xmin`.

## Consequências

**Positivas:**
- tudo de banco num projeto só;
- nomes de tabela num lugar;
- o `Infrastructure` fica só com mensageria e agendamento.

**Negativas e riscos:** um projeto a mais.

## Alternativas consideradas

- Persistência dentro do `Infrastructure`: mistura banco, filas e agendamento.
- Um `DbContext` por assunto: cerimônia desnecessária para uma aplicação única.
