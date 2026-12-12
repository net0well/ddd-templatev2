# Conector Salesforce

Como o IntegrationHub conversa com o Salesforce. As decisões estão nos ADRs
[0018](adr/0018-conectores-um-projeto-por-sistema.md), [0019](adr/0019-consultas-copia-local-ou-na-hora.md),
[0020](adr/0020-sincronismo-incremental-por-systemmodstamp.md), [0021](adr/0021-atualizacoes-rest-e-bulk.md) e
[0029](adr/0029-cache-do-token-do-salesforce.md). Os fatos sobre o Salesforce citados aqui foram conferidos na
documentação oficial em 03/12/2026 ([seção 15](#15-referências)).

## 1. Como o hub fala com o Salesforce

**Direto, por HTTPS.** O RabbitMQ é interno ao hub; o Salesforce não o enxerga. Na v1 o Salesforce é o único sistema
externo, mas ele continua atrás de ports: o núcleo não sabe que é o Salesforce.

| API do Salesforce | Caminho (a partir do domínio da org) | Usada para | Processo |
|---|---|---|---|
| OAuth 2.0 client credentials | `POST /services/oauth2/token` | Obter o token de acesso | Api e Jobs |
| REST: consulta SOQL | `GET /services/data/v68.0/query?q=...` | Consultas na hora (leads, casos, produtos e preços) | Api |
| REST: consulta com excluídos | `GET /services/data/v68.0/queryAll?q=...` | Leitura incremental do sincronismo | Jobs |
| REST: registro | `PATCH /services/data/v68.0/sobjects/{Objeto}/{id}` | Atualização imediata de um registro | Api |
| REST: sObject Collections | `PATCH /services/data/v68.0/composite/sobjects` | Lote de `atualizacoes-em-lote` (até 2.000 registros, 200 por chamada) | Jobs |
| Bulk API 2.0 (ingest) | `/services/data/v68.0/jobs/ingest/...` | Lote de `atualizacoes-em-massa` (até 10.000 registros) | Jobs |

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
- **Mesmo token enquanto a sessão vale:** pedir o token de novo devolve o **mesmo** `access_token`. A Api e o Jobs, cada
  um com o seu cache, usam a mesma sessão do usuário de integração; se ela expira ou é revogada, os dois recebem 401 e
  renovam.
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
SalesforceClient ─► SalesforceAutenticacaoHandler ─► token no cache? ── sim ─► chama a API com Bearer
                                                         │ não
                                                         └─► pede um token (uma vez só, mesmo com várias chamadas simultâneas)
                                                             e guarda por DuracaoDoToken (50 min)
resposta 401 ─► descarta o token do cache, pede outro e repete a chamada uma vez
```

| Regra | Por quê |
|---|---|
| **Validade no cache configurável** (`DuracaoDoToken`, padrão 50 min) | Sem `expires_in`, o hub usa um tempo menor que a sessão da org. Se a org usar sessão mais curta, reduza o valor |
| **401 renova uma vez** | Cobre sessão encerrada antes do previsto (secret trocado, sessão revogada, política mais curta). Um segundo 401 vira erro: é problema de credencial ou permissão |
| **HybridCache, não `IMemoryCache`** | Protege contra a "corrida": dez chamadas simultâneas com o cache vazio fazem um único pedido de token |
| **Cache por processo** | A Api e o Jobs (e cada réplica) têm o seu cache, com o mesmo token enquanto a sessão vale. O HybridCache usa sozinho qualquer `IDistributedCache` registrado (Redis, por exemplo), então a entrada do token leva `DisableDistributedCache`: ele nunca sai da memória do processo |
| **Nunca no log** | O token e o `client_secret` não aparecem em log, trace nem mensagem de erro |

```csharp
namespace IntegrationHub.Connectors.Salesforce.Authentication;

public sealed class SalesforceTokenProvider(
    IHttpClientFactory fabricaHttp,
    HybridCache cache,
    IOptions<SalesforceOptions> opcoes) : ISalesforceTokenProvider, IInjectSingleton
{
    private const string ChaveCache = "salesforce:token";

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
        var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = opcoes.Value.ClientId,
            ["client_secret"] = opcoes.Value.ClientSecret
        });

        var resposta = await cliente.PostAsync("services/oauth2/token", formulario, cancellationToken);
        resposta.EnsureSuccessStatusCode();

        var token = await resposta.Content.ReadFromJsonAsync<TokenResposta>(cancellationToken);
        return token?.AccessToken ?? throw new InvalidOperationException("O Salesforce não devolveu o token de acesso.");
    }
}
```

```csharp
namespace IntegrationHub.Connectors.Salesforce.Authentication;

