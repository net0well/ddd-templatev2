# Jobs (Hangfire)

O Hangfire cuida **só do trabalho por horário** (recorrente ou agendado). O trabalho imediato vai pelas filas do RabbitMQ
([ADR-0008](adr/0008-hangfire-para-trabalho-por-horario.md)).

| Use Hangfire quando... | Use uma fila do RabbitMQ quando... |
|---|---|
| O gatilho é o relógio ("a cada 15 minutos", "todo dia às 3h") | O gatilho é algo que acabou de acontecer (pedido do usuário, passo anterior) |

## 1. Onde roda

| Processo | Papel no Hangfire |
|---|---|
| `IntegrationHub.Jobs` | **Servidor**: executa os jobs e registra os recorrentes na subida |
| `IntegrationHub.Api` | **Painel** em `/hangfire`, protegido por autenticação Basic. Não executa jobs |

Os dois usam o mesmo armazenamento: o PostgreSQL da aplicação, no schema `hangfire` (Hangfire.PostgreSql). As tabelas
são criadas pela própria biblioteca.

## 2. Jobs

| Job | Cron (fuso America/Sao_Paulo) | Requests chamados |
|---|---|---|
| `SincronizarCrmJob` | `*/15 * * * *` | `IniciarSincronizacoesAgendadasRequest`: para contas, contatos e oportunidades, inicia uma `ExecucaoSincronizacao` (`Agendado`) e envia o comando para a fila. Pula o objeto que já tem execução progredindo |
| `AcompanharAtualizacoesEmLoteJob` | `* * * * *` | `AcompanharAtualizacoesEmLoteRequest`: consulta no Salesforce até 50 lotes do Bulk (`EnviadaAoCrm`, ou `Recebida` com job há mais de 1 h) e finaliza os que terminaram. Depois, `ExpirarAtualizacoesNaoEnviadasRequest`: lotes `Recebida` sem job há mais de 1 h viram `Falhou` |
| `ExpirarExportacoesJob` | `0 * * * *` | `ExpirarExportacoesRequest`: apaga o arquivo das exportações vencidas e as marca `Expirada` |

- **Regras de negócio:** em [DOMINIO.md](DOMINIO.md).
- **O job não sincroniza:** o `SincronizarCrmJob` só cria a execução e enfileira; a leitura do Salesforce acontece na
  fila, que tem retry, DLQ e uma mensagem por vez por objeto.
- **Intervalo do sincronismo:** 15 minutos é a proposta inicial. Um intervalo menor deixa a cópia mais atual e custa uma
  chamada à API por objeto a cada execução, mesmo sem mudanças (cerca de 290 chamadas por dia com 15 min).

## 3. Como um job é escrito

**O job é fino, como um controller:** só chama o mediator. A regra fica no handler do `Application`, que também pode
ser testado sozinho.

```csharp
namespace IntegrationHub.Jobs.RecurringJobs;

[DisableConcurrentExecution(timeoutInSeconds: 30)]
[AutomaticRetry(Attempts = 0)]
public sealed class AcompanharAtualizacoesEmLoteJob(IMessageBus bus)
{
    public async Task ExecutarAsync(CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new AcompanharAtualizacoesEmLoteRequest(), cancellationToken);
        await bus.InvokeAsync(new ExpirarAtualizacoesNaoEnviadasRequest(), cancellationToken);
    }
}
```

| Atributo | Por quê |
|---|---|
| `[DisableConcurrentExecution(timeoutInSeconds)]` | Uma execução não começa enquanto a anterior não terminou, mesmo com várias réplicas do `Jobs`. O número é **quanto tempo a nova execução espera pelo bloqueio**, não um tempo máximo de execução: se a anterior ainda estiver rodando ao fim desse tempo, a nova falha (`DistributedLockTimeoutException`) e aparece como falha no painel. Por isso o tempo de espera é menor que o intervalo do job |
| `[AutomaticRetry(Attempts = 0)]` | Job recorrente não precisa de retry: a próxima execução já vem em minutos |

O `CancellationToken` é preenchido pelo Hangfire e cancela o job quando o processo está desligando.

## 4. Registro dos jobs recorrentes

```csharp
namespace IntegrationHub.Jobs.RecurringJobs;

public static class AgendaDeJobs
{
    public static void Registrar(IRecurringJobManager jobs, TimeZoneInfo fuso)
    {
        var opcoes = new RecurringJobOptions { TimeZone = fuso };

        jobs.AddOrUpdate<SincronizarCrmJob>(
            "sincronizar-crm", job => job.ExecutarAsync(CancellationToken.None), "*/15 * * * *", opcoes);

        jobs.AddOrUpdate<AcompanharAtualizacoesEmLoteJob>(
            "acompanhar-atualizacoes-em-lote", job => job.ExecutarAsync(CancellationToken.None), "* * * * *", opcoes);

        jobs.AddOrUpdate<ExpirarExportacoesJob>(
            "expirar-exportacoes", job => job.ExecutarAsync(CancellationToken.None), "0 * * * *", opcoes);
    }
}
```

- `AgendaDeJobs.Registrar` é chamado pelo `UseIntegrationHubJobs()` na subida do `Jobs`.
- `AddOrUpdate` é idempotente: subir de novo só atualiza o agendamento.
- O ID do job é fixo, em kebab-case. Mudar o ID cria outro job, e o antigo precisa ser removido.
- O fuso vem de `Jobs:FusoHorario` (padrão `America/Sao_Paulo`). Sem ele, o Hangfire usa UTC.
- O `CancellationToken.None` do registro é trocado pelo Hangfire, na execução, por um token que cancela quando o processo
  está desligando ou o job é excluído no painel.

