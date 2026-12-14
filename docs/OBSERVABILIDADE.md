# Observabilidade

Logs, traces e métricas com **OpenTelemetry**, enviados por **OTLP** para **Grafana + Loki + Tempo + Prometheus**
([ADR-0028](adr/0028-observabilidade-opentelemetry-grafana.md)).

## 1. Visão geral

```
IntegrationHub.Api ──┐                       ┌─► Loki        (logs)    ─┐
IntegrationHub.Jobs ─┼─ OTLP ─► OpenTelemetry ├─► Tempo       (traces)  ─┼─► Grafana (uma tela)
IntegrationHub.Bff ──┘          Collector     └─► Prometheus  (métricas) ─┘
```

Cada processo se identifica pelo nome do serviço: `integrationhub-api`, `integrationhub-jobs` e `integrationhub-bff`.
Hoje exportam a Api e o Bff; o Jobs passa a exportar na Fase 3, com as filas e o Hangfire ([seção 7](#7-configuração)). O
app Angular roda no navegador e não manda telemetria; as chamadas dele aparecem nos traces do Bff.

| Peça | Papel |
|---|---|
| OpenTelemetry (.NET) | Instrumenta a aplicação e exporta por OTLP, um padrão aberto que não prende a fornecedor |
| OpenTelemetry Collector | Recebe, aplica amostragem e mascaramento, e distribui para os destinos |
| Loki | Guarda e pesquisa os logs |
| Tempo | Guarda os traces |
| Prometheus | Guarda as métricas |
| Grafana | Painéis, pesquisa e alertas. Do log se chega ao trace pelo `traceId`, e do trace aos logs |

**Por que não o Jaeger:** ele cuida só de traces, então os logs e as métricas ficariam em outras telas. O Tempo faz o
mesmo papel e já vem integrado ao Grafana.

## 2. O que é instrumentado

| Fonte | Sinal |
|---|---|
| ASP.NET Core | Traces e métricas das requisições HTTP |
| HttpClient | Traces e duração das chamadas ao Salesforce (token, consultas e `PATCH`; o Bulk API na Fase 4) e à Admin API do Keycloak |
| EF Core / Npgsql | Traces das consultas ao banco |
| Wolverine | Traces e métricas de envio e processamento de cada comando |
| RabbitMQ.Client | Traces de publicação e consumo (Fase 3) |
| Hangfire | Traces das execuções de jobs (instrumentação do OpenTelemetry contrib; Fase 3) |
| Runtime .NET | Métricas de GC, threads e memória |
| Aplicação | Métricas próprias pelo `IIntegrationHubMetrics`, implementado pelo `IntegrationHubMetrics` (`IInjectSingleton`, que cria o `Meter` `IntegrationHub` pelo `IMeterFactory`). Desde a Fase 2: os tokens pedidos e o uso da API do Salesforce (`integrationhub.salesforce.*`) e a `integrationhub.atualizacoes_imediatas`; as demais (sincronismo, lotes e exportações) na Fase 5 ([seção 4](#4-métricas-da-aplicação)) |

**Correlação:** o `traceparent` passa pelo HTTP, pelas mensagens do RabbitMQ e pelos jobs. Um sincronismo aparece como
um único trace: endpoint ou job → fila → páginas lidas no Salesforce → gravações no banco.

**Health checks** (anônimos e fora do rate limit; o corpo traz só o texto):

| Rota | O que checa | Resposta |
|---|---|---|
| `/alive` | Só se o processo responde (nenhum check) | 200 `Healthy` |
| `/health` | PostgreSQL (`AddDbContextCheck`), RabbitMQ (abre e fecha uma conexão) e Keycloak (configuração OpenID do realm), com 3 s de limite no RabbitMQ e no Keycloak | 200 `Healthy` ou 503 `Unhealthy`, sem nome de dependência nem erro |

O `GET /api/v1/status` (papel `hub.analista`) usa os mesmos checks e mostra a situação e o tempo de cada dependência
([PADROES-API.md](PADROES-API.md#endpoints-da-v1)). A plataforma de deploy usa o `/alive` e o `/health`; em produção, o
`/health` só responde para a rede interna ([SEGURANCA.md](SEGURANCA.md#2-validação-do-token-e-autorização)). Os
conectores não têm health check (o Salesforce não entra no `/health` nem nas dependências do status), para não gastar
cota de API; o status só lista os conectores instalados.

O `IntegrationHub.Bff` tem só o `/alive` (anônimo, sem checar nada). A situação da Api e das dependências aparece na
página `/rest` do app, que consulta o `GET /api/v1/status` pelo repasse do Bff a cada 30 s, com o token de quem está
logado.

**Query string mascarada:** as instrumentações de ASP.NET Core e HttpClient mascaram os valores da query string por
padrão. O SOQL vai na URL e pode ter nomes e e-mails, então **o hub nunca desliga essa máscara**. Só no dev local o
Aspire define, nos projetos que sobe, as variáveis `OTEL_DOTNET_EXPERIMENTAL_ASPNETCORE_DISABLE_URL_QUERY_REDACTION` e
`OTEL_DOTNET_EXPERIMENTAL_HTTPCLIENT_DISABLE_URL_QUERY_REDACTION`, e o painel dele mostra a URL inteira; o deploy não leva
essas variáveis.

## 3. Logs

- **Ferramenta:** `ILogger` do .NET, exportado pelo OpenTelemetry. **Sem Serilog:** o OpenTelemetry já cobre envio,
  formato e correlação.
- **Logs estruturados:** sempre com template e propriedades nomeadas, nunca com string montada.

```csharp
logger.LogInformation(
    "Sincronização {ExecucaoId} de {Objeto} concluída: {Lidos} lidos, {Inseridos} inseridos, {Atualizados} atualizados",
    execucao.Id, execucao.Objeto, execucao.Lidos, execucao.Inseridos, execucao.Atualizados);
```

| Nível | Quando |
|---|---|
| `Debug` | Detalhe para investigação; desligado em produção |
| `Information` | Marcos do fluxo (sincronização concluída, lote enviado ou concluído, token renovado) |
| `Warning` | Algo esperado que deu errado (lote rejeitado ou com falhas, execução sem progresso marcada como falha, 401 do Salesforce) |
| `Error` | Falha técnica que precisa de atenção (mensagem foi para a DLQ, exceção não tratada) |

- **Dados pessoais:** nunca nos logs. Só IDs, totais e status; nunca SOQL com valores, CSV ou corpo de resposta.
- **Ruído:** `Microsoft.*` e `System.*` ficam em `Warning` no `appsettings.json` (só o `Microsoft.Hosting.Lifetime` fica em
  `Information`). Sem isso, o EF Core registra o SQL de cada health check em `Information`.
- **YARP no Bff:** a categoria `Yarp` fica em `Warning`, num filtro do `DependencyInjection.cs` do Bff. Em `Information`,
  o YARP registra o caminho de cada chamada repassada pelo app e pela tela do Swagger, com a query, que pode trazer dado
  pessoal.
- **`traceId`:** vai em todo log automaticamente.

## 4. Métricas da aplicação

| Métrica | Tipo | Dimensões | Desde |
|---|---|---|---|
| `integrationhub.sincronismo.execucoes` | Contador | `objeto`, `status` (`concluida`, `falhou`) | Fase 5 |
| `integrationhub.sincronismo.registros` | Contador | `objeto`, `resultado` (`inserido`, `atualizado`, `ignorado`, `excluido`) | Fase 5 |
| `integrationhub.atualizacoes_em_lote` | Contador | `objeto`, `via` (`collections`, `bulk`), `status` final | Fase 5 |
| `integrationhub.atualizacoes_imediatas` | Contador | `objeto` (`conta`, `contato`, `oportunidade`), `resultado` (`atualizado`, `nao_encontrado`, `rejeitado`); o 503 e o 500 não contam | Fase 2 |
| `integrationhub.exportacoes` | Contador | `objeto`, `status` final | Fase 5 |
| `integrationhub.salesforce.tokens` | Contador | — (cada token novo pedido; mostra se o cache está funcionando) | Fase 2 |
| `integrationhub.salesforce.api_usada` | Gauge | — (chamadas usadas nas últimas 24 h, do header `Sforce-Limit-Info`) | Fase 2 |
| `integrationhub.salesforce.api_limite` | Gauge | — (limite de chamadas em 24 h, do mesmo header) | Fase 2 |

- **Quem publica:** o `SalesforceTokenProvider` soma um token a cada pedido; o `SalesforceUsoApiHandler` grava o
  `api-usage=N/M` de cada resposta do Salesforce; os três handlers da atualização imediata contam o resultado da
  resposta do Salesforce.
- **Uso da API não monotônico:** o `Sforce-Limit-Info` de chamadas seguidas pode vir de servidores diferentes, com um
  número menor que o anterior. O gauge guarda o último valor recebido; o alerta olha a média do período.

Somam-se as métricas que já vêm prontas:
- requisições HTTP e duração das chamadas ao Salesforce (`http.client.request.duration`);
- Wolverine: mensagens processadas e com falha;
- filas do RabbitMQ, pelo plugin Prometheus do próprio RabbitMQ (porta 15692). O endpoint padrão `/metrics` soma todas
  as filas; para alertar por fila (por exemplo, a DLQ de cada uma) use `/metrics/detailed` ou `/metrics/per-object`;
- runtime.

## 5. Traces

- **Amostragem em produção** (no Collector): guarda **100% dos traces com erro** e uma parte dos de sucesso (por exemplo
  10%).
- **Atributos:** spans com `execucao_sincronizacao.id`, `atualizacao_em_lote.id`, `crm.objeto` e `crm.job_id` quando
  fizer sentido. Nunca dados pessoais.

## 6. Alertas (Grafana)

Os alertas são criados no Grafana na Fase 5; a última coluna diz desde quando existe a métrica que cada um usa.

| Alerta | Condição sugerida | Métrica disponível |
|---|---|---|
| Sincronização falhando | Qualquer `sincronismo.execucoes{status="falhou"}` na última hora | Fase 5 |
| Sincronização atrasada | Nenhuma execução `concluida` de um objeto há mais de 1 hora (quatro ciclos do job) | Fase 5 |
| Lote com falha | Qualquer `atualizacoes_em_lote{status="falhou"}`; `concluidacomfalhas` acima do normal | Fase 5 |
| DLQ | Qualquer mensagem nova numa fila `<fila>-erros` (métrica por fila do RabbitMQ) | Fase 3 |
| Atualização imediata recusada | `atualizacoes_imediatas{resultado="rejeitado"}` acima do normal (regra nova no Salesforce?) | Fase 2 |
| Exportação falhando | Qualquer `exportacoes{status="falhou"}` | Fase 5 |
| Cota da API do Salesforce | Média de `api_usada / api_limite` no período > 0,8 (o valor não é monotônico entre chamadas) | Fase 2 |
| Token renovado demais | `salesforce.tokens` > 10 por hora (o cache ou a sessão da org estão com problema) | Fase 2 |
| Salesforce lento | p95 de `http.client.request.duration` para o domínio do Salesforce > 5 s em 10 min | Fase 2 |
| Job falhando | Job do Hangfire com falha | Fase 3 |
| API com erro | Taxa de respostas 5xx > 2% em 5 min | Fase 1 |

## 7. Configuração

```csharp
builder.Services.AddOpenTelemetry()
    .ConfigureResource(recurso => recurso.AddService("integrationhub-api"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddNpgsql()
        .AddSource("Wolverine"))
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddMeter("Wolverine")
        .AddMeter(IntegrationHubMetrics.Nome))
    .UseOtlpExporter();

builder.Logging.AddOpenTelemetry(logs =>
{
    logs.IncludeFormattedMessage = true;
    logs.IncludeScopes = true;
});
```

- **Onde fica:** no `DependencyInjection.cs` da Api. O Jobs ainda não registra o OpenTelemetry: hoje ele só sobe com as
  camadas de baixo, sem job, fila nem o conector do Salesforce; a telemetria entra nele na Fase 3, com o serviço
  `integrationhub-jobs` e as fontes do Wolverine e do Hangfire. O Bff registra o serviço `integrationhub-bff`, só com as
  instrumentações de ASP.NET Core, HttpClient e runtime (sem banco nem Wolverine), os logs pelo OpenTelemetry e o filtro
  `Yarp` em `Warning`.
- **Destino:** o endpoint OTLP vem da variável padrão `OTEL_EXPORTER_OTLP_ENDPOINT`, que o Aspire preenche. Sem ela,
  o exportador tenta `localhost:4317` e o processo demora a parar por causa das novas tentativas; nos testes, a variável
  aponta para um coletor simulado.
- **Métricas próprias:** o `AddMeter(IntegrationHubMetrics.Nome)` lê o `Meter` `IntegrationHub`, onde o
  `IntegrationHubMetrics` cria as métricas da [seção 4](#4-métricas-da-aplicação).
- **Subida e banco:** com a persistência do Wolverine, a Api não sobe sem o PostgreSQL (o Wolverine cria o schema
  `wolverine` e registra o nó na subida). Se o banco cair depois, a Api segue no ar: o `/health` responde `Unhealthy`, e
  a `/rest` mostra o PostgreSQL com erro.

## 8. Ambientes

| Ambiente | Destino |
|---|---|
| Desenvolvimento | Dashboard do Aspire (padrão) e, opcionalmente, o container `grafana/otel-lgtm` (Collector, Loki, Tempo, Prometheus e Grafana numa imagem, feita para dev e teste) para montar e testar os painéis |
| Produção | Collector + Loki + Tempo + Prometheus + Grafana auto-hospedados, ou a mesma pilha no Grafana Cloud. A aplicação não muda: só o endpoint OTLP |

**Links no app:** o menu do app mostra os links de `Observabilidade:Links` do Bff (lista de `Nome` e `Url` absoluta
`http` ou `https`, validada na subida), abertos em nova aba, na seção "Ferramentas", depois do Swagger; a URL só chega
pelo `/bff/sessao` a quem tem `hub.admin`. No `Development`, o
`appsettings.Development.json` traz o "Painel do Aspire", e o AppHost troca esse link pela URL de login do painel, que
já entra autenticado ([DESENVOLVIMENTO-LOCAL.md](DESENVOLVIMENTO-LOCAL.md#3-apphost)). Em produção, o link do Grafana
entra em "Ferramentas" pela configuração `Observabilidade:Links` do ambiente (por exemplo, as variáveis
`Observabilidade__Links__0__Nome` e `Observabilidade__Links__0__Url`), sem mudar código. O Grafana de produção usa o
mesmo Keycloak (OAuth genérico): quem entrou no app com `hub.admin` abre o Grafana já autenticado, como Admin, e quem
não tem o papel não entra ([ROADMAP.md](ROADMAP.md#fase-5-endurecimento)).

**Retenção sugerida:** logs por 30 dias, traces por 7 dias e métricas por 90 dias. A definição final fica para a Fase 5.

## 9. Referências

| Tema | Link oficial |
|---|---|
| OpenTelemetry no .NET | [.NET observability with OpenTelemetry](https://learn.microsoft.com/dotnet/core/diagnostics/observability-with-otel) |
| Métricas próprias | [Creating metrics](https://learn.microsoft.com/dotnet/core/diagnostics/metrics-instrumentation), [Gauge&lt;T&gt;](https://learn.microsoft.com/dotnet/api/system.diagnostics.metrics.gauge-1?view=net-10.0) |
| Query string mascarada | [Instrumentação ASP.NET Core](https://github.com/open-telemetry/opentelemetry-dotnet-contrib/blob/main/src/OpenTelemetry.Instrumentation.AspNetCore/README.md), [instrumentação HttpClient](https://github.com/open-telemetry/opentelemetry-dotnet-contrib/blob/main/src/OpenTelemetry.Instrumentation.Http/README.md) |
| Collector | [OpenTelemetry Collector](https://opentelemetry.io/docs/collector/), [configuração](https://opentelemetry.io/docs/collector/configuration/) |
| Grafana | [Loki](https://grafana.com/docs/grafana/latest/datasources/loki/), [Tempo](https://grafana.com/docs/grafana/latest/datasources/tempo/), [Prometheus](https://grafana.com/docs/grafana/latest/datasources/prometheus/), [Alerting](https://grafana.com/docs/grafana/latest/alerting/) |
| Imagem de dev | [grafana/docker-otel-lgtm](https://github.com/grafana/docker-otel-lgtm) (só para dev, demo e teste) |
| Métricas do RabbitMQ | [RabbitMQ Prometheus plugin](https://www.rabbitmq.com/docs/prometheus) |