public sealed class SalesforceAutenticacaoHandler(ISalesforceTokenProvider tokens) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var resposta = await EnviarComTokenAsync(request, cancellationToken);
        if (resposta.StatusCode != HttpStatusCode.Unauthorized)
            return resposta;

        // Sessão encerrada antes do previsto: descarta o token do cache e repete uma vez com um novo.
        resposta.Dispose();
        await tokens.DescartarAsync(cancellationToken);
        return await EnviarComTokenAsync(request, cancellationToken);
    }

    private async Task<HttpResponseMessage> EnviarComTokenAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.ObterAsync(cancellationToken));
        return await base.SendAsync(request, cancellationToken);
    }
}
```

- **Token num cliente separado:** o pedido do token usa um `HttpClient` nomeado próprio, sem o handler de autenticação.
  O provedor é singleton, então pede o cliente à `IHttpClientFactory` a cada uso, em vez de guardar um (recomendação da
  Microsoft para singletons).
- **Repetir a mesma requisição** dentro do handler funciona porque o conteúdo enviado é sempre texto em memória (JSON ou
  CSV).
- **`DelegatingHandler` é transient** e roda num escopo de DI próprio, não no da requisição.

## 3. Ports

| Port | Métodos | Implementado por |
|---|---|---|
| `ICrmContaPort` | `ListarAlteradasAsync(desde, depoisDoIdCrm, limite)` → `IReadOnlyList<DadosConta>`; `AtualizarAsync(idCrm, campos)` → `ResultadoAtualizacaoRegistroDto` | `SalesforceContaAdapter` |
| `ICrmContatoPort`, `ICrmOportunidadePort` | Os mesmos dois métodos, com `DadosContato`/`CamposContatoDto` e `DadosOportunidade`/`CamposOportunidadeDto` | `SalesforceContatoAdapter`, `SalesforceOportunidadeAdapter` |
| `ICrmLeadPort` | `ListarAsync(nome, status, pular, quantidade)`, `ObterAsync(idCrm)` | `SalesforceLeadAdapter` |
| `ICrmCasoPort` | `ListarAsync(contaIdCrm, status, pular, quantidade)`, `ObterAsync(idCrm)` | `SalesforceCasoAdapter` |
| `ICrmProdutoPort` | `ListarAsync(nome, ativo, pular, quantidade)`, `ObterAsync(idCrm)`, `ListarPrecosAsync(produtoIdCrm)` | `SalesforceProdutoAdapter` |
| `ICrmAtualizacaoEmLotePort` | `AtualizarPorCollectionsAsync(objeto, conteudo)`; `CriarJobAsync(objeto)`, `EnviarCsvAsync(jobIdCrm, conteudo)`, `FecharJobAsync(jobIdCrm)`, `AbortarJobAsync(jobIdCrm)`, `ObterSituacaoAsync(jobIdCrm)`, `ObterFalhasAsync(jobIdCrm)`, `ObterNaoProcessadosAsync(jobIdCrm)` | `SalesforceAtualizacaoEmLoteAdapter` |
| `IFormatadorAtualizacaoEmLote` | `GerarConteudo(registros, via)` (uma sobrecarga por objeto, sem chamada externa) | `SalesforceFormatadorAtualizacaoEmLote` |

- **Tipos:**
  - o que vira entidade sai como record do domínio (`DadosConta`, `FalhaAtualizacao`);
  - o que só é exibido sai como DTO do hub (`LeadDto`, `ProdutoDto`);
  - nada do formato do Salesforce sai do conector.
- **Leitura:** devolve `null` quando o registro não existe.
- **Recusa do Salesforce** (registro inexistente, validation rule) é resultado: `ResultadoAtualizacaoRegistroDto`,
  `ResultadoCriacaoJobDto` ou `FalhaAtualizacao`.
- **Falha técnica** (rede, timeout, 5xx, cota estourada) é exceção.

## 4. Estrutura e registro

```
IntegrationHub.Connectors.Salesforce/
├─ Adapters/        um adapter por port (IInjectScoped), mais o formatador (IInjectSingleton)
├─ Authentication/  ISalesforceTokenProvider · SalesforceTokenProvider · SalesforceAutenticacaoHandler
├─ Http/
│  ├─ SalesforceClient.cs          (HttpClient tipado: query, queryAll, sobjects, composite/sobjects e Bulk API)
│  └─ SalesforceUsoDaApiHandler.cs (lê o header Sforce-Limit-Info e atualiza a métrica de uso da API)
├─ Options/         SalesforceOptions.cs
├─ Helpers/         SoqlHelper.cs  (escape de valores, formato de datas e filtro da leitura incremental)
├─ ExternalModels/  formato JSON do Salesforce (AccountRegistro, RespostaConsulta<T>, ResultadoColecao, JobIngest...)
├─ Mappers/         ContaMapper · ContatoMapper · OportunidadeMapper · LeadMapper · ... · CsvMapper · ColecaoMapper
└─ DependencyInjection.cs       (AddSalesforceConnector)
```

```csharp
namespace IntegrationHub.Connectors.Salesforce;

