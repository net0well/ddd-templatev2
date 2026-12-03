# ADR-0017: Aspire para o ambiente local

- **Status:** Substituída por [ADR-0032](0032-aspire-17-ambiente-local.md)
- **Data:** 2026-12-03

## Contexto

O ambiente local tem a Api, o Jobs, o PostgreSQL, o RabbitMQ, o Keycloak e um simulador do Salesforce.

## Decisão

Usar o **Aspire 13.x** (`IntegrationHub.AppHost`) para subir:
- PostgreSQL, com porta e senha fixas para o `dotnet ef`;
- RabbitMQ, com o painel de gestão;
- Keycloak, com o realm importado;
- WireMock, simulando o Salesforce (desligável para usar uma org Developer Edition);
- a Api e o Jobs;
- opcionalmente, o `grafana/otel-lgtm`.

## Consequências

**Positivas:** um comando sobe tudo; dashboard com logs, traces e métricas.

**Negativas e riscos:** exige Docker ou Podman; é só para desenvolvimento.

## Alternativas consideradas

- docker-compose: configuração e telemetria por nossa conta.