## 5. Configuração

**Infrastructure/DependencyInjection.cs (comum à Api e ao Jobs):**

```csharp
public static IServiceCollection AddArmazenamentoHangfire(this IServiceCollection services, IConfiguration configuracao) =>
    services.AddHangfire(hangfire => hangfire
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UsePostgreSqlStorage(
            opcoes => opcoes.UseNpgsqlConnection(configuracao.GetConnectionString("integrationhub-db")),
            new PostgreSqlStorageOptions { SchemaName = SchemaHelper.SchemaHangfire }));
```

**Jobs/DependencyInjection.cs:**

```csharp
builder.Services.AddArmazenamentoHangfire(builder.Configuration);
builder.Services.AddHangfireServer(opcoes => opcoes.WorkerCount = 5);
```

- **Tabelas:** o `Hangfire.PostgreSql` cria o schema `hangfire` na subida (`PrepareSchemaIfNecessary`, ligado por padrão).
  Isso exige que o usuário do banco tenha permissão de criar tabelas nesse schema; em produção, a alternativa é desligar
  a opção e aplicar o script da biblioteca ([ROADMAP.md](ROADMAP.md#decisões-em-aberto)).
- **Atraso:** a fila do Hangfire é consultada a cada 15 s (padrão), o que não afeta jobs por horário.

**Api/DependencyInjection.cs (só o painel):**

```csharp
builder.Services.AddArmazenamentoHangfire(builder.Configuration);

app.UseHangfireDashboard(opcoesPainel.Caminho, new DashboardOptions
{
    Authorization = [new HangfireBasicAuthFilter(opcoesPainel.Usuario, opcoesPainel.Senha)],
    DisplayStorageConnectionString = false
});
```

## 6. Painel com autenticação Basic

```json
"Hangfire": {
  "Dashboard": {
    "Caminho": "/hangfire",
    "Usuario": "admin",
    "Senha": ""
  }
}
```

- **Configuração:** a estrutura fica no `appsettings.json`. A senha **não é versionada**: vem de User Secrets no dev e
  de variável de ambiente ou cofre nos outros ambientes. Com a senha vazia, o painel não sobe.
- **O filtro (`HangfireBasicAuthFilter`):**
  - lê o header `Authorization: Basic ...`;
  - compara usuário e senha em tempo constante (`CryptographicOperations.FixedTimeEquals`);
  - sem credencial válida, responde 401 com `WWW-Authenticate: Basic`.
- **HTTPS obrigatório fora do dev:** o Basic envia a senha em cada requisição.
- **Ordem no pipeline:** o `UseHangfireDashboard` vem depois de `UseAuthentication` e `UseAuthorization`.
- **Sem filtro, só acesso local:** o painel do Hangfire só aceita acesso da própria máquina por padrão; atrás de um proxy
  ou em container, sem o filtro, ele fica bloqueado.
- **Disparo manual:** pelo painel dá para rodar um job recorrente na hora ("Trigger now"), útil para testar o
  sincronismo agendado.

## 7. Boas práticas

- **Job novo:** precisa de motivo de horário. Se o gatilho é um acontecimento, use uma fila.
- **Lotes:** jobs que processam muitos registros usam limite por execução (por exemplo 50 lotes) para não segurar
  conexão nem gastar cota de uma vez.
- **Histórico:** o Hangfire guarda os jobs concluídos por 24 horas (padrão). **Os com falha nunca expiram sozinhos:**
  aparecem no painel e na observabilidade e precisam ser excluídos depois de analisados.
- **Idempotência:** o `[DisableConcurrentExecution]` reduz, mas não garante, a chance de duas execuções ao mesmo tempo.
  Os handlers chamados pelos jobs são idempotentes (rodar duas vezes dá o mesmo resultado).
- **Tempo:** jobs não usam `DateTime.Now`; o handler chamado usa `TimeProvider`.

## 8. Referências

| Tema | Link oficial |
|---|---|
| ASP.NET Core | [Hangfire: ASP.NET Core Applications](https://docs.hangfire.io/en/latest/getting-started/aspnet-core-applications.html) |
| Jobs recorrentes | [Performing Recurrent Tasks](https://docs.hangfire.io/en/latest/background-methods/performing-recurrent-tasks.html), [Upgrading to Hangfire 1.8](https://docs.hangfire.io/en/latest/upgrade-guides/upgrading-to-hangfire-1.8.html) |
| Painel e autorização | [Using Dashboard UI](https://docs.hangfire.io/en/latest/configuration/using-dashboard.html) |
| Concorrência | [Concurrency & Rate Limiting](https://docs.hangfire.io/en/latest/background-processing/throttling.html), [código do DisableConcurrentExecution](https://github.com/HangfireIO/Hangfire/blob/main/src/Hangfire.Core/DisableConcurrentExecutionAttribute.cs) |
| Tentativas | [Dealing with Exceptions](https://docs.hangfire.io/en/latest/background-processing/dealing-with-exceptions.html) |
| `CancellationToken` | [Using Cancellation Tokens](https://docs.hangfire.io/en/latest/background-methods/using-cancellation-tokens.html) |
| Servidor em outro processo | [Placing Processing into Another Process](https://docs.hangfire.io/en/latest/background-processing/placing-processing-into-another-process.html) |
| Expiração do histórico | [Background Methods](https://docs.hangfire.io/en/latest/background-methods/index.html) |
| PostgreSQL | [Hangfire.PostgreSql](https://github.com/hangfire-postgres/Hangfire.PostgreSql), [opções](https://github.com/hangfire-postgres/Hangfire.PostgreSql/blob/master/src/Hangfire.PostgreSql/PostgreSqlStorageOptions.cs) |