public static class DependencyInjection
{
    public static IServiceCollection AddSalesforceConnector(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddOptions<SalesforceOptions>()
            .Bind(configuracao.GetSection("Conectores:Salesforce"))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHybridCache();
        services.AddTransient<SalesforceAutenticacaoHandler>();
        services.AddTransient<SalesforceUsoDaApiHandler>();

        services.AddHttpClient(SalesforceOptions.ClienteDeToken, ConfigurarEndereco);

        services.AddHttpClient<SalesforceClient>(ConfigurarEndereco)
            .AddHttpMessageHandler<SalesforceAutenticacaoHandler>()
            .AddHttpMessageHandler<SalesforceUsoDaApiHandler>()
            .AddStandardResilienceHandler(resiliencia =>
            {
                resiliencia.Retry.MaxRetryAttempts = 2;
                resiliencia.Retry.DisableForUnsafeHttpMethods();
                resiliencia.AttemptTimeout.Timeout = TimeSpan.FromSeconds(30);
                resiliencia.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(90);
            });

        services.AddInjectableServices(typeof(DependencyInjection).Assembly);

        return services;
    }

    private static void ConfigurarEndereco(IServiceProvider provedor, HttpClient cliente) =>
        cliente.BaseAddress = new Uri(provedor.GetRequiredService<IOptions<SalesforceOptions>>().Value.UrlDoDominio);
}
```

```json
"Conectores": {
  "Salesforce": {
    "UrlDoDominio": "https://minhaempresa.my.salesforce.com/",
    "VersaoApi": "v68.0",
    "DuracaoDoToken": "00:50:00"
  }
}
```

- **Segredos:** `ClientId` e `ClientSecret` ficam na mesma seção, mas **não** no `appsettings`. Vêm de User Secrets no
  dev e do cofre de segredos nos outros ambientes ([seção 12](#12-segredos-e-dados-pessoais)).
- **Resiliência padrão da Microsoft:** sem configuração, o `AddStandardResilienceHandler` repete **todos** os métodos,
  inclusive `POST` e `PATCH`. Por isso o `DisableForUnsafeHttpMethods()` é obrigatório.

## 5. Consultas na hora (SOQL)

Leads, casos e produtos/preços são consultados com SOQL a cada requisição.

```csharp
namespace IntegrationHub.Connectors.Salesforce.Adapters;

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

        var onde = filtros.Count == 0 ? "" : $" WHERE {string.Join(" AND ", filtros)}";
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

