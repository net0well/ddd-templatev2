# Conector Salesforce

Como o IntegrationHub conversa com o Salesforce. As decisões estão nos ADRs
[0018](adr/0018-conectores-um-projeto-por-sistema.md), [0019](adr/0019-consultas-copia-local-ou-na-hora.md),
[0020](adr/0020-sincronismo-incremental-por-systemmodstamp.md), [0021](adr/0021-atualizacoes-rest-e-bulk.md),
[0029](adr/0029-cache-do-token-do-salesforce.md) e [0042](adr/0042-conector-salesforce-sincrono.md). Os fatos sobre o
Salesforce citados aqui foram conferidos na documentação oficial em 03/12/2026 ([seção 16](#16-referências)) e na org de
desenvolvimento ([seções 14](#14-pontos-validados-no-spike-da-fase-0) e [15](#15-pontos-validados-na-fase-2)).

## 1. Como o hub fala com o Salesforce

**Direto, por HTTPS.** O RabbitMQ é interno ao hub; o Salesforce não o enxerga. Na v1 o Salesforce é o único sistema
externo, mas ele continua atrás de ports: o núcleo não sabe que é o Salesforce.

| API do Salesforce | Caminho (a partir do domínio da org) | Usada para | Processo |
|---|---|---|---|
| OAuth 2.0 client credentials | `POST /services/oauth2/token` | Obter o token de acesso | Api (o Jobs a partir da Fase 3) |
| REST: consulta SOQL | `GET /services/data/v68.0/query?q=...` | Consultas na hora (leads, casos, produtos e preços) | Api |
| REST: consulta com excluídos | `GET /services/data/v68.0/queryAll?q=...` | Leitura incremental do sincronismo (Fase 3) | Jobs |
| REST: registro | `PATCH /services/data/v68.0/sobjects/{Objeto}/{id}` | Atualização imediata de um registro | Api |
| REST: sObject Collections | `PATCH /services/data/v68.0/composite/sobjects` | Lote de `atualizacoes-em-lote` (até 2.000 registros, 200 por chamada; Fase 4) | Jobs |
| Bulk API 2.0 (ingest) | `/services/data/v68.0/jobs/ingest/...` | Lote de `atualizacoes-em-massa` (até 10.000 registros; Fase 4) | Jobs |

- **Hoje:** a Api faz as consultas na hora e a atualização imediata; a leitura incremental e os lotes entram nas Fases 3
  e 4.

- **Versão da API:** fica na configuração (`VersaoApi`). A **v68.0** corresponde ao Winter '27 (outubro de 2026).
- **Versão fixa:** o Salesforce oferece o atalho `/services/data/latest`, mas o hub fixa a versão, para uma atualização
  do Salesforce não mudar o comportamento sem aviso.

## 2. Autenticação e cache do token

### Como o Salesforce autentica

- **App no Salesforce:** uma **External Client App** com OAuth, escopo `api` e o fluxo **client credentials**
  habilitado. Desde o **Spring '26**, criar *Connected Apps* novas é restrito, então integrações novas usam External
  Client App.
- **Usuário de execução:** o fluxo roda como um usuário fixo, configurado no app (o "integration user"). É um **usuário
  de integração** com o mínimo de permissões ([SEGURANCA.md](SEGURANCA.md#4-acesso-ao-salesforce)).
- **Pedido do token:** `POST https://<meu-dominio>.my.salesforce.com/services/oauth2/token` com
  `grant_type=client_credentials`, `client_id` e `client_secret`. **Tem de ser o domínio da org:** `login.salesforce.com`
  não é aceito nesse fluxo (responde 400 `invalid_grant`, "request not supported on this domain").
- **Resposta:** `access_token`, `instance_url`, `id`, `token_type`, `scope`, `issued_at` e `signature`. **Não tem
  `expires_in` nem refresh token.**
- **Mesmo token enquanto a sessão vale:** pedir o token de novo devolve o **mesmo** `access_token`. Cada processo que
  registra o conector (hoje só a Api; o Jobs a partir da Fase 3) tem o seu cache e usa a mesma sessão do usuário de
  integração; se ela expira ou é revogada, cada um recebe 401 e renova.
- **Validade:** o token vale pelo tempo de sessão definido, nesta ordem, na política do app, no perfil do usuário ou nas
  configurações de sessão da org (padrão de 2 horas, configurável de 15 minutos a 24 horas). A validade é **renovada a
  cada uso** (cada chamada zera o tempo de inatividade): com o limite de 15 min, um token parado 16 min recebe 401
  `INVALID_SESSION_ID`, e um token usado a cada 10 min continua valendo. Isso vale para o token padrão; se o External
  Client App emitir tokens JWT, a validade passa a ser fixa, e o hub não liga essa opção.
- **Depois do 401:** o pedido de token seguinte devolve um token que funciona, às vezes **com o mesmo valor** do que
  expirou. Por isso o hub nunca compara tokens para saber se mudaram; só descarta o do cache e pede outro.

### Como o hub reaproveita o token

Pedir um token novo a cada chamada desperdiçaria tempo e chamadas. O token fica em **cache em memória** com o
**HybridCache**:

```
SalesforceClient ─► SalesforceIndisponivelHandler ─► SalesforceAutenticacaoHandler ─► token no cache? ── sim ─► Bearer
                                                                                          │ não
                                                                                          └─► pede um token pelo cliente
                                                                                              salesforce-token (uma vez só,
                                                                                              mesmo com chamadas simultâneas)
                                                                                              e guarda por DuracaoDoToken
resposta 401 ─► Warning, descarta o token do cache, pede outro e repete a chamada uma vez, com uma cópia da requisição
```

| Regra | Por quê |
|---|---|
| **Validade no cache configurável** (`DuracaoDoToken`, padrão 50 min) | Sem `expires_in`, o hub usa um tempo menor que a sessão da org. Se a org usar sessão mais curta, reduza o valor |
| **401 renova uma vez** | Cobre sessão encerrada antes do previsto (secret trocado, sessão revogada, sessão ociosa, política mais curta). Um segundo 401 vira erro (500): é problema de credencial ou permissão |
| **HybridCache, não `IMemoryCache`** | Protege contra a "corrida": dez chamadas simultâneas com o cache vazio fazem um único pedido de token |
| **Cache por processo** | Cada processo (e cada réplica) tem o seu cache, com o mesmo token enquanto a sessão vale. O HybridCache usa sozinho qualquer `IDistributedCache` registrado (Redis, por exemplo), então a entrada do token leva `DisableDistributedCache`: ele nunca sai da memória do processo |
| **Nunca no log** | O token e o `client_secret` não aparecem em log, trace nem mensagem de erro |

```csharp
namespace IntegrationHub.Connectors.Salesforce.Authentication;

public sealed class SalesforceTokenProvider(
    IHttpClientFactory fabricaHttp,
    HybridCache cache,
    IOptions<SalesforceOptions> opcoes,
    IIntegrationHubMetrics metricas,
    ILogger<SalesforceTokenProvider> logger) : ISalesforceTokenProvider, IInjectSingleton
{
    private const string ChaveCache = "salesforce:token";

    // Chamadas simultâneas com o cache vazio esperam o mesmo pedido de token.
    public ValueTask<string> ObterAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            ChaveCache,
            PedirTokenAsync,
            new HybridCacheEntryOptions
            {
                Expiration = opcoes.Value.DuracaoDoToken,
                LocalCacheExpiration = opcoes.Value.DuracaoDoToken,
                // O token nunca vai para um cache distribuído, mesmo que um seja registrado no futuro.
                Flags = HybridCacheEntryFlags.DisableDistributedCache
            },
            cancellationToken: cancellationToken);

    public ValueTask DescartarAsync(CancellationToken cancellationToken) =>
        cache.RemoveAsync(ChaveCache, cancellationToken);

    private async ValueTask<string> PedirTokenAsync(CancellationToken cancellationToken)
    {
        var cliente = fabricaHttp.CreateClient(SalesforceOptions.ClienteDeToken);
        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = opcoes.Value.ClientId,
            ["client_secret"] = opcoes.Value.ClientSecret
        });

        metricas.RegistrarTokenSalesforce();
        using var resposta = await cliente.PostAsync("services/oauth2/token", formulario, cancellationToken);

        // Erro de servidor é o Salesforce indisponível; outra resposta fora de 2xx é a credencial recusada. O corpo fica de fora.
        if ((int)resposta.StatusCode >= 500)
            resposta.EnsureSuccessStatusCode();
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException($"O Salesforce recusou a credencial do conector (status {(int)resposta.StatusCode}).");

        var token = await resposta.Content.ReadFromJsonAsync<TokenResposta>(cancellationToken);
        if (token?.AccessToken is not { Length: > 0 } accessToken)
            throw new InvalidOperationException("O Salesforce não devolveu o token de acesso.");

        logger.LogInformation("Token do Salesforce obtido.");
        return accessToken;
    }
}
```

```csharp
namespace IntegrationHub.Connectors.Salesforce.Authentication;

public sealed class SalesforceAutenticacaoHandler(ISalesforceTokenProvider tokens, ILogger<SalesforceAutenticacaoHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var resposta = await EnviarComTokenAsync(request, cancellationToken);
        if (resposta.StatusCode != HttpStatusCode.Unauthorized)
            return resposta;

        // Token recusado antes do previsto (sessão encerrada ou ociosa): descarta o do cache e repete uma vez com um novo.
        resposta.Dispose();
        logger.LogWarning("O Salesforce recusou o token (401); o conector pede outro e repete a chamada.");
        await tokens.DescartarAsync(cancellationToken);
        var copia = await CopiarAsync(request, cancellationToken);

        return await EnviarComTokenAsync(copia, cancellationToken);
    }

    private async Task<HttpResponseMessage> EnviarComTokenAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.ObterAsync(cancellationToken));
        return await base.SendAsync(request, cancellationToken);
    }

    // A repetição sai numa requisição nova, com os mesmos cabeçalhos, opções e corpo da primeira.
    private static async Task<HttpRequestMessage> CopiarAsync(HttpRequestMessage original, CancellationToken cancellationToken)
    {
        var copia = new HttpRequestMessage(original.Method, original.RequestUri)
        {
            Version = original.Version,
            VersionPolicy = original.VersionPolicy
        };
        foreach (var cabecalho in original.Headers)
            copia.Headers.TryAddWithoutValidation(cabecalho.Key, cabecalho.Value);
        foreach (var opcao in original.Options)
            copia.Options.Set(new HttpRequestOptionsKey<object?>(opcao.Key), opcao.Value);

        if (original.Content is not null)
        {
            copia.Content = new ByteArrayContent(await original.Content.ReadAsByteArrayAsync(cancellationToken));
            foreach (var cabecalho in original.Content.Headers)
                copia.Content.Headers.TryAddWithoutValidation(cabecalho.Key, cabecalho.Value);
        }

        return copia;
    }
}
```

- **Token num cliente separado** (`salesforce-token`): sem o handler de autenticação, com a mesma resiliência do
  `SalesforceClient` (10 s por tentativa e 30 s no total; por ser `POST`, não repete). O provedor é singleton, então pede
  o cliente à `IHttpClientFactory` a cada uso, em vez de guardar um (recomendação da Microsoft para singletons).
- **Respostas do pedido de token:**

  | Resposta | O que o provedor faz | Resposta da Api |
  |---|---|---|
  | 2xx com `access_token` | Guarda o token e registra `Information` "Token do Salesforce obtido.", sem o token | (segue a chamada) |
  | Erro de servidor (≥ 500) | `EnsureSuccessStatusCode()`: a `HttpRequestException` chega ao `SalesforceIndisponivelHandler` | 503 `comum.salesforce_indisponivel` |
  | Outra fora de 2xx (credencial errada, app sem o fluxo) | `InvalidOperationException("O Salesforce recusou a credencial do conector (status N).")`, sem o corpo | 500 e `Error` no log |
  | 2xx sem `access_token` | `InvalidOperationException("O Salesforce não devolveu o token de acesso.")` | 500 |
  | Conexão recusada ou tempo esgotado | A exceção chega ao `SalesforceIndisponivelHandler` | 503 |

  Cada pedido soma 1 na métrica `integrationhub.salesforce.tokens`. Nem o token nem o `client_secret` aparecem em log ou
  exceção.
- **Repetição depois do 401:** o handler registra um `Warning` (sem o token), descarta o token do cache, pede outro e
  manda uma **cópia** da requisição, com os mesmos cabeçalhos, opções e corpo (o do `PATCH` também), porque a original já
  foi enviada. Um segundo 401 volta como resposta, e o `SalesforceClient` o traduz em 500.
- **`DelegatingHandler` é transient** e roda num escopo de DI próprio, não no da requisição.

## 3. Ports

| Port | Métodos | Implementado por |
|---|---|---|
| `ICrmLeadPort` | `ListarAsync(nome, status, pular, quantidade)` → `IReadOnlyList<LeadDto>`; `ObterAsync(idCrm)` → `LeadDto?` | `SalesforceLeadAdapter` |
| `ICrmCasoPort` | `ListarAsync(contaIdCrm, status, pular, quantidade)` → `IReadOnlyList<CasoDto>`; `ObterAsync(idCrm)` → `CasoDto?` | `SalesforceCasoAdapter` |
| `ICrmProdutoPort` | `ListarAsync(nome, ativo, pular, quantidade)`, `ObterAsync(idCrm)`; `ListarPrecosAsync(produtoIdCrm)` → `IReadOnlyList<PrecoProdutoDto>?` (nulo quando o produto não existe; vazio quando não tem preço ativo em catálogo ativo) | `SalesforceProdutoAdapter` |
| `ICrmContaPort` | `AtualizarAsync(idCrm, campos)` → `ResultadoAtualizacaoRegistroDto` | `SalesforceContaAdapter` |
| `ICrmContatoPort`, `ICrmOportunidadePort` | O mesmo `AtualizarAsync`, com `CamposContatoDto` e `CamposOportunidadeDto` | `SalesforceContatoAdapter`, `SalesforceOportunidadeAdapter` |

Todos os métodos recebem o `CancellationToken`. O que as Fases 3 e 4 acrescentam:

| Port | O que entra | Fase |
|---|---|---|
| `ICrmContaPort`, `ICrmContatoPort`, `ICrmOportunidadePort` | `ListarAlteradasAsync(desde, depoisDoIdCrm, limite)` → `IReadOnlyList<Dados<Objeto>>` (leitura incremental com `queryAll`) | Fase 3 |
| `ICrmAtualizacaoEmLotePort` | `AtualizarPorCollectionsAsync(objeto, conteudo)`; `CriarJobAsync(objeto)`, `EnviarCsvAsync(jobIdCrm, conteudo)`, `FecharJobAsync(jobIdCrm)`, `AbortarJobAsync(jobIdCrm)`, `ObterSituacaoAsync(jobIdCrm)`, `ObterFalhasAsync(jobIdCrm)`, `ObterNaoProcessadosAsync(jobIdCrm)` (sObject Collections e Bulk API 2.0) | Fase 4 |
| `IFormatadorAtualizacaoEmLote` | `GerarConteudo(registros, via)` (uma sobrecarga por objeto, sem chamada externa) | Fase 4 |

- **Tipos:**
  - o que só é exibido sai como DTO do hub (`LeadDto`, `ProdutoDto`); o que vira entidade sairá como record do domínio
    (`DadosConta`, `FalhaAtualizacao`);
  - nada do formato do Salesforce sai do conector.
- **Leitura:** devolve `null` quando o registro não existe (inclusive o id de outro objeto).
- **Recusa do Salesforce** (registro inexistente, validation rule) é resultado: `ResultadoAtualizacaoRegistroDto` (e,
  nos lotes, `ResultadoCriacaoJobDto` ou `FalhaAtualizacao`).
- **Falha técnica** (rede, tempo esgotado, erro de servidor, cota estourada) é exceção.

## 4. Estrutura e registro

```
IntegrationHub.Connectors.Salesforce/
├─ Adapters/        um adapter por port (IInjectScoped): Lead, Caso, Produto, Conta, Contato e Oportunidade
├─ Authentication/  ISalesforceTokenProvider · SalesforceTokenProvider (IInjectSingleton) · SalesforceAutenticacaoHandler
├─ Http/
│  ├─ SalesforceClient.cs               (HttpClient tipado: query e sobjects, e a tradução das respostas)
│  ├─ SalesforceIndisponivelHandler.cs  (erro de servidor, 429, conexão, tempo, circuito e cota esgotada viram 503)
│  └─ SalesforceUsoApiHandler.cs        (lê o header Sforce-Limit-Info e atualiza as métricas de uso da API)
├─ Options/         SalesforceOptions.cs
├─ Helpers/         SoqlHelper.cs (escape dos valores) · DataHoraHelper.cs (datas do Salesforce, com +0000)
├─ ExternalModels/  formato JSON do Salesforce (RespostaConsulta<T>, LeadRegistro, CaseRegistro, Product2Registro,
│                   PricebookEntryRegistro, AccountCampos, ContactCampos, OpportunityCampos, ErroSalesforce, TokenResposta)
├─ Mappers/         LeadMapper · CasoMapper · ProdutoMapper · ContaMapper · ContatoMapper · OportunidadeMapper
└─ DependencyInjection.cs       (AddSalesforceConnector(configuracao))
```

| O que entra depois | Fase |
|---|---|
| `ListarAlteradasAsync` nos adapters de conta, contato e oportunidade, com o `queryAll` no `SalesforceClient` e o `DataHora` no `SoqlHelper` | Fase 3 |
| Adapter e formatador dos lotes (sObject Collections e Bulk API 2.0) e o CsvHelper | Fase 4 |

```csharp
namespace IntegrationHub.Connectors.Salesforce;

public static class DependencyInjection
{
    public static IServiceCollection AddSalesforceConnector(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddOptions<SalesforceOptions>()
            .Bind(configuracao.GetSection(SalesforceOptions.Secao))
            .ValidateDataAnnotations()
            .Validate<IHostEnvironment>((opcoes, ambiente) => ambiente.IsDevelopment() || EhHttps(opcoes.UrlDoDominio),
                $"{SalesforceOptions.Secao}:{nameof(SalesforceOptions.UrlDoDominio)} deve usar https fora do Development.")
            .ValidateOnStart();

        services.AddHybridCache();
        services.AddTransient<SalesforceIndisponivelHandler>();
        services.AddTransient<SalesforceAutenticacaoHandler>();
        services.AddTransient<SalesforceUsoApiHandler>();

        // O pedido do token sai sem o handler de autenticação, mas com os mesmos limites de tempo.
        services.AddHttpClient(SalesforceOptions.ClienteDeToken, (provedor, cliente) => cliente.BaseAddress = EnderecoRaiz(Opcoes(provedor)))
            .AddStandardResilienceHandler(ConfigurarResiliencia);

        // De fora para dentro: indisponibilidade, autenticação, uso da API e resiliência.
        services.AddHttpClient<SalesforceClient>((provedor, cliente) =>
                cliente.BaseAddress = new Uri(EnderecoRaiz(Opcoes(provedor)), $"services/data/{Opcoes(provedor).VersaoApi}/"))
            .AddHttpMessageHandler<SalesforceIndisponivelHandler>()
            .AddHttpMessageHandler<SalesforceAutenticacaoHandler>()
            .AddHttpMessageHandler<SalesforceUsoApiHandler>()
            .AddStandardResilienceHandler(ConfigurarResiliencia);

        return services.AddInjectableServices(typeof(DependencyInjection).Assembly);
    }

    // Só o GET é repetido: o PATCH e o pedido de token nunca vão duas vezes ao Salesforce.
    private static void ConfigurarResiliencia(HttpStandardResilienceOptions resiliencia)
    {
        resiliencia.Retry.MaxRetryAttempts = 2;
        resiliencia.Retry.DisableForUnsafeHttpMethods();
        resiliencia.AttemptTimeout.Timeout = TimeSpan.FromSeconds(10);
        resiliencia.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(30);
    }

    private static SalesforceOptions Opcoes(IServiceProvider provedor) => provedor.GetRequiredService<IOptions<SalesforceOptions>>().Value;

    private static Uri EnderecoRaiz(SalesforceOptions opcoes) => new($"{opcoes.UrlDoDominio.TrimEnd('/')}/");

    private static bool EhHttps(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
```

```json
"Conectores": {
  "Salesforce": {
    "VersaoApi": "v68.0",
    "DuracaoDoToken": "00:50:00"
  }
}
```

- **Registro só na Api:** `AddSalesforceConnector(builder.Configuration)`, no `DependencyInjection.cs` da Api, que também
  põe os seis `ICrm*Port` no `AlwaysUseServiceLocationFor` do Wolverine e a `AddMeter(IntegrationHubMetrics.Nome)` na
  telemetria. O Jobs mantém a referência ao projeto e volta a registrar o conector na Fase 3, quando o primeiro job usar o
  Salesforce: a validação na subida exigiria as credenciais num processo que não fala com ele.
- **Opções** (`SalesforceOptions`, seção `Conectores:Salesforce`, validadas na subida): `UrlDoDominio` (obrigatória, URL
  absoluta `http` ou `https`; `https` fora do `Development`), `VersaoApi` (formato `v68.0`), `ClientId` e `ClientSecret`
  (obrigatórios, sem padrão) e `DuracaoDoToken` (de 1 min a 23 h, padrão 50 min). A mensagem de cada falha cita a chave
  inteira ("Informe Conectores:Salesforce:ClientSecret."), nunca o valor, e a Api não sobe.
- **Segredos:** `UrlDoDominio`, `ClientId` e `ClientSecret` ficam fora do `appsettings`. Vêm de User Secrets (ou do
  AppHost, no modo WireMock) no dev e do cofre de segredos nos outros ambientes ([seção 12](#12-segredos-e-dados-pessoais)).
- **Pipeline, de fora para dentro:** `SalesforceIndisponivelHandler` → `SalesforceAutenticacaoHandler` →
  `SalesforceUsoApiHandler` → resiliência. A falha do pedido de token (erro de servidor, conexão, tempo) acontece dentro
  do handler de autenticação e chega ao de indisponibilidade como exceção, então vira o mesmo 503.
- **Tempos:** 10 s por tentativa e 30 s no total, nos dois clientes, com o disjuntor padrão da biblioteca. Só o `GET`
  repete, até 2 vezes (erro de servidor, 408, 429 ou tempo esgotado); o `PATCH` e o pedido de token, não. Com o 401, a
  segunda chamada passa de novo pela resiliência: no pior caso, duas janelas de 30 s mais o pedido do token.
- **Resiliência padrão da Microsoft:** sem configuração, o `AddStandardResilienceHandler` repete **todos** os métodos,
  inclusive `POST` e `PATCH`. Por isso o `DisableForUnsafeHttpMethods()` é obrigatório.
- **`SalesforceIndisponivelHandler`:** a `HttpRequestException` (conexão recusada, erro de servidor no token) e a
  `ExecutionRejectedException` do Polly (tempo da tentativa ou total, circuito aberto) viram `Warning` com o método e o
  tipo da exceção; a resposta ≥ 500 ou 429, `Warning` com o status e o método; o 403 com o `errorCode`
  `REQUEST_LIMIT_EXCEEDED`, `Warning` "O Salesforce recusou por limite de uso da API (REQUEST_LIMIT_EXCEEDED)." (o corpo é
  lido em bytes, e o outro 403 volta legível para o cliente). Todos viram
  `ServiceUnavailableException("comum.salesforce_indisponivel", "Não foi possível falar com o Salesforce. Tente de novo em
  alguns minutos.")`. O cancelamento de quem chamou passa sem mudança, e o log nunca leva corpo, SOQL nem endereço.
- **`SalesforceUsoApiHandler`:** lê o `api-usage=N/M` do `Sforce-Limit-Info` (sozinho ou com outros limites, separados
  por `;`) e publica `N` e `M` nas métricas; a resposta sem o cabeçalho (como o 401) ou com outro formato não muda nada.

**Tradução no `SalesforceClient`** (o corpo nunca vai para exceção nem log; da recusa de uma consulta, só o código):

| Chamada | Resposta do Salesforce | No conector | Resposta da Api |
|---|---|---|---|
| Consulta | 200 | Os registros (`records`) | 200 |
| Consulta | 400 (`INVALID_FIELD`, `NUMBER_OUTSIDE_VALID_RANGE`...) | `InvalidOperationException("O Salesforce recusou a consulta (CODIGO).")` | 500 e `Error` |
| Consulta ou `PATCH` | 401 depois da renovação | `InvalidOperationException("O Salesforce recusou o token do conector depois de renová-lo.")` | 500 e `Error` |
| Consulta ou `PATCH` | 403 que não é de cota | `InvalidOperationException("O Salesforce negou a chamada (CODIGO).")` | 500 e `Error` |
| `PATCH` | 2xx (204) | `ResultadoAtualizacaoRegistroDto.Atualizado` | 204 |
| `PATCH` | 404 (`NOT_FOUND`, `ENTITY_IS_DELETED`, `INVALID_CROSS_REFERENCE_KEY`) | `NaoEncontrado`, pelo status | 404 do assunto |
| `PATCH` | 400 | `Recusado("CODIGO: mensagem; CODIGO: mensagem")` | 422 `comum.rejeitado_pelo_crm` |
| Qualquer | Erro de servidor, 429, conexão, tempo, circuito ou 403 de cota | `ServiceUnavailableException` (handler de fora) | 503 e `Warning` |
| Qualquer | Outro status | `InvalidOperationException` com o status | 500 |

## 5. Consultas na hora (SOQL)

Leads, casos e produtos/preços são consultados com SOQL a cada requisição, uma chamada por rota, sem `COUNT()`.

```csharp
namespace IntegrationHub.Connectors.Salesforce.Adapters;

// Campos, filtros e ordem fixos; os valores de quem chama só entram pelo SoqlHelper.
public sealed class SalesforceLeadAdapter(SalesforceClient cliente) : ICrmLeadPort, IInjectScoped
{
    private const string Campos = "Id, Name, Company, Email, Phone, Status, LeadSource, CreatedDate";

    public async Task<IReadOnlyList<LeadDto>> ListarAsync(
        string? nome, string? status, int pular, int quantidade, CancellationToken cancellationToken)
    {
        var filtros = new List<string>();
        if (!string.IsNullOrWhiteSpace(nome))
            filtros.Add($"Name LIKE {SoqlHelper.ComecaCom(nome)}");
        if (!string.IsNullOrWhiteSpace(status))
            filtros.Add($"Status = {SoqlHelper.Texto(status)}");

        var onde = filtros.Count == 0 ? string.Empty : $" WHERE {string.Join(" AND ", filtros)}";
        var soql = $"SELECT {Campos} FROM Lead{onde} ORDER BY Name, Id LIMIT {quantidade} OFFSET {pular}";

        var registros = await cliente.ConsultarAsync<LeadRegistro>(soql, cancellationToken);
        return registros.Select(LeadMapper.ParaDto).ToList();
    }

    public async Task<LeadDto?> ObterAsync(string idCrm, CancellationToken cancellationToken)
    {
        var soql = $"SELECT {Campos} FROM Lead WHERE Id = {SoqlHelper.Texto(idCrm)}";

        var registros = await cliente.ConsultarAsync<LeadRegistro>(soql, cancellationToken);
        return registros.Select(LeadMapper.ParaDto).FirstOrDefault();
    }
}
```

| Adapter | SOQL (os valores entram pelo `SoqlHelper`) |
|---|---|
| `SalesforceLeadAdapter` | `SELECT Id, Name, Company, Email, Phone, Status, LeadSource, CreatedDate FROM Lead [WHERE Name LIKE '<nome>%' AND Status = '<status>'] ORDER BY Name, Id LIMIT <q> OFFSET <p>`; um lead: `... WHERE Id = '<idCrm>'` |
| `SalesforceCasoAdapter` | `SELECT Id, CaseNumber, Subject, Status, Priority, Origin, AccountId, CreatedDate, ClosedDate FROM Case [WHERE AccountId = '<contaIdCrm>' AND Status = '<status>'] ORDER BY CreatedDate DESC, Id DESC LIMIT <q> OFFSET <p>`; nunca a `Description` |
| `SalesforceProdutoAdapter` | `SELECT Id, Name, ProductCode, Family, IsActive FROM Product2 [WHERE Name LIKE '<nome>%' AND IsActive = true] ORDER BY Name, Id LIMIT <q> OFFSET <p>` |
| `SalesforceProdutoAdapter` (preços) | `SELECT Id, (SELECT Id, Pricebook2.Name, UnitPrice, IsActive FROM PricebookEntries WHERE IsActive = true AND Pricebook2.IsActive = true ORDER BY Pricebook2.Name, Id) FROM Product2 WHERE Id = '<idCrm>'`: o produto e os preços numa chamada só; zero registros é produto inexistente (`null`), e `PricebookEntries` nulo é lista vazia |

**Segurança do SOQL** (o SOQL é montado como texto, então estas regras são obrigatórias):

| Regra | Como |
|---|---|
| **Campos fixos** | A lista de campos e a ordenação são constantes do adapter. O cliente da API nunca escolhe campo |
| **Filtros fixos** | Só os filtros que o endpoint oferece (`nome`, `status`, `contaIdCrm`, `ativo`), cada um com o seu operador; filtro vazio ou só com espaços é ignorado |
| **Valores sempre escapados** | Todo valor do usuário passa por `SoqlHelper.Texto` ou `SoqlHelper.ComecaCom`; o booleano, por `SoqlHelper.Booleano` |
| **IDs validados antes** | O validator exige exatamente 18 letras ou dígitos; mesmo assim o ID passa por `SoqlHelper.Texto` |
| **Números formatados pelo hub** | `LIMIT` e `OFFSET` vêm de `int` calculados pelo handler (`tamanhoPagina + 1` e `(pagina − 1) × tamanhoPagina`), nunca de texto do usuário |

```csharp
namespace IntegrationHub.Connectors.Salesforce.Helpers;

// Todo valor que vem de quem chama entra no SOQL por aqui, entre aspas e escapado.
public static class SoqlHelper
{
    public static string Texto(string valor) => $"'{Escapar(valor)}'";

    // No LIKE, % e _ digitados por quem chama também viram texto.
    public static string ComecaCom(string valor) => $"'{Escapar(valor).Replace("%", "\\%").Replace("_", "\\_")}%'";

    public static string Booleano(bool valor) => valor ? "true" : "false";

    // A barra vem primeiro, para não escapar de novo as barras que as outras trocas acrescentam.
    private static string Escapar(string valor) => valor
        .Replace("\\", "\\\\")
        .Replace("'", "\\'")
        .Replace("\"", "\\\"")
        .Replace("\n", "\\n")
        .Replace("\r", "\\r")
        .Replace("\t", "\\t");
}
```

- **Escape comprovado na org:** `Name LIKE 'O\'Brien\\ \"x\"\n\t\%\_%'` é aceito, junto de `OFFSET 2000`.
- **Datas do Salesforce:** `CreatedDate` e `ClosedDate` chegam como `2026-12-14T17:43:58.000+0000`, offset sem
  dois-pontos que o System.Text.Json não lê. Os modelos externos guardam a data como texto, e o `DataHoraHelper` a
  converte (`ParseExact` com `yyyy-MM-dd'T'HH:mm:ss.fffzzz`) para `DateTimeOffset` em UTC; o JSON da Api sai com
  `+00:00`.
- **Campo vazio** no Salesforce (um lead sem e-mail) sai `null` no JSON.
- **Id de outro objeto ou que não existe:** a consulta `WHERE Id =` devolve zero registros, e o handler responde 404; não
  é preciso conferir o prefixo do id antes.
- **Preços em partes:** se a subconsulta vier com `done: false` (centenas de preços ativos num produto), o adapter
  devolve o que veio e registra um `Warning` só com o idCrm do produto e a quantidade recebida.
- **Recusa de uma consulta:** a mensagem do 400 traz o próprio SOQL; por isso só o código do erro vai para a exceção.

**Paginação na hora:**
- O handler pede `tamanhoPagina + 1` registros (`LIMIT`) a partir de `(pagina − 1) × tamanhoPagina` (`OFFSET`). O
  registro a mais só indica que há próxima página. Não há contagem total, que custaria outra chamada.
- O Salesforce aceita `OFFSET` de no máximo **2.000**; acima disso responde `NUMBER_OUTSIDE_VALID_RANGE`. O validator
  recusa essas páginas antes, e o cliente refina os filtros.
- **Página inteira:** com `LIMIT` de até 101 ou um id, a resposta vem inteira (`done: true`), e o cliente não segue o
  `nextRecordsUrl`.
- **Tamanho da URL:** URL e cabeçalhos somados não podem passar de 16.384 bytes. Com campos fixos, o SOQL fica bem
  abaixo disso.

| Situação | Resposta |
|---|---|
| Encontrado (inclusive lista vazia) | 200 |
| Não existe no Salesforce, ou o id é de outro objeto | 404 com o código do assunto (`leads.lead_nao_encontrado`) |
| Salesforce indisponível, lento, com circuito aberto ou com a cota esgotada | 503 `comum.salesforce_indisponivel`: o `SalesforceIndisponivelHandler` traduz a falha em `ServiceUnavailableException`, como o `KeycloakIndisponivelHandler` do `Identity` ([PADROES-API.md](PADROES-API.md#5-erros-problemdetails-rfc-9457)) |
| SOQL recusado (campo sem permissão de leitura, `OFFSET` acima do limite) | 500 `comum.erro_interno`, com o código do erro no log |

## 6. Leitura incremental (sincronismo)

**Fase 3.** O sincronismo pede ao Salesforce só os registros alterados, **incluindo os excluídos** (`queryAll`), em
ordem de `SystemModstamp` e `Id`. O `ListarAlteradasAsync`, o `ConsultarIncluindoExcluidosAsync` e o `SoqlHelper.DataHora`
entram com ele.

```csharp
namespace IntegrationHub.Connectors.Salesforce.Adapters;

public sealed class SalesforceContaAdapter(SalesforceClient cliente) : ICrmContaPort, IInjectScoped
{
    private const string Campos =
        "Id, Name, AccountNumber, Type, Industry, Phone, Website, BillingCity, BillingState, BillingCountry, SystemModstamp, IsDeleted";

    public async Task<IReadOnlyList<DadosConta>> ListarAlteradasAsync(
        DateTimeOffset? desde, string? depoisDoIdCrm, int limite, CancellationToken cancellationToken)
    {
        var filtro = SoqlHelper.FiltroAlteracao(desde, depoisDoIdCrm);
        var soql = $"SELECT {Campos} FROM Account{filtro} ORDER BY SystemModstamp, Id LIMIT {limite}";

        var registros = await cliente.ConsultarIncluindoExcluidosAsync<AccountRegistro>(soql, cancellationToken);
        return registros.Select(ContaMapper.ParaDados).ToList();
    }

    // AtualizarAsync está na seção 7.
}
```

O SOQL gerado em cada momento:

| Momento | SOQL (sem a lista de campos) |
|---|---|
| Primeira execução ou sincronização completa | `FROM Account ORDER BY SystemModstamp, Id LIMIT 2000` |
| Primeira página da incremental | `FROM Account WHERE SystemModstamp >= 2026-12-03T12:55:00Z ORDER BY SystemModstamp, Id LIMIT 2000` |
| Páginas seguintes | `FROM Account WHERE SystemModstamp >= 2026-12-03T13:10:42Z AND (SystemModstamp > 2026-12-03T13:10:42Z OR Id > '001Xx000003DGb2AAG') ORDER BY SystemModstamp, Id LIMIT 2000` |

- **Filtro das páginas seguintes:** equivale a "depois de `(SystemModstamp, Id)`". Fica escrito com um intervalo
  principal em `SystemModstamp` (campo indexado) para o Salesforce usar o índice.
- **A página pode vir em partes:** mesmo com `LIMIT 2000`, o Salesforce pode devolver menos registros com `done: false` e
  um `nextRecordsUrl`. O `SalesforceClient` segue o `nextRecordsUrl` até `done: true` e só então devolve a página.
- **Sem cursor longo:** a página seguinte é uma consulta nova, então nada depende de manter um resultado aberto no
  Salesforce.
- **Mapeamento:** `ContaMapper.ParaDados` converte o `SystemModstamp` (vem como `2026-12-03T13:10:42.000+0000`) para
  `DateTimeOffset` UTC e `IsDeleted` para `ExcluidoNoCrm`.
- **Precisão:** o `SystemModstamp` vem sempre com `.000` (sem milissegundos), por isso o literal até os segundos do
  `SoqlHelper.DataHora` não repete nem perde registros, mesmo com vários registros empatados no mesmo segundo.

## 7. Atualização imediata (um registro)

`PATCH /services/data/v68.0/sobjects/Contact/{id}` com o JSON **só dos campos informados**, uma chamada só, sem ler o
registro antes:

```json
{ "Email": "maria@exemplo.com", "Title": "Gerente de Compras" }
```

```csharp
namespace IntegrationHub.Connectors.Salesforce.Adapters;

public sealed class SalesforceContatoAdapter(SalesforceClient cliente) : ICrmContatoPort, IInjectScoped
{
    public Task<ResultadoAtualizacaoRegistroDto> AtualizarAsync(string idCrm, CamposContatoDto campos, CancellationToken cancellationToken) =>
        cliente.AtualizarAsync("Contact", idCrm, ContatoMapper.ParaSalesforce(campos), cancellationToken);
}
```

| Resposta do Salesforce | `ResultadoAtualizacaoRegistroDto` | Resposta do hub |
|---|---|---|
| 204 | `Atualizado` (`Encontrado: true, Erro: null`) | 204 |
| 404, com `NOT_FOUND` (id de outro objeto), `ENTITY_IS_DELETED` (registro na lixeira, ou apagado de vez há pouco) ou `INVALID_CROSS_REFERENCE_KEY` (id que nunca existiu); o cliente decide pelo status 404, não pelo código | `NaoEncontrado` (`Encontrado: false`) | 404 do assunto |
| 400 com erro de regra (`FIELD_CUSTOM_VALIDATION_EXCEPTION`, `REQUIRED_FIELD_MISSING`, `INVALID_EMAIL_ADDRESS`, `INVALID_FIELD_FOR_INSERT_UPDATE`...) | `Recusado("<código>: <mensagem>; ...")` | 422 "Recusado pelo CRM" (`comum.rejeitado_pelo_crm`), com os erros no `detail` |
| 401 | O handler de autenticação renova o token e repete uma vez; o segundo 401 vira `InvalidOperationException` | 500 |
| 403 `REQUEST_LIMIT_EXCEEDED`, 429, erro de servidor, tempo esgotado, rede | `ServiceUnavailableException` | 503 `comum.salesforce_indisponivel` |

- **Nulo nunca é enviado:** um campo com `null` no JSON (`"Phone": null`) responde 204 e **apaga** o campo no
  Salesforce, o que o guia da REST não descreve. O `SalesforceClient` serializa com `JsonIgnoreCondition.WhenWritingNull`,
  e o mapper (`ContatoMapper.ParaSalesforce`) só preenche os campos informados do `CamposContatoDto`.
- **Nomes dos campos:** os modelos externos (`AccountCampos`, `ContactCampos`, `OpportunityCampos`) levam
  `[JsonPropertyName]` com o nome da API (`Name`, `Phone`, `Website`, `Industry`, `Email`, `Title`, `StageName`, `Amount`,
  `CloseDate`). O `Amount` vai como número, e o `CloseDate` como `yyyy-MM-dd`. O System.Text.Json escreve o `+` do telefone
  como `\u002B`, o que é JSON válido.
- **Id no caminho:** escapado com `Uri.EscapeDataString`, depois de o validator exigir 18 letras ou dígitos.
- **A recusa repete o valor enviado** (`Email: invalid email address: nao-e-um-email`). Por isso a
  `RejeitadoPeloCrmException` tem mensagem fixa, e os erros vão só no `detail` do 422, nunca para o log.
- **Campo sem permissão de edição:** 400 `INVALID_FIELD_FOR_INSERT_UPDATE`, convertido em 422 como os demais erros de
  regra. As picklists padrão `Industry` e `StageName` não são restritas: um valor fora da lista é gravado.
- **Sem repetição:** o `PATCH` não repete por falha; depois de enviado, o handler espera a resposta mesmo se quem chamou
  desistir (até os 30 s) e grava o resultado na auditoria. No tempo esgotado, o Salesforce pode ter aplicado a alteração,
  e repetir o mesmo `PATCH` é seguro.
- **Custo:** 1 chamada à API.

## 8. Lote pequeno: sObject Collections

**Fase 4.** O lote pedido em `POST /api/v1/<objeto>/atualizacoes-em-lote` (até `MaximoDeRegistrosCollections`, 2.000
registros) vai pela API REST síncrona, **até 200 registros por chamada**, cada chamada contando como uma só no limite de
API.

```
PATCH /services/data/v68.0/composite/sobjects
{
  "allOrNone": false,
  "records": [
    { "attributes": { "type": "Contact" }, "id": "003Xx00000AbCdEFGH", "Email": "maria@exemplo.com" },
    { "attributes": { "type": "Contact" }, "id": "003Xx00000AbCdXYZW", "Phone": "+55 11 4000-0000" }
  ]
}
```

```json
[
  { "id": "003Xx00000AbCdEFGH", "success": true, "errors": [] },
  { "success": false, "errors": [ { "statusCode": "ENTITY_IS_DELETED", "message": "entity is deleted", "fields": [] } ] }
]
```

- **`allOrNone: false`:** cada registro é aplicado ou recusado sozinho; as recusas viram `FalhaAtualizacao`.
- **Resultado por posição:** a resposta segue a ordem dos registros enviados. O adapter usa o `IdCrm` do registro
  enviado na mesma posição, porque a falha pode vir sem `id` (é o caso de `ENTITY_IS_DELETED`; a falha de campo sem
  permissão, `INVALID_FIELD_FOR_INSERT_UPDATE`, vem com o `id`).
- **Registro sem `id`:** só ele falha, com `MISSING_ARGUMENT`; os demais são gravados.
- **Conteúdo guardado:** o formatador grava no lote a lista de registros já no formato acima (JSON, só campos
  preenchidos). O adapter divide em grupos de 200 (`Chunk(200)`) e envia um grupo por vez.
- **Custo:** 2.000 registros = 10 chamadas, com o resultado na hora, sem acompanhamento.

## 9. Lote grande: Bulk API 2.0

**Fase 4.** O lote pedido em `POST /api/v1/<objeto>/atualizacoes-em-massa` (até `MaximoDeRegistrosBulk`, 10.000
registros) vai pelo **Bulk API 2.0**, que processa de forma assíncrona e em paralelo no Salesforce. É a via indicada para
lotes acima de 2.000 registros.

### Passo a passo no Salesforce

| Passo | Chamada | Quem |
|---|---|---|
| 1. Criar o job | `POST /jobs/ingest` com `{"object":"Contact","operation":"update","contentType":"CSV","lineEnding":"LF"}`; resposta com `id` e `state: "Open"` | `EnviarAtualizacaoEmLoteHandler` (fila); o `JobIdCrm` é gravado **logo em seguida** |
| 2. Enviar os dados | `PUT /jobs/ingest/{id}/batches` com o CSV (`Content-Type: text/csv`). O hub envia o lote inteiro numa única requisição (decisão do projeto: 10.000 registros cabem com folga nos 150 MB por job) | Mesmo handler |
| 3. Fechar o envio | `PATCH /jobs/ingest/{id}` com `{"state":"UploadComplete"}`; o Salesforce começa a processar | Mesmo handler |
| 4. Acompanhar | `GET /jobs/ingest/{id}`: `state`, `numberRecordsProcessed`, `numberRecordsFailed`, `errorMessage` | `AcompanharAtualizacoesEmLoteHandler` (job do Hangfire, a cada 1 min) |
| 5. Falhas | `GET /jobs/ingest/{id}/failedResults/`: CSV com `"sf__Id","sf__Error"` (entre aspas) e as colunas enviadas | Mesmo handler, se `numberRecordsFailed > 0` |
| 6. Não processados | `GET /jobs/ingest/{id}/unprocessedrecords/`: as colunas enviadas | Mesmo handler, se o job terminou `Failed`. Em job `Aborted` essa chamada responde 500 `UNKNOWN_EXCEPTION` sempre |
| 7. Sucessos | `GET /jobs/ingest/{id}/successfulResults/`: CSV com `"sf__Id","sf__Created"` (entre aspas) e as colunas enviadas; vazio se nada foi processado | Mesmo handler, só se o job terminou `Aborted`, para calcular os não processados ([ADR-0034](adr/0034-nao-processados-de-job-bulk-abortado.md)) |
| Abortar | `PATCH /jobs/ingest/{id}` com `{"state":"Aborted"}` | Usado só para job que ficou `Open` numa tentativa interrompida |

```csharp
namespace IntegrationHub.Application.Commands.AtualizacoesEmLote.EnviarAtualizacaoEmLote;

public sealed class EnviarAtualizacaoEmLoteHandler(
    IAtualizacaoEmLoteQueries atualizacoes,
    ICrmAtualizacaoEmLotePort crm,
    IMessageBus bus)
{
    [NonTransactional]
    public async Task Handle(EnviarAtualizacaoEmLoteCommand command, CancellationToken cancellationToken)
    {
        var lote = await atualizacoes.ObterParaEnvioAsync(command.AtualizacaoEmLoteId, cancellationToken);
        if (lote is null)
            return;

        if (lote.Via == ViaAtualizacao.Collections)
        {
            var falhas = await crm.AtualizarPorCollectionsAsync(lote.Objeto, lote.Conteudo, cancellationToken);
            await bus.InvokeAsync(
                new RegistrarResultadoAtualizacaoEmLoteRequest(lote.Id, lote.TotalRegistros, falhas, Erro: null), cancellationToken);
            return;
        }

        await EnviarPeloBulkAsync(lote, cancellationToken);
    }

    private async Task EnviarPeloBulkAsync(AtualizacaoParaEnvioDto lote, CancellationToken cancellationToken)
    {
        if (lote.JobIdCrm is not null)
        {
            var situacao = await crm.ObterSituacaoAsync(lote.JobIdCrm, cancellationToken);
            if (!situacao.Aberto)
            {
                // A tentativa anterior chegou a fechar o job: só falta registrar, sem criar outro.
                await bus.InvokeAsync(new RegistrarEnvioAtualizacaoEmLoteRequest(lote.Id), cancellationToken);
                return;
            }

            await crm.AbortarJobAsync(lote.JobIdCrm, cancellationToken);
        }

        var criacao = await crm.CriarJobAsync(lote.Objeto, cancellationToken);
        if (criacao.JobIdCrm is null)
        {
            await bus.InvokeAsync(
                new RegistrarResultadoAtualizacaoEmLoteRequest(lote.Id, 0, [], criacao.MotivoRejeicao), cancellationToken);
            return;
        }

        await bus.InvokeAsync(new RegistrarJobAtualizacaoEmLoteRequest(lote.Id, criacao.JobIdCrm), cancellationToken);
        await crm.EnviarCsvAsync(criacao.JobIdCrm, lote.Conteudo, cancellationToken);
        await crm.FecharJobAsync(criacao.JobIdCrm, cancellationToken);
        await bus.InvokeAsync(new RegistrarEnvioAtualizacaoEmLoteRequest(lote.Id), cancellationToken);
    }
}
```

**Por que gravar o `JobIdCrm` antes de enviar:** se o fechamento do job der timeout no hub mas tiver dado certo no
Salesforce, uma nova tentativa que criasse outro job aplicaria os mesmos registros duas vezes (com triggers e fluxos
rodando de novo). Com o `JobIdCrm` gravado, a nova tentativa consulta o job e decide
([DOMINIO.md](DOMINIO.md#envio-interrompido)).

### O CSV

```csharp
namespace IntegrationHub.Connectors.Salesforce.Adapters;

public sealed class SalesforceFormatadorAtualizacaoEmLote : IFormatadorAtualizacaoEmLote, IInjectSingleton
{
    public string GerarConteudo(IReadOnlyList<AtualizacaoContatoDto> registros, ViaAtualizacao via) => via == ViaAtualizacao.Bulk
        ? CsvMapper.Gerar(
            ["Id", "Email", "Phone", "Title"],
            registros.Select(r => new[] { r.IdCrm, r.Campos.Email, r.Campos.Telefone, r.Campos.Cargo }))
        : ColecaoMapper.Gerar("Contact", registros.Select(r => (r.IdCrm, ContatoMapper.ParaSalesforce(r.Campos))));

    // As sobrecargas de Conta e Oportunidade seguem o mesmo formato.
}
```

```
Id,Email,Phone,Title
003Xx00000AbCdEFGH,maria@exemplo.com,,Gerente de Compras
003Xx00000AbCdXYZW,,"+55 11 4000-0000",
```

| Regra do CSV (Bulk API 2.0) | Como o hub cumpre |
|---|---|
| Cabeçalho com o nome da API de cada campo | O mapeamento campo do hub → campo do Salesforce fica só no formatador |
| **Valor vazio não altera o campo** no `update`; `#N/A` apaga | O validator recusa `#N/A` e texto vazio, então o CSV nunca apaga um campo sem querer |
| UTF-8 | `CsvHelper` com UTF-8 |
| Fim de linha igual ao declarado no job (`LF`) | `CsvHelper` configurado com `NewLine = "\n"` (o padrão do CsvHelper 34 é `\r\n`) |
| Aspas quando o valor tem vírgula, aspas ou quebra de linha; aspas internas dobradas; sem espaço antes ou depois das aspas | Padrão do `CsvHelper` (`Quoting = WhenNeeded`) |
| Data `yyyy-MM-dd`; data e hora em ISO 8601 com `Z` ou offset; número com ponto decimal | `InvariantCulture` e formatos fixos no mapper |
| Sem `Id` repetido no mesmo job (o Bulk processa em paralelo e repetidos podem travar ou sobrescrever um ao outro) | O validator recusa `IdCrm` repetido no lote |

### Situação do job → status do lote

| `state` no Salesforce | Situação | O que o hub faz |
|---|---|---|
| `Open` | Recebendo dados | Lote `Recebida` com job: tentativa interrompida, aborta e recria ([DOMINIO.md](DOMINIO.md#envio-interrompido)) |
| `UploadComplete`, `InProgress` | Na fila ou processando | Continua `EnviadaAoCrm` |
| `JobComplete` | Terminou; pode ter falhas por registro | `Concluida` ou `ConcluidaComFalhas` |
| `Failed` | Não terminou; o que já foi aplicado **não é desfeito** | `Falhou`, com `errorMessage`, as falhas e os não processados |
| `Aborted` | Cancelado (de fora do hub; o hub só aborta job `Open` e cria outro) | `Falhou`, com as falhas e os não processados calculados: os `IdsCrm` do lote fora do `successfulResults` e do `failedResults` |

- **Falhas por registro:** o adapter lê o `failedResults` e devolve só `IdCrm` (coluna `Id` enviada) e `Erro`
  (`sf__Error`, no formato `CODIGO:mensagem`). As demais colunas, que podem ter dados pessoais, são descartadas. A
  ordem das linhas não é garantida, por isso tudo é pelo `Id`.
- **Não processados:** só existem em job `Failed` ou `Aborted` e **não aparecem** no `failedResults`. Sem registrá-los,
  o lote esconderia registros que não foram aplicados. Em `Failed` vêm do `unprocessedrecords`; em `Aborted` são
  calculados pelo hub, porque o `unprocessedrecords` responde 500. Viram
  `FalhaAtualizacao(IdCrm, "NAO_PROCESSADO: ...")`.
- **Prazo:** resultados e jobs terminados são apagados pelo Salesforce depois de **7 dias**; um job pode ficar `Open` por
  no máximo **24 horas**. O acompanhamento a cada minuto fica bem dentro disso.
- **Sem aviso de término:** o Salesforce não publica evento de fim de job de ingestão, então o acompanhamento é por
  consulta.
- **Processamento no Salesforce:** ele divide o job em blocos de 10 mil registros; cada bloco tem 5 minutos e até 20
  tentativas antes de o job falhar. O limite de 10 mil registros por lote do hub deixa um bloco só.

### Classificação das respostas do Bulk

| Resposta | Tratamento |
|---|---|
| 2xx | Sucesso |
| 400 ao criar o job (objeto ou campo inválido, sem permissão no objeto) | **Rejeição:** o lote vira `Falhou` com a mensagem; repetir não resolveria |
| 401 | O handler de autenticação renova o token e repete uma vez |
| 403 `REQUEST_LIMIT_EXCEEDED`, 429, 5xx, timeout, rede | **Exceção:** o Wolverine reagenda (1, 5 e 15 min); esgotadas as tentativas, a mensagem vai para a DLQ e o acompanhamento resolve o lote |

## 10. Limites e consumo da API

| Limite do Salesforce | Valor | Como o hub economiza |
|---|---|---|
| Chamadas à API em 24 h (janela móvel), **todas as APIs juntas** (REST, Collections e Bulk) | Developer Edition: 15.000. Enterprise: 100.000 + 1.000 por licença. Unlimited e Performance: 100.000 + 5.000 por licença | Token em cache; leitura só do que mudou; páginas de 2.000; consultas de contas, contatos e oportunidades na cópia local; Collections em grupos de 200; Bulk para volume |
| Requisições longas simultâneas | Developer Edition: 5 requisições de 20 s ou mais ao mesmo tempo; produção e sandbox: 25. Acima disso, o Salesforce também responde `REQUEST_LIMIT_EXCEEDED` | Filas com paralelismo baixo |
| Bulk API 2.0 | 150 MB por job (após base64; até 100 MB de CSV); 150 milhões de registros e 15.000 blocos de processamento em 24 h, divididos com o Bulk API 1.0 (só jobs de ingestão consomem blocos) | Lote em massa limitado a 10 mil registros (um bloco) |
| `OFFSET` | No máximo 2.000 | Validator recusa páginas além do limite |
| Resultados de consulta (`nextRecordsUrl`) | Disponíveis por 2 dias | Paginação por chave; o `nextRecordsUrl` só é seguido dentro da mesma página |
| URL + cabeçalhos | 16.384 bytes | Campos fixos no SOQL |

**Custo aproximado:**

| Operação | Chamadas |
|---|---|
| Sincronismo de um objeto sem mudanças | 1 (a página vem vazia) |
| Carga inicial ou sincronização completa | 1 a cada 2.000 registros |
| Consulta na hora | 1 |
| Atualização imediata | 1 |
| Lote por Collections | 1 a cada 200 registros |
| Lote por Bulk | 3 no envio, mais 1 por minuto enquanto o Salesforce processa, mais 1 ou 2 no fim |

**Uso medido:** as respostas REST trazem o header `Sforce-Limit-Info: api-usage=18/15000`, às vezes seguido de outras
partes (`; api-bursts=1/750`). O `SalesforceUsoApiHandler` lê só a parte `api-usage` e atualiza as métricas
`integrationhub.salesforce.api_usada` e `integrationhub.salesforce.api_limite`, com alerta em 80%
([OBSERVABILIDADE.md](OBSERVABILIDADE.md#6-alertas-grafana)). O número não é monotônico: chamadas seguidas podem ser
atendidas por servidores diferentes e devolver valores menores que o anterior (na org de desenvolvimento, de
`api-usage=1/15000` a `4/15000` na mesma execução). A métrica guarda o último valor; o alerta olha a média do período.

## 11. Resiliência

| Camada | Ferramenta | Para quê |
|---|---|---|
| 1. Chamada HTTP | Polly (`AddStandardResilienceHandler`) | Até 2 repetições só em `GET`, 10 s por tentativa, 30 s no total e circuit breaker |
| 2. Mensagem (Fase 3) | Políticas de erro do Wolverine | Reagendar e mandar para a DLQ quando esgotar |
| 3. Fila (Fase 3) | Circuit breaker no consumidor | Pausar as filas que chamam o Salesforce quando a taxa de falhas passa do limite |

- **Não multiplicar tentativas:** o Polly não repete `POST`, `PUT` nem `PATCH`; quem repete o envio é o Wolverine, e o
  envio foi desenhado para poder ser repetido ([seção 9](#9-lote-grande-bulk-api-20)).
- **Requisição síncrona** (consulta na hora, atualização imediata): só a camada 1. Se falhar, a Api responde 503
  `comum.salesforce_indisponivel` e o cliente tenta depois.
- **Políticas do Wolverine só nos `Command`:** elas valem também para o `InvokeAsync` local; na Fase 3, uma política de
  repetição registrada para todas as mensagens repetiria o `PATCH`. Por isso entram só nos `Command` de fila.

## 12. Segredos e dados pessoais

- **Credenciais:** `Conectores:Salesforce:ClientId` e `Conectores:Salesforce:ClientSecret`, vindos de User Secrets no
  dev e do cofre de segredos nos outros ambientes. Hoje só a Api as tem; o Jobs, a partir da Fase 3, quando registrar o
  conector. O AppHost passa as credenciais do WireMock só para a Api.
- **Token:** só na memória do processo (HybridCache com `DisableDistributedCache`).
- **Logs:**
  - nunca registram o token, o `ClientSecret`, o SOQL com valores, o CSV, o JSON enviado nem o corpo das respostas;
  - de `Information` para cima, nenhum dado pessoal: nem o filtro `nome`, nem os valores do `PATCH`, nem os campos dos
    leads e dos casos, inclusive quando o Wolverine escreve a mensagem que falhou (os `Request` e DTOs com esses dados
    sobrescrevem o `ToString()`);
  - a instrumentação HTTP do OpenTelemetry e os logs do `IHttpClientFactory` mascaram os valores da query string (onde
    vai o SOQL) por padrão; o hub nunca desliga essa máscara. Só no dev local o Aspire define, nos projetos que sobe, as
    variáveis `OTEL_DOTNET_EXPERIMENTAL_ASPNETCORE_DISABLE_URL_QUERY_REDACTION` e
    `OTEL_DOTNET_EXPERIMENTAL_HTTPCLIENT_DISABLE_URL_QUERY_REDACTION`, e o painel dele mostra a URL inteira; o deploy não
    leva essas variáveis.
- **Conteúdo do lote:** apagado da `AtualizacaoEmLote` assim que o lote é enviado ou finalizado. Só os `IdsCrm`, sem
  outros campos, ficam até a finalização ([ADR-0034](adr/0034-nao-processados-de-job-bulk-abortado.md)).

## 13. Como evoluir

| Necessidade | Passos |
|---|---|
| Sincronizar outro objeto | Receita em [GUIA-DE-IMPLEMENTACAO.md](GUIA-DE-IMPLEMENTACAO.md) |
| Atualizar outro objeto | `Campos<Objeto>Dto`, mapper, sobrecarga no formatador, `AtualizarAsync` no port, endpoints e validators |
| Limpar campo | Valor explícito de limpeza no DTO; `null` no JSON (REST) e `#N/A` no CSV (Bulk) |
| Criar registros (`insert`/`upsert`) | `POST /composite/sobjects` e operação `upsert` no Bulk, com um campo de ID externo no Salesforce |
| Evitar sobrescrever alteração mais nova | Cabeçalho condicional `If-Unmodified-Since` na atualização imediata |
| Carga inicial muito grande | Bulk API 2.0 Query (`/jobs/query`, operação `queryAll`) no adapter, sem mudar o port |
| Outro sistema externo | Novo projeto `IntegrationHub.Connectors.<Sistema>`, referenciando só o `Application`; registrado em cada processo que o usa |

## 14. Pontos validados no spike da Fase 0

Validados na org Developer Edition, API v68.0, como o usuário de integração (client credentials), com dados fictícios.

- [x] **Token:** campos `access_token`, `instance_url`, `id`, `token_type`, `scope`, `issued_at` e `signature`, sem
      `expires_in` nem refresh token; `login.salesforce.com` responde 400 `invalid_grant`; pedidos seguidos devolvem o
      mesmo token enquanto a sessão vale; com o limite de sessão da External Client App em 15 min, o token parado
      16 min recebe 401 `INVALID_SESSION_ID`, e o usado a cada 10 min por 30 min recebe 200 em todas as chamadas;
      depois do 401, o token novo pode ter o mesmo valor do que expirou.
- [x] **`queryAll` com paginação por chave:** de 2 em 2, com `SystemModstamp >= x AND (SystemModstamp > x OR Id > y)` e
      `ORDER BY SystemModstamp, Id`, a junção das páginas é igual à consulta única, sem perder nem repetir,
      inclusive com 4 contas empatadas no mesmo `SystemModstamp`; a conta na lixeira vem com `IsDeleted = true` e o
      `query` não a traz.
- [x] **Precisão do `SystemModstamp`:** formato `yyyy-MM-ddTHH:mm:ss.fff+0000`, sempre com `.000` nos 25 registros
      lidos; o literal até os segundos (`2026-12-09T16:22:11Z`) é aceito, e o com milissegundos também.
- [x] **`PATCH` de um registro:** 204 sem corpo; `"Phone": null` responde 204 e apaga o campo; conta na lixeira e
      contato apagado de vez (lixeira esvaziada) respondem 404 `ENTITY_IS_DELETED`; Id que nunca existiu responde 404
      `INVALID_CROSS_REFERENCE_KEY` (`NOT_FOUND` não apareceu); campo sem permissão responde 400
      `INVALID_FIELD_FOR_INSERT_UPDATE`.
- [x] **sObject Collections:** resultados na ordem do pedido; só o item com problema falha; item sem `id` falha com
      `MISSING_ARGUMENT`; item na lixeira falha com `ENTITY_IS_DELETED` e `id: null`.
- [x] **Bulk API 2.0:** `Open` ao criar com CSV e `LF`; job de 5 linhas com 1 Id inexistente termina `JobComplete` com 5
      processados e 1 falha; `failedResults` com `"sf__Id","sf__Error",Id,Title`; job com coluna inexistente termina
      `Failed` ("InvalidBatch : Field name not found") e o `unprocessedrecords` devolve as linhas; job abortado fica
      `Aborted`, e o `unprocessedrecords` dele responde 500 `UNKNOWN_EXCEPTION` sempre
      ([ADR-0034](adr/0034-nao-processados-de-job-bulk-abortado.md)); num job abortado depois do `UploadComplete`, o
      `successfulResults` e o `failedResults` respondem 200.
- [x] **Consumo:** o spike inteiro, somando as execuções únicas (gravação dos mapeamentos e medição de sessão), gasta
      perto de 130 chamadas a `/services/data`, abaixo do limite de 200 por execução definido para o spike e longe das
      15 mil por 24 h da Developer Edition. O pedido de token e o `userinfo` não são `/services/data`. O cabeçalho
      `Sforce-Limit-Info` não serve para medir chamada a chamada: o número dele não muda a cada chamada.

## 15. Pontos validados na Fase 2

Conferidos na org Developer Edition, API v68.0, com o usuário de integração, antes das consultas na hora e da
atualização imediata: 1 pedido de token e 24 chamadas a `/services/data`.

- [x] **Token:** a resposta não traz `expires_in`, como no spike da Fase 0.
- [x] **Tamanhos do `PATCH`** (descrição dos objetos): conta com `Name` 255, `Phone` 40, `Website` 255 e `Industry` 255
      (picklist); contato com `Email` 80, `Phone` 40 e `Title` 128; oportunidade com `StageName` 255 (picklist),
      `Amount` (moeda, 18 dígitos com 2 casas) e `CloseDate` (data). `Industry` e `StageName` vêm sem
      `restrictedPicklist`, e o Salesforce não deixa restringir esses campos padrão.
- [x] **SOQL de Lead:** `LIKE 'lara%'` não diferencia maiúsculas; `Status` compara com o valor da API
      (`Open - Not Contacted`); `ORDER BY Name` ordena pelo nome como exibido (nome antes do sobrenome).
- [x] **Escape e limite:** o `LIKE` com `\'`, `\\`, `\"`, `\n`, `\t`, `\%` e `\_` é aceito com `OFFSET 2000`;
      `OFFSET 2001` responde 400 `NUMBER_OUTSIDE_VALID_RANGE`.
- [x] **Id de outro objeto ou inexistente:** `WHERE Id =` responde 200 com zero registros (também na consulta de preços
      com subconsulta); o `PATCH` com o id de outro objeto responde 404 `NOT_FOUND`.
- [x] **Recusa real:** o `PATCH` com `Email` inválido responde 400 `INVALID_EMAIL_ADDRESS`, com o valor enviado na
      mensagem.
- [x] **400 numa consulta:** a mensagem traz o texto do SOQL; o campo sem permissão de leitura dá `INVALID_FIELD`. Por
      isso o usuário de integração precisa de leitura nos campos lidos de `Case` e `Product2`
      ([SEGURANCA.md](SEGURANCA.md#4-acesso-ao-salesforce)).
- [x] **401:** `INVALID_SESSION_ID`, sem o cabeçalho `Sforce-Limit-Info`.
- [x] **Datas:** `CreatedDate` vem como `2026-12-09T16:21:33.000+0000`, que o System.Text.Json não lê sem o
      `DataHoraHelper`.
- [x] **`Sforce-Limit-Info`:** variou entre `api-usage=1/15000` e `4/15000` na mesma execução, sem crescer a cada
      chamada.
- [ ] **Não provocados:** o 403 `REQUEST_LIMIT_EXCEEDED`, o erro de servidor, o `done: false` na subconsulta de preços e
      uma validation rule (a org não tem): seguem o formato da documentação e do erro gravado, nos testes com o WireMock.

## 16. Referências

| Tema | Link oficial |
|---|---|
| Client credentials (pedido e resposta do token, domínio obrigatório) | [OAuth 2.0 Client Credentials Flow](https://help.salesforce.com/s/articleView?id=xcloud.remoteaccess_oauth_client_credentials_flow.htm&type=5) |
| External Client Apps | [External Client Apps](https://help.salesforce.com/s/articleView?id=xcloud.external_client_apps.htm&type=5) |
| Restrição de Connected Apps (Spring '26) | [REST API: OAuth and Connected Apps](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/intro_oauth_and_connected_apps.htm) |
| Validade da sessão | [Manage Session Policies](https://help.salesforce.com/s/articleView?id=xcloud.connected_app_manage_session_policies.htm&type=5) |
| Consulta, `queryAll` e `nextRecordsUrl` | [Query](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/resources_query.htm), [QueryAll](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/resources_queryall.htm) |
| Tamanho do lote de resultados | [Query Options Header](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/headers_queryoptions.htm) |
| `OFFSET` | [SOQL OFFSET](https://developer.salesforce.com/docs/atlas.en-us.soql_sosl.meta/soql_sosl/sforce_api_calls_soql_select_offset.htm) |
| Datas no SOQL | [Date Formats and Date Literals](https://developer.salesforce.com/docs/atlas.en-us.soql_sosl.meta/soql_sosl/sforce_api_calls_soql_select_dateformats.htm) |
| Escape de texto no SOQL | [Quoted String Escape Sequences](https://developer.salesforce.com/docs/atlas.en-us.soql_sosl.meta/soql_sosl/sforce_api_calls_soql_select_quotedstringescapes.htm) |
| `SystemModstamp` e campos de sistema | [System Fields](https://developer.salesforce.com/docs/atlas.en-us.object_reference.meta/object_reference/system_fields.htm) |
| Atualizar um registro | [Update a Record](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/dome_update_fields.htm) |
| sObject Collections | [sObject Collections](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/resources_composite_sobjects_collections.htm) |
| Bulk API 2.0 (guia, quando usar) | [Bulk API 2.0 and Bulk API Developer Guide](https://developer.salesforce.com/docs/platform/api-asynch/guide/asynch-api-intro.html) |
| Preparar o CSV | [Prepare CSV Files](https://developer.salesforce.com/docs/platform/api-asynch/guide/datafiles-prepare-csv.html) |
| Estados do job | [Job States](https://developer.salesforce.com/docs/platform/api-asynch/guide/bulk-api-2-job-states.html) |
| Resultados com falha | [Get Job Failed Record Results](https://developer.salesforce.com/docs/platform/api-asynch/guide/get-job-failed-results.html) |
| Resultados com sucesso e não processados | [Get Job Successful Record Results](https://developer.salesforce.com/docs/platform/api-asynch/guide/get-job-successful-results.html), [Get Job Unprocessed Record Results](https://developer.salesforce.com/docs/platform/api-asynch/guide/get-job-unprocessed-results.html) |
| Limites de API e do Bulk | [Limites de API](https://developer.salesforce.com/docs/platform/salesforce-app-limits-cheatsheet/guide/salesforce-app-limits-platform-api.html), [limites do Bulk API](https://developer.salesforce.com/docs/platform/salesforce-app-limits-cheatsheet/guide/salesforce-app-limits-platform-bulkapi.html) |
| Header de uso da API | [Limit Info Header](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/headers_api_usage.htm) |
| Códigos de erro (401, 403 `REQUEST_LIMIT_EXCEEDED`) | [Status Codes and Error Responses](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/errorcodes.htm) |
| HybridCache e `HybridCacheEntryFlags` | [HybridCache no ASP.NET Core](https://learn.microsoft.com/aspnet/core/performance/caching/hybrid?view=aspnetcore-10.0), [HybridCacheEntryFlags](https://learn.microsoft.com/dotnet/api/microsoft.extensions.caching.hybrid.hybridcacheentryflags?view=net-10.0) |
| `IHttpClientFactory`, `DelegatingHandler` e singletons | [HTTP requests with IHttpClientFactory](https://learn.microsoft.com/aspnet/core/fundamentals/http-requests?view=aspnetcore-10.0), [Use the IHttpClientFactory](https://learn.microsoft.com/dotnet/core/extensions/httpclient-factory) |
| Resiliência HTTP | [Build resilient HTTP apps](https://learn.microsoft.com/dotnet/core/resilience/http-resilience) |
| CsvHelper 34 | [CsvHelper: Writing](https://joshclose.github.io/CsvHelper/writing.html) |

A lista completa está em [REFERENCIAS.md](REFERENCIAS.md).
