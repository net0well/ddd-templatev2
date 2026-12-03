# ADR-0028: OpenTelemetry com Grafana, Loki, Tempo e Prometheus

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Um fluxo passa por vários pontos: Api, fila, Jobs, Salesforce e banco. Para investigar um problema é preciso ver
logs, traces e métricas juntos, com a mesma referência (`traceId`).

## Decisão

- **Instrumentação:** OpenTelemetry na Api e no Jobs, com logs (pelo `ILogger`), traces e métricas. Fontes: ASP.NET Core,
  HttpClient, Npgsql, Wolverine, RabbitMQ, Hangfire e métricas próprias. **Sem Serilog.**
- **Envio:** por **OTLP** para um OpenTelemetry Collector.
- **Ferramenta:** **Grafana**, com **Loki** (logs), **Tempo** (traces) e **Prometheus** (métricas), auto-hospedada ou no
  Grafana Cloud.
- **No dev:** dashboard do Aspire e, opcionalmente, o container `grafana/otel-lgtm`.
- **Práticas:**
  - logs estruturados, sem dados pessoais;
  - amostragem de traces que guarda todos os erros;
  - alertas de falhas, DLQ, cota da API do Salesforce e jobs com falha.

## Consequências

**Positivas:**
- uma tela para logs, traces e métricas, com navegação do log para o trace;
- padrão aberto: trocar de ferramenta é trocar o endpoint OTLP.

**Negativas e riscos:** se auto-hospedada, a pilha precisa de operação (armazenamento, retenção, atualização).

## Alternativas consideradas

- Jaeger: só traces; logs e métricas ficariam em outras ferramentas.
- Serviço gerenciado (Datadog, Azure Monitor): possível pelo mesmo OTLP, decidido no deploy.
- Serilog + Seq: bom para logs, mas não cobre traces e métricas na mesma tela.