**Segurança do SOQL** (o SOQL é montado como texto, então estas regras são obrigatórias):

| Regra | Como |
|---|---|
| **Campos fixos** | A lista de campos e a ordenação são constantes do adapter. O cliente da API nunca escolhe campo |
| **Filtros fixos** | Só os filtros que o endpoint oferece (`nome`, `status`...), cada um com o seu operador |
| **Valores sempre escapados** | Todo valor do usuário passa por `SoqlHelper.Texto` ou `SoqlHelper.ComecaCom` |
| **IDs validados antes** | O validator exige 18 caracteres alfanuméricos; mesmo assim o ID passa por `SoqlHelper.Texto` |
| **Números e datas formatados pelo hub** | `LIMIT`, `OFFSET` e datas vêm de `int` e `DateTimeOffset`, nunca de texto do usuário |

```csharp
namespace IntegrationHub.Connectors.Salesforce.Helpers;

internal static class SoqlHelper
{
    public static string Texto(string valor) => $"'{Escapar(valor)}'";

    // No LIKE, % e _ digitados pelo usuário também precisam virar literais.
    public static string ComecaCom(string valor) => $"'{Escapar(valor).Replace("%", "\\%").Replace("_", "\\_")}%'";

    // O formato de data e hora do SOQL vai até os segundos e não leva aspas.
    public static string DataHora(DateTimeOffset valor) =>
        valor.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    // Paginação por chave: continua depois do último (SystemModstamp, Id) lido.
    public static string FiltroAlteracao(DateTimeOffset? desde, string? depoisDoIdCrm) => (desde, depoisDoIdCrm) switch
    {
        ({ } data, { } id) => $" WHERE SystemModstamp >= {DataHora(data)} AND (SystemModstamp > {DataHora(data)} OR Id > {Texto(id)})",
        ({ } data, null) => $" WHERE SystemModstamp >= {DataHora(data)}",
        _ => ""
    };

    private static string Escapar(string valor) => valor
        .Replace("\\", "\\\\")
        .Replace("'", "\\'")
        .Replace("\"", "\\\"")
        .Replace("\n", "\\n")
        .Replace("\r", "\\r")
        .Replace("\t", "\\t");
}
```

**Paginação na hora:**
- O handler pede `tamanhoPagina + 1` registros (`LIMIT`) a partir de `(pagina − 1) × tamanhoPagina` (`OFFSET`). O
  registro a mais só indica que há próxima página. Não há contagem total, que custaria outra chamada.
- O Salesforce aceita `OFFSET` de no máximo **2.000**; acima disso responde `NUMBER_OUTSIDE_VALID_RANGE`. O validator
  recusa essas páginas antes, e o cliente refina os filtros.
- **Tamanho da URL:** URL e cabeçalhos somados não podem passar de 16.384 bytes. Com campos fixos, o SOQL fica bem
  abaixo disso.

