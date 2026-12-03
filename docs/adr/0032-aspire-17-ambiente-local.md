# ADR-0032: Aspire 17 para o ambiente local

- **Status:** Aceita
- **Data:** 2026-12-03
- **Substitui:** [ADR-0017](0017-aspire-ambiente-local.md)

## Contexto

O ADR-0017 escolheu o Aspire 13.x para o ambiente local. Em 18/11/2026 saiu o Aspire 17.0, e a política de suporte do
Aspire cobre só a versão mais recente: a 13.6 saiu do suporte no mesmo dia. A 17.0 também torna obsoletos o
`Aspire.AppHost.Sdk` e o `AddProject<T>()`, que o esboço do AppHost usava.

## Decisão

- **Aspire 17.x** no `IntegrationHub.AppHost`, mantendo o que o ADR-0017 decidiu: PostgreSQL, RabbitMQ, Keycloak,
  WireMock, Api e Jobs sobem com um comando só.
- **AppHost como projeto `Microsoft.NET.Sdk`** com `Aspire.Hosting.AppHost` e `Aspire.Hosting.Dotnet`. A Api e o Jobs são
  registrados pelo caminho (`AddDotnetProject`), sem referência de projeto.
- **CLI do Aspire** como pré-requisito do ambiente local: o painel e o orquestrador vêm dele.
- **Todas as imagens com tag fixa** (`WithImageTag`), para uma atualização do Aspire não trocar a versão do banco, do
  RabbitMQ ou do Keycloak sem aviso.
- **Atualizar o Aspire a cada versão nova**, já que só a mais recente tem suporte.

## Consequências

**Positivas:** versão suportada; API atual de registro de projetos; imagens previsíveis.

**Negativas e riscos:**
- mais um pré-requisito no ambiente local (o CLI);
- o pacote do Keycloak continua em preview;
- o Aspire lança versões com frequência, e cada uma precisa ser aplicada.

## Alternativas consideradas

- Aspire 13.6.5: sem suporte desde 18/11/2026.
- docker-compose: já recusado no ADR-0017.

## Referências

- [Aspire support](https://aspire.dev/support/)
- [What's new in Aspire 17](https://aspire.dev/whats-new/aspire-17/)
- [Migrar para AddDotnetProject](https://aspire.dev/integrations/dotnet/migrate-dotnet-project-resource/)
- [Instalar o CLI do Aspire](https://aspire.dev/get-started/install-cli/)
