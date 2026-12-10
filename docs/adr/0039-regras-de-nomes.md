# ADR-0039: Regras de nomes do código

- **Status:** Aceita; a R9 (nomes do Blazor) foi substituída pela regra de nomes do Angular do
  [ADR-0040](0040-front-end-angular-com-bff.md)
- **Data:** 2026-12-10

## Contexto

O [ADR-0024](0024-nomes-em-portugues.md) definiu a mistura: ação e negócio em português, termo técnico em inglês. Ele não
diz onde fica o papel técnico no nome, quando uma peça vai toda para o inglês nem como juntar duas palavras do negócio.
O código da página de status ganhou nomes como `ClienteDaApi`, `IVerificadorDeDependencias`, `ValidadorDaSessao` e
`HistoricoDaSessao`: papel técnico em português e no começo do nome, e cadeias com "de/da/do". Ao lado deles já havia
`ExportacoesOptions`, `IContaRepository` e `ExecucaoSincronizacao`, com o papel em inglês no fim e o composto sem
conector.

As diretrizes de nomes do .NET usam o papel técnico como sufixo (`Exception`, `Attribute`, `Options`, `Handler`), e
projetos .NET com domínio em português (NerdStore, SME-NovoSGP, DFe.NET) seguem a mesma linha.

## Decisão

Complementa o ADR-0024. O código continua em português, com o papel técnico em inglês, seguindo estas regras:

| # | Regra | Exemplos |
|---|---|---|
| R1 | Negócio ou ação em português **+ papel técnico como sufixo em inglês**. Nunca o papel como prefixo em português (`IRepositorioConta`, `ServicoStatus`, `ClienteDaApi`) | `ExportacoesOptions`, `IContaRepository`, `StatusService`, `StatusClient` |
| R2 | Peça **genérica, sem significado de negócio: nome todo em inglês** (exceções genéricas, helpers, autenticação, infraestrutura do framework). Peça igual à de um exemplo oficial leva o nome do exemplo | `ConflictException`, `SchemaHelper`, `CookieOidcRefresher`, `RateLimitPolicies`, `ConfigureSwaggerOptions` |
| R3 | Sufixos de framework ou de diretriz sempre em inglês: `Exception`, `Attribute`, `Handler`, `Validator`, `Options`, `Middleware`, `HealthCheck`, `Extensions`, `Client`, `Service`, `Endpoints`, `Layout`, `Helper`, `Dto`, `Request`, `Response`, `Command`, `Repository`, `Queries`, `Port`, `Adapter`, `Job`, `Rule` | `RabbitMqHealthCheck`, `AutenticacaoEndpoints` |
| R4 | Substantivo composto por justaposição, **núcleo primeiro, sem "de/da/do"**. "De", "Da", "Do", "Dos" e "Das" não aparecem como palavra no nome de um tipo | `ExecucaoSincronizacao`, `HistoricoSessao`, `ResultadoConsulta`, `CamposContaDto` |
| R5 | Conector só para critério (`Por`, `Com`, `Sem`, `Em`, `Pelo`), no máximo um por nome | `ObterPorIdAsync`, `AtualizacaoEmLote`, `RejeitadoPeloCrmException` |
| R6 | Classe estática: `<Assunto>Helper` com um propósito só; métodos de extensão em `<TipoEstendido>Extensions`; nada de `Utils` | `SchemaHelper`, `LikeHelper`, `RuleBuilderExtensions` |
| R7 | HttpClient tipado: `<Assunto>Client` | `StatusClient` |
| R8 | Classe e interface diferem só pelo `I` | `IContaRepository`/`ContaRepository`, `IStatusService`/`StatusService` |
| R9 | Blazor: componente e página com substantivo em português; layout termina em `Layout`; peça igual à de um exemplo oficial leva o nome do exemplo | `MenuLateral`, `AcessoNegado`, `MainLayout`, `ErroLayout`, `RedirectToLogin` |
| R10 | Record de transporte: `<Assunto>Dto`; record de tela ou resultado: substantivo em português (R4); enum no singular, sem `Enum` | `StatusDto`, `ResultadoConsulta`, `SituacaoDependencia` |
| R11 | Pastas técnicas em inglês; pasta de assunto em português | `Authentication/`, `Options/`, `Navigation/`, `Status/` |
| R12 | Testes: classe `<Alvo>Tests`; método `Deve<Resultado>_Quando<Condicao>` | `StatusTests.DeveListarOsConectoresInstalados_QuandoChamarOStatus` |

O teste `NomesTests`, nos testes de arquitetura, barra "De", "Da", "Do", "Dos" e "Das" como palavra no nome dos tipos
de `src/` e `tests/` (R4). As demais regras são conferidas na revisão.

## Consequências

**Positivas:** uma convenção só para o código todo. O papel de cada tipo aparece no fim do nome, como nas bibliotecas
do .NET, e os nomes ficam mais curtos.

**Negativas e riscos:** alguns compostos soam menos naturais em português (`HistoricoSessao`). Peças genéricas em
inglês pedem o termo usado no ecossistema. `Options`, `Service`, `Client`, `Helper`, `Endpoints` e `Layout` seguem o
uso dos exemplos oficiais do .NET; não há regra normativa para eles.

## Alternativas consideradas

- Tudo em inglês: o código fica em português ([ADR-0024](0024-nomes-em-portugues.md)).
- Manter "de/da/do" nos compostos: nomes longos e dois estilos lado a lado (`PainelDeStatus` e `ExecucaoSincronizacao`).
- Papel técnico em português (`ServicoStatus`, `IRepositorioConta`): destoa dos sufixos do framework (`Handler`,
  `Options`, `Exception`) e da descoberta de handlers do Wolverine, que procura o sufixo `Handler`.
