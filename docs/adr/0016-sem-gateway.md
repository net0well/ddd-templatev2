# ADR-0016: Sem gateway

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Há uma API só. Autenticação, rate limit, CORS e ProblemDetails são middleware do próprio ASP.NET Core.

## Decisão

**Não há projeto de gateway.** A `IntegrationHub.Api` aplica:
- JWT e policies;
- rate limit por usuário e para as rotas que gastam a cota do Salesforce;
- CORS;
- ProblemDetails;
- cabeçalhos de segurança.

O HTTPS termina no load balancer ou ingress.

## Consequências

**Positivas:** um processo a menos e sem salto de rede extra.

**Negativas e riscos:** com várias réplicas, o rate limit é por réplica.

## Alternativas consideradas

- YARP na frente: repetiria o que a Api já faz.