| Situação | Resposta |
|---|---|
| Encontrado | 200 |
| Não existe no Salesforce | 404 com o código do assunto (`leads.lead_nao_encontrado`) |
| Salesforce indisponível, lento ou com circuito aberto | 503 com o código e o texto do Salesforce: um `DelegatingHandler` do conector traduz a falha em `ServiceUnavailableException`, como o `KeycloakIndisponivelHandler` do `Identity` ([PADROES-API.md](PADROES-API.md#5-erros-problemdetails-rfc-9457)) |

## 6. Leitura incremental (sincronismo)

O sincronismo pede ao Salesforce só os registros alterados, **incluindo os excluídos** (`queryAll`), em ordem de
`SystemModstamp` e `Id`.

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

`PATCH /services/data/v68.0/sobjects/Contact/{id}` com o JSON **só dos campos informados**:

```json
{ "Email": "maria@exemplo.com", "Title": "Gerente de Compras" }
```

| Resposta do Salesforce | `ResultadoAtualizacaoRegistroDto` | Resposta do hub |
|---|---|---|
| 204 | `Encontrado: true, Erro: null` | 204 |
| 404, com `ENTITY_IS_DELETED` (registro na lixeira, ou apagado de vez há pouco) ou `INVALID_CROSS_REFERENCE_KEY` (Id que nunca existiu); o adapter decide pelo status 404, não pelo código | `Encontrado: false` | 404 |
| 400 com erro de regra (`FIELD_CUSTOM_VALIDATION_EXCEPTION`, `REQUIRED_FIELD_MISSING`, `INVALID_FIELD`...) | `Encontrado: true, Erro: "<código>: <mensagem>"` | 422 com a mensagem do Salesforce (a exceção da recusa entra na Fase 2) |
| 401 | O handler de autenticação renova o token e repete uma vez | — |
| 403 `REQUEST_LIMIT_EXCEEDED`, 5xx, timeout, rede | `ServiceUnavailableException` | 503 com o código do Salesforce |

- **Nulo nunca é enviado:** um campo com `null` no JSON (`"Phone": null`) responde 204 e **apaga** o campo no
  Salesforce, o que o guia da REST não descreve. Por isso o mapper (`ContaMapper.ParaSalesforce`) só escreve os campos
  preenchidos do `CamposContaDto`.
- **Campo sem permissão de edição:** 400 `INVALID_FIELD_FOR_INSERT_UPDATE`, convertido em 422 como os demais erros de
  regra.
- **Custo:** 1 chamada à API.

## 8. Lote pequeno: sObject Collections

O lote pedido em `POST /api/v1/<objeto>/atualizacoes-em-lote` (até `MaximoDeRegistrosCollections`, 2.000 registros) vai
pela API REST síncrona, **até 200 registros por chamada**, cada chamada contando como uma só no limite de API.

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

O lote pedido em `POST /api/v1/<objeto>/atualizacoes-em-massa` (até `MaximoDeRegistrosBulk`, 10.000 registros) vai pelo
**Bulk API 2.0**, que processa de forma assíncrona e em paralelo no Salesforce. É a via indicada para lotes acima de
2.000 registros.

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
partes (`; api-bursts=1/750`). O `SalesforceUsoDaApiHandler` lê só a parte `api-usage` e atualiza a métrica de uso, que
tem alerta em 80% ([OBSERVABILIDADE.md](OBSERVABILIDADE.md#6-alertas-grafana)).

## 11. Resiliência

| Camada | Ferramenta | Para quê |
|---|---|---|
| 1. Chamada HTTP | Polly (`AddStandardResilienceHandler`) | Retry curto só em `GET`, timeouts e circuit breaker |
| 2. Mensagem | Políticas de erro do Wolverine | Reagendar e mandar para a DLQ quando esgotar |
| 3. Fila | Circuit breaker no consumidor | Pausar as filas que chamam o Salesforce quando a taxa de falhas passa do limite |

- **Não multiplicar tentativas:** o Polly não repete `POST`, `PUT` nem `PATCH`; quem repete o envio é o Wolverine, e o
  envio foi desenhado para poder ser repetido ([seção 9](#9-lote-grande-bulk-api-20)).
- **Requisição síncrona** (consulta na hora, atualização imediata): só a camada 1. Se falhar, a API responde 503 e o
  cliente tenta depois.

## 12. Segredos e dados pessoais

- **Credenciais:** `Conectores:Salesforce:ClientId` e `Conectores:Salesforce:ClientSecret`, vindos de User Secrets no
  dev e do cofre de segredos nos outros ambientes. A Api e o Jobs precisam das duas.
- **Token:** só na memória do processo (HybridCache com `DisableDistributedCache`).
- **Logs:**
  - nunca registram o SOQL com valores, o CSV, o JSON enviado nem o corpo das respostas;
  - a instrumentação HTTP do OpenTelemetry mascara os valores da query string (onde vai o SOQL) por padrão; essa
    máscara não é desligada.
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
| Outro sistema externo | Novo projeto `IntegrationHub.Connectors.<Sistema>`, referenciando só o `Application`; registrado na Api e no Jobs |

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

## 15. Referências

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
