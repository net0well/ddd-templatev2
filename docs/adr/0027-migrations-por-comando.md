# ADR-0027: Migrations só por comando

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Aplicar migrations na subida esconde quando o banco muda, causa corrida entre réplicas e mistura schema com deploy.

## Decisão

- **A aplicação nunca aplica migration ao subir.**
- **Comandos:** migrations criadas e aplicadas só pelo `dotnet ef`, com `--project src/IntegrationHub.Persistence`,
  `--startup-project src/IntegrationHub.Api` e `--context IntegrationHubDbContext`. O `IntegrationHubDbContextFactory`
  permite isso sem subir a Api.
- **Desenvolvimento:** `dotnet ef database update --connection "<banco local>"`.
- **Demais ambientes:** script idempotente revisado e aplicado pelo pipeline.
- **Testes:** a fixture aplica no container descartável.
- **Tabelas das bibliotecas:** os schemas `wolverine` e `hangfire` são criados e atualizados pelas próprias bibliotecas,
  acompanhando a versão delas. A regra acima vale para as tabelas da aplicação.

## Consequências

**Positivas:** mudança de schema explícita e revisada; sem corrida entre réplicas.

**Negativas e riscos:** um passo manual no dev; as bibliotecas alteram o banco delas na subida (decisão consciente).

## Alternativas consideradas

- Migrar na subida em desenvolvimento: rejeitado pelo time.
- Desligar a criação automática das bibliotecas e aplicar os scripts delas por comando: mais controle, mas cada
  atualização do Hangfire ou do Wolverine exigiria trazer os scripts novos.
