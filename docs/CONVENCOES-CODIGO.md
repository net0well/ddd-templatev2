# Convenções de código

As decisões estão nos ADRs [0022](adr/0022-organizacao-do-codigo.md), [0023](adr/0023-injecao-por-interfaces-de-ciclo-de-vida.md),
[0024](adr/0024-nomes-em-portugues.md), [0025](adr/0025-timeprovider-e-guid-v7.md),
[0030](adr/0030-salesforce-fora-da-transacao.md), [0036](adr/0036-sharedkernel-e-organizacao-de-pastas.md),
[0039](adr/0039-regras-de-nomes.md), [0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md) e, no front-end,
[0040](adr/0040-front-end-angular-com-bff.md). O passo a passo de
cada tipo de mudança está no [GUIA-DE-IMPLEMENTACAO.md](GUIA-DE-IMPLEMENTACAO.md).

## 1. Regras gerais

**Código simples e fácil de ler acima de tudo.**

- Resolva o problema de hoje do jeito mais direto. Nada de abstração, classe base ou genérico "para o futuro".
- Código explícito e linear; métodos curtos com nomes que dizem o que fazem.
- Interface só com motivo real: fronteira do hexágono (port, repositório, query service) ou mais de uma implementação.

Demais regras:

- **Um tipo por arquivo**, com o arquivo nomeado como o tipo.
- **Namespace igual ao caminho da pasta**, no escopo do arquivo (`namespace X;`); o build barra a diferença (IDE0130).
- **Nada solto na raiz:** na raiz de cada projeto de `src/` só ficam o `DependencyInjection.cs` e, nos executáveis, o
  `Program.cs`. Todo o resto vai para uma pasta do assunto; pastas técnicas em inglês (`Context/`, `Helpers/`,
  `Exceptions/`...). O teste `OrganizacaoTests` confere.
- **Compartilhado:** tipo-base sem dependência (entidade, regra, exceção de domínio) fica no `IntegrationHub.SharedKernel`;
  peça compartilhada que precisa de pacote fica no `Application/Common`, na pasta do assunto.
- **Classes:** `sealed` por padrão. Command, Request, Response e DTO são `sealed record`.
- **Visibilidade:** repositórios, query services, adapters e handlers são `public` (o Scrutor só registra tipos públicos,
  e o Wolverine precisa enxergar as dependências).
- **Nullable** ligado; nada de `!` para silenciar aviso.
- **Async:**
  - métodos assíncronos com sufixo `Async`, exceto `Handle`;
  - todo método assíncrono recebe e repassa o `CancellationToken`.
- **Mapeamento:** manual, sem AutoMapper ou Mapster.
- **Configuração:** toda a configuração de cada projeto fica no `DependencyInjection.cs` da raiz dele ([seção 13](#13-dependencyinjectioncs)).

## 2. Nomes

**O termo técnico fica em inglês e a ação em português.** Sem acentos nem cedilha em identificadores, rotas e tabelas.
As regras completas, com os motivos, estão no [ADR-0039](adr/0039-regras-de-nomes.md):

- **R1. Papel técnico como sufixo em inglês:** negócio ou ação em português + papel em inglês no fim
  (`ExportacoesOptions`, `IContaRepository`, `StatusService`). Nunca o papel como prefixo em português
  (`IRepositorioConta`, `ServicoStatus`, `ClienteDaApi`).
- **R2. Peça genérica em inglês:** peça sem significado de negócio tem o nome todo em inglês (exceções genéricas,
  helpers, autenticação, infraestrutura do framework): `ConflictException`, `SchemaHelper`, `CookieOidcRefresher`. Peça
  igual à de um exemplo oficial leva o nome do exemplo (`ConfigureSwaggerOptions`, `RedirectToLogin`).
- **R3. Sufixos de framework em inglês:** `Exception`, `Attribute`, `Handler`, `Validator`, `Options`, `Middleware`,
  `HealthCheck`, `Extensions`, `Client`, `Service`, `Endpoints`, `Layout`, `Helper`, `Dto`, `Request`, `Response`,
  `Command`, `Repository`, `Queries`, `Port`, `Adapter`, `Job`, `Rule`.
- **R4. Compostos sem "de/da/do":** substantivos justapostos, núcleo primeiro (`ExecucaoSincronizacao`,
  `HistoricoSessao`, `ResultadoConsulta`). "De", "Da", "Do", "Dos" e "Das" não aparecem como palavra no nome de um tipo;
  o `NomesTests` confere.
- **R5. Conector só para critério:** `Por`, `Com`, `Sem`, `Em` ou `Pelo`, no máximo um por nome (`ObterPorIdAsync`,
  `AtualizacaoEmLote`, `ObterPorEmailAsync`).
- **R6. Classe estática:** `<Assunto>Helper` com um propósito só; métodos de extensão em `<TipoEstendido>Extensions`;
  nada de `Utils`.
- **R7. HttpClient tipado:** `<Assunto>Client`.
- **R8. Classe e interface** diferem só pelo `I` (`IStatusService` e `StatusService`).
- **R9. Angular:** componente `<Nome>Component` e serviço `<Assunto>Service`, com o negócio em português
  (`PainelResumoComponent`, `StatusService`); guard e interceptor são funções em camelCase (`papelGuard`,
  `csrfInterceptor`); arquivos e pastas em kebab-case (`painel-resumo.component.ts`, `historico-sessao.ts`); peça igual à
  de um exemplo oficial leva o nome do exemplo ([seção 14](#14-front-end-angular)).
- **R10. Records e enums:** record de transporte `<Assunto>Dto`; record de tela ou resultado com substantivo em
  português (R4); enum no singular, sem `Enum`.
- **R11. Pastas:** técnicas em inglês (`Authentication/`, `Options/`, `Navigation/`); de assunto em português
  (`Status/`, `Usuarios/`, `Auditoria/`).
- **R12. Testes:** classe `<Alvo>Tests`; método `Deve<Resultado>_Quando<Condicao>`.

| Elemento | Padrão | Exemplo |
|---|---|---|
| Caso de uso chamado pelo mediator (HTTP ou job) | `<Acao>Request`, `<Acao>Response`, `<Acao>Handler`, `<Acao>Validator` | `DesativarUsuarioRequest`, `ListarContasRequest`, `IniciarSincronizacaoHandler` |
| Comando enviado para uma fila | `<Acao>Command` + `<Acao>Handler` | `SincronizarContasCommand`, `SincronizarContasHandler` |
| Fila do RabbitMQ | `<acao-em-kebab>` | `sincronizar-contas` |
| Job do Hangfire | `<Acao>Job` | `SincronizarCrmJob` |
| Entidade e enum | Substantivo | `RegistroAuditoria`, `PerfilUsuario`, `Conta`, `ExecucaoSincronizacao` |
| Dados lidos do CRM que viram entidade | `Dados<Entidade>` (record do domínio) | `DadosConta` |
| Campos que podem ser alterados no CRM | `Campos<Entidade>Dto` | `CamposContaDto` |
| Regra | `<Descricao>Rule` | `ProprioAcessoNaoPodeMudarRule`, `SomenteAtualizacaoRecebidaPodeSerEnviadaRule` |
| Repositório e query service | `I<Entidade>Repository`, `I<Entidade>Queries` | `IRegistroAuditoriaRepository`, `IRegistroAuditoriaQueries`, `IContaQueries` |
| Port de sistema externo e adapter | `I<Assunto>Port`, `<Sistema><Assunto>Adapter`; no Salesforce, `ICrm<Assunto>Port` | `IUsuarioPort` e `KeycloakUsuarioAdapter`; `ICrmLeadPort` e `SalesforceLeadAdapter` |
| DTO | `<Nome>Dto` | `ContaDto`, `AtualizacaoContaDto` |
| Controller | `<Recurso>Controller` | `UsuariosController`, `ContasController` |
| HttpClient tipado | `<Assunto>Client` | `KeycloakAdminClient` |
| Serviço com interface | `I<Assunto>Service`, `<Assunto>Service` | `IStatusService`, `StatusService` |
| Classe estática de apoio | `<Assunto>Helper` | `SchemaHelper`, `LikeHelper` |
| Métodos de extensão | `<TipoEstendido>Extensions` | `RuleBuilderExtensions`, `InjectableServicesExtensions` |
| Componente e serviço do Angular | `<Nome>Component`, `<Assunto>Service`, arquivo em kebab-case | `PainelResumoComponent` (`painel-resumo.component.ts`), `StatusService` |
| Peça genérica, sem negócio | Nome todo em inglês | `ConflictException`, `CookieOidcRefresher`, `RateLimitPolicies` |
| Substantivo composto | Justaposição, núcleo primeiro, sem "de/da/do" | `ExecucaoSincronizacao`, `HistoricoSessao` |
| Métodos | Verbo em português | `Criar`, `AplicarDoCrm`, `ObterPorIdsCrmAsync` |
| Identificador do Salesforce | `IdCrm`, `<Objeto>IdCrm` | `IdCrm`, `ContaIdCrm`, `JobIdCrm` |
| Genéricos, parâmetros e tipos-base técnicos | Inglês | `TCommand command`, `IBusinessRule.Code` |
| Código de erro | `<assunto>.<descricao_snake_case>` | `usuarios.email_em_uso`, `contas.conta_nao_encontrada` |
| Tabela | Plural em snake_case, declarada no `SchemaHelper` | `registros_auditoria`, `contas` |
| Teste | `<Alvo>Tests`, `Deve<Resultado>_Quando<Condicao>` | `DeveIgnorar_QuandoModificacaoForIgual` |

**O nome diz como o caso de uso roda:** `Request` responde na hora (mediator); `Command` vai para uma fila.

## 3. Comentários

Poucos e em português, só quando explicam algo do código ao lado que o nome não deixa claro. Sem comentários de seção,
sem código comentado e sem XML doc.

```csharp
// Npgsql mapeia uint com IsRowVersion para a coluna de sistema xmin.
builder.Property<uint>("Versao").IsRowVersion();
```

## 4. Injeção por ciclo de vida

A classe declara o próprio ciclo de vida com uma interface marcadora, e o Scrutor registra pelo que ela implementa
([ADR-0023](adr/0023-injecao-por-interfaces-de-ciclo-de-vida.md)).

```
IntegrationHub.Application/Common/Lifetimes/
├─ IInjectScoped.cs
├─ IInjectTransient.cs
├─ IInjectSingleton.cs
└─ InjectableServicesExtensions.cs
```

```csharp
namespace IntegrationHub.Application.Common.Lifetimes;

public interface IInjectScoped { }
```

```csharp
public sealed class ContaRepository(IntegrationHubDbContext contexto) : IContaRepository, IInjectScoped
```

```csharp
namespace IntegrationHub.Application.Common.Lifetimes;

public static class InjectableServicesExtensions
{
    public static IServiceCollection AddInjectableServices(this IServiceCollection services, Assembly assembly) =>
        services.Scan(scan => scan
            .FromAssemblies(assembly)
            .AddClasses(classes => classes.AssignableTo<IInjectScoped>())
                .AsImplementedInterfaces(tipo => tipo != typeof(IInjectScoped))
                .WithScopedLifetime()
            .AddClasses(classes => classes.AssignableTo<IInjectTransient>())
                .AsImplementedInterfaces(tipo => tipo != typeof(IInjectTransient))
                .WithTransientLifetime()
            .AddClasses(classes => classes.AssignableTo<IInjectSingleton>())
                .AsImplementedInterfaces(tipo => tipo != typeof(IInjectSingleton))
                .WithSingletonLifetime());
}
```

| Ciclo | Usar em |
|---|---|
| `IInjectScoped` (padrão) | Repositórios, query services, adapters (do `Identity` e dos conectores) |
| `IInjectTransient` | Classes leves sem estado que dependem de serviços scoped (por exemplo a transformação de claims) |
| `IInjectSingleton` | Só classes sem estado e sem dependência scoped (provedor de token do Keycloak e do Salesforce, `AutorizacaoProblemDetails`, métricas, formatador do lote, gerador de CSV) |

**Regras:**
- **Uma implementação por interface.** Se duas classes marcadas implementarem a mesma interface, a última vence; um
  teste de arquitetura barra isso.
- **Uma varredura por assembly.** O Scrutor acrescenta registros (não substitui), então `AddInjectableServices` é chamado
  uma única vez por assembly.
- **Registro pelo tipo, nunca por lambda:** o Wolverine gera o código de cada handler olhando as dependências registradas,
  e é assim que descobre que ele usa banco. Um repositório registrado com `AddScoped(sp => ...)` é "opaco" para ele: o
  Wolverine recusa gerar o handler (`InvalidServiceLocationException`), como o spike da Fase 0 confirmou.
- **Não marcar:**
  - `DbContext`, `HttpClient` tipados, `DelegatingHandler` e options, que têm registro próprio;
  - handlers e jobs, que o Wolverine e o Hangfire criam sozinhos;
  - serviços de segundo plano (`BackgroundService`), registrados com `AddHostedService` no `DependencyInjection.cs`.
- **Erros de ciclo:** o .NET acusa na subida, em desenvolvimento, se um `Singleton` depender de um `Scoped`.

## 5. Relógio e datas

- **`TimeProvider` é o relógio único.** É a classe do próprio .NET (desde o 8), recomendada pela Microsoft para código
  testável. Não existe classe nossa de relógio: registramos a implementação padrão uma vez, na Api e no Jobs,
  com `services.AddSingleton(TimeProvider.System)`.
- **Quem usa:** handlers e jobs injetam `TimeProvider` (por convenção, o parâmetro se chama `relogio`). O domínio recebe
  `DateTimeOffset agora` por parâmetro e não conhece o relógio.
- **Proibido** (o `BannedSymbols.txt` faz a compilação falhar):
  - `DateTime.Now`, `DateTime.UtcNow`, `DateTimeOffset.Now` e `DateTimeOffset.UtcNow`;
  - `Guid.NewGuid()`;
  - `Guid.CreateVersion7()` **sem parâmetro**, que lê o relógio do sistema direto. Use `Guid.CreateVersion7(agora)`.
- **Testes:** `FakeTimeProvider` com data fixa (sem data, ele começa em 01/01/2000 e não anda sozinho); `Advance(...)`
  para simular a passagem do tempo.

| Caso | Como |
|---|---|
| "Agora" | `relogio.GetUtcNow()`, que devolve `DateTimeOffset` em UTC |
| Gravar no banco | Propriedade `DateTimeOffset`; o Npgsql grava em `timestamptz` e só aceita offset zero, por isso sempre UTC |
| Devolver na API | ISO 8601 com offset (`"2026-12-03T13:00:00+00:00"`); o front converte para o fuso do usuário |
| Hora de Brasília (relatório, regra por dia) | `TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), fuso)`, com `fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")`. Funciona no Windows e em Linux com ICU; não ligue `InvariantGlobalization` |
| Data sem hora (ex.: `DataFechamento` da oportunidade) | `DateOnly`, coluna `date` |
| Medir duração | `var inicio = relogio.GetTimestamp();` e depois `relogio.GetElapsedTime(inicio)` |
| Biblioteca que exige `DateTime` | `relogio.GetUtcNow().UtcDateTime` |
| ID novo | `Guid.CreateVersion7(agora)` |
| Datas vindas do Salesforce (`SystemModstamp`) | Convertidas para `DateTimeOffset` UTC e comparadas só entre si; nunca com o nosso relógio |

## 6. Domain

A base do domínio fica no projeto `IntegrationHub.SharedKernel`, sem pacote e sem referência. O `Domain` referencia só ele.

```
IntegrationHub.SharedKernel/
├─ Primitives/   Entity.cs
├─ Rules/        IBusinessRule.cs
└─ Exceptions/   DomainException.cs · BusinessRuleViolationException.cs
```

**Hoje** (os valores de `AcaoAuditoria` e `ObjetoAuditoria` incluem os da atualização imediata e das consultas ao
Salesforce):

```
IntegrationHub.Domain/
├─ Usuarios/    PerfilUsuario.cs · TravaAcessoHelper.cs
│  └─ Rules/    ProprioAcessoNaoPodeMudarRule.cs · HubMantemAdministradorAtivoRule.cs
└─ Auditoria/   RegistroAuditoria.cs · AcaoAuditoria.cs · ObjetoAuditoria.cs · ResultadoAuditoria.cs
                IRegistroAuditoriaRepository.cs
```

```csharp
namespace IntegrationHub.Domain.Usuarios.Rules;

public sealed class HubMantemAdministradorAtivoRule(bool alvoEhAdministradorAtivo, int administradoresAtivos) : IBusinessRule
{
    public string Code => "usuarios.sem_administrador_ativo";
    public string Message => "Não é possível: o hub ficaria sem administrador ativo.";
    public bool IsBroken() => alvoEhAdministradorAtivo && administradoresAtivos <= 1;
}
```

- **Regras que valem juntas** ficam num `<Assunto>Helper` estático do domínio, que confere cada uma na ordem e lança a
  `BusinessRuleViolationException` da primeira quebrada: o `ConferirRetirada` do `TravaAcessoHelper` confere o próprio
  acesso e o último administrador ativo.
- **Entidade só de inserção:** o `RegistroAuditoria` nasce pelo `Registrar(..., agora)`, com o id
  `Guid.CreateVersion7(agora)` e a hora em UTC, e não tem método que o altere.

**Com as Fases 3 e 4** entram as pastas das cópias locais, das execuções, dos lotes e das exportações:

```
IntegrationHub.Domain/
├─ Crm/               ObjetoCrm.cs
├─ Contas/            Conta.cs · DadosConta.cs · IContaRepository.cs
├─ Contatos/          Contato.cs · DadosContato.cs · IContatoRepository.cs
├─ Oportunidades/     Oportunidade.cs · DadosOportunidade.cs · IOportunidadeRepository.cs
├─ Sincronizacoes/
│  ├─ ExecucaoSincronizacao.cs · StatusSincronizacao.cs · GatilhoSincronizacao.cs
│  ├─ ResultadoRegistroSincronizado.cs · IExecucaoSincronizacaoRepository.cs
│  └─ Rules/  SomenteSincronizacaoEmAndamentoPodeMudarRule.cs
├─ AtualizacoesEmLote/
│  ├─ AtualizacaoEmLote.cs · FalhaAtualizacao.cs · ViaAtualizacao.cs · StatusAtualizacaoEmLote.cs
│  ├─ IAtualizacaoEmLoteRepository.cs
│  └─ Rules/  SomenteAtualizacaoRecebidaPodeSerEnviadaRule.cs · AtualizacaoFinalizadaNaoPodeMudarRule.cs
└─ Exportacoes/
   ├─ Exportacao.cs · StatusExportacao.cs · IExportacaoRepository.cs
   └─ Rules/  SomenteExportacaoSolicitadaPodeSerFinalizadaRule.cs
```

**Sem eventos:** não há `AggregateRoot` com lista de eventos nem `Raise`. A entidade só garante as próprias regras.
O código das entidades está em [DOMINIO.md](DOMINIO.md).

```csharp
namespace IntegrationHub.Domain.Contas;

public interface IContaRepository
{
    Task<IReadOnlyDictionary<string, Conta>> ObterPorIdsCrmAsync(IReadOnlyCollection<string> idsCrm, CancellationToken cancellationToken);

    Task<int> MarcarNaoSincronizadasComoExcluidasAsync(DateTimeOffset sincronizadasAntesDe, CancellationToken cancellationToken);

    void Adicionar(Conta conta);
}
```

```csharp
namespace IntegrationHub.Domain.Sincronizacoes.Rules;

public sealed class SomenteSincronizacaoEmAndamentoPodeMudarRule(StatusSincronizacao status) : IBusinessRule
{
    public string Code => "sincronizacoes.alteracao_nao_permitida";
    public string Message => "Só uma sincronização em andamento pode ser alterada.";
    public bool IsBroken() => status != StatusSincronizacao.EmAndamento;
}
```

## 7. Application

**Hoje:**

```
IntegrationHub.Application/
├─ DependencyInjection.cs
├─ Common/
│  ├─ Exceptions/  NotFoundException.cs · ConflictException.cs · ServiceUnavailableException.cs
│  │               RejeitadoPeloCrmException.cs     (recusa do Salesforce no PATCH, 422)
│  ├─ Pagination/  PagedResponse.cs
│  ├─ Validation/  RuleBuilderExtensions.cs        (NomeUsuario, EmailUsuario, IdUsuario, IdCrm, TextoAlteravel,
│  │                                                EmailAlteravel e PaginaDentroDoLimiteDoCrm)
│  ├─ Options/     BootstrapOptions.cs             (seção Bootstrap, sem validação na subida)
│  ├─ Lifetimes/   IInjectScoped.cs · IInjectTransient.cs · IInjectSingleton.cs · InjectableServicesExtensions.cs
│  ├─ Status/      SituacaoDependencia.cs
│  └─ Metrics/     IIntegrationHubMetrics.cs · IntegrationHubMetrics.cs   (IInjectSingleton, criado pelo IMeterFactory)
├─ Ports/          IUsuarioPort.cs
│                  ICrmLeadPort.cs · ICrmCasoPort.cs · ICrmProdutoPort.cs         (consulta na hora)
│                  ICrmContaPort.cs · ICrmContatoPort.cs · ICrmOportunidadePort.cs (atualização imediata)
├─ Abstractions/   IRegistroAuditoriaQueries.cs · IInformacoesAplicacao.cs · IDependenciasService.cs
├─ Commands/
│  ├─ Usuarios/
│  │  ├─ SenhaTemporariaHelper.cs
│  │  ├─ CriarUsuario/ · EditarUsuario/ · TrocarPerfilUsuario/ · DesativarUsuario/   Request · Handler · Validator
│  │  ├─ ReativarUsuario/ · RedefinirSenhaUsuario/ · ExcluirUsuario/                Request · Handler · Validator
│  │  └─ GarantirAdministradorInicial/                                             Request · Handler
│  ├─ Contas/AtualizarConta/ · Contatos/AtualizarContato/                          Request · Handler · Validator
│  ├─ Oportunidades/AtualizarOportunidade/                                         Request · Handler · Validator
│  └─ Auditoria/RegistrarAuditoria/                                                 Request · Handler
├─ Queries/
│  ├─ Usuarios/    ListarUsuarios/ · ObterUsuario/                    (Request · Handler · Validator)
│  ├─ Auditoria/   ListarRegistrosAuditoria/                          (Request · Handler · Validator)
│  ├─ Leads/       ListarLeads/ · ObterLead/                          (Request · Handler · Validator)
│  ├─ Casos/       ListarCasos/ · ObterCaso/                          (Request · Handler · Validator)
│  ├─ Produtos/    ListarProdutos/ · ObterProduto/ · ListarPrecosProduto/ (Request · Handler · Validator)
│  └─ Status/      ObterStatus/                                       (Request · Handler)
└─ TransferObjects/
   ├─ Common/      ResultadoAtualizacaoRegistroDto
   ├─ Usuarios/    UsuarioResumoDto · UsuarioDto · NovoUsuarioDto · DadosUsuarioDto · NovoPerfilDto
   │               UsuarioCriadoDto · SenhaTemporariaDto · ResultadoCriacaoUsuarioDto
   ├─ Auditoria/   AutorDto · AlvoAuditoriaDto · FiltroAuditoriaDto · RegistroAuditoriaDto
   ├─ Leads/       LeadDto
   ├─ Casos/       CasoDto
   ├─ Produtos/    ProdutoDto · PrecoProdutoDto · PrecosProdutoDto
   ├─ Contas/ · Contatos/ · Oportunidades/   CamposContaDto · CamposContatoDto · CamposOportunidadeDto
   └─ Status/      StatusDto · DependenciaDto
```

**Com as Fases 3 e 4** (as pastas de hoje continuam; cada fase cria as suas):

```
IntegrationHub.Application/
├─ DependencyInjection.cs
├─ Common/
│  ├─ Options/     BootstrapOptions.cs · SincronismoOptions.cs · AtualizacoesEmLoteOptions.cs · ExportacoesOptions.cs
│  └─ (as demais pastas de hoje)
├─ Ports/
│  ├─ ICrmContaPort.cs · ICrmContatoPort.cs · ICrmOportunidadePort.cs     (+ leitura incremental, Fase 3)
│  ├─ ICrmAtualizacaoEmLotePort.cs                                        (Collections e Bulk API)
│  ├─ IFormatadorAtualizacaoEmLote.cs                                     (gera JSON ou CSV, sem chamada externa)
│  └─ IGeradorCsv.cs                                                      (CSV das exportações)
├─ Abstractions/
│  ├─ IContaQueries.cs · IContatoQueries.cs · IOportunidadeQueries.cs
│  │  IExecucaoSincronizacaoQueries.cs · IAtualizacaoEmLoteQueries.cs · IExportacaoQueries.cs
│  └─ IInformacoesAplicacao.cs · IDependenciasService.cs   (do status; implementados na Api)
├─ Commands/
│  ├─ Sincronizacoes/
│  │  ├─ SincronizacaoCommands.cs                     (escolhe o Command de fila de cada objeto)
│  │  ├─ IniciarSincronizacao/                        Request · Handler
│  │  └─ IniciarSincronizacoesAgendadas/              Request · Handler
│  ├─ Contas/
│  │  ├─ SincronizarContas/                           SincronizarContasCommand · Handler
│  │  ├─ GravarContasSincronizadas/                   Request · Handler
│  │  ├─ ConcluirSincronizacaoDeContas/               Request · Handler
│  │  ├─ AtualizarConta/                              (o de hoje)
│  │  ├─ AtualizarContasEmLote/                       Request · Handler · Validator
│  │  └─ ExportarContas/                              Request · Handler · Validator
│  ├─ Contatos/                                       (as mesmas pastas)
│  ├─ Oportunidades/                                  (as mesmas pastas)
│  ├─ AtualizacoesEmLote/
│  │  ├─ EnviarAtualizacaoEmLote/                     EnviarAtualizacaoEmLoteCommand · Handler
│  │  ├─ RegistrarJobAtualizacaoEmLote/               Request · Handler
│  │  ├─ RegistrarEnvioAtualizacaoEmLote/             Request · Handler
│  │  ├─ RegistrarResultadoAtualizacaoEmLote/         Request · Handler
│  │  ├─ AcompanharAtualizacoesEmLote/                Request · Handler
│  │  └─ ExpirarAtualizacoesNaoEnviadas/              Request · Handler
│  └─ Exportacoes/
│     ├─ GerarExportacao/                             GerarExportacaoCommand · Handler
│     ├─ FinalizarExportacao/                         Request · Handler
│     └─ ExpirarExportacoes/                          Request · Handler
├─ Queries/
│  ├─ Contas/          ListarContas/ · ObterConta/              (Request · Handler · Validator)
│  ├─ Contatos/        ListarContatos/ · ObterContato/
│  ├─ Oportunidades/   ListarOportunidades/ · ObterOportunidade/
│  ├─ Leads/ · Casos/ · Produtos/   (as de hoje)
│  ├─ Sincronizacoes/  ListarSincronizacoes/ · ObterSincronizacao/
│  ├─ AtualizacoesEmLote/ ListarAtualizacoesEmLote/ · ObterAtualizacaoEmLote/ · ListarFalhasDaAtualizacaoEmLote/
│  ├─ Exportacoes/     ListarExportacoes/ · ObterExportacao/ · BaixarArquivoExportacao/
│  └─ Status/          ObterStatus/ (Request · Handler)
└─ TransferObjects/
   ├─ Common/          ResultadoAtualizacaoRegistroDto · ArquivoCsvDto
   ├─ Contas/          ContaDto · CamposContaDto · AtualizacaoContaDto · FiltroContasDto
   ├─ Contatos/        ContatoDto · CamposContatoDto · AtualizacaoContatoDto · FiltroContatosDto
   ├─ Oportunidades/   OportunidadeDto · CamposOportunidadeDto · AtualizacaoOportunidadeDto · FiltroOportunidadesDto
   ├─ Leads/ · Casos/ · Produtos/   (os de hoje)
   ├─ Sincronizacoes/  ExecucaoSincronizacaoDto
   ├─ AtualizacoesEmLote/ AtualizacaoEmLoteDto · FalhaAtualizacaoDto · AtualizacaoParaEnvioDto
   │                      AtualizacaoParaAcompanhamentoDto · ResultadoCriacaoJobDto · SituacaoJobDto
   ├─ Exportacoes/     ExportacaoDto · ExportacaoParaGeracaoDto · ArquivoExportacaoDto
   └─ Status/          StatusDto · DependenciaDto
```

| Arquivo da pasta | Quando existe |
|---|---|
| `<Acao>Command` ou `<Acao>Request` | Sempre: `Command` se vai para fila, `Request` se é chamado pelo mediator |
| `<Acao>Handler` | Sempre |
| `<Acao>Response` | Quando devolve um formato próprio. Consulta devolve o DTO; listagem devolve `PagedResponse<TDto>`; criação devolve o `Guid` |
| `<Acao>Validator` | Quando há validação de entrada (nos `Request` vindos da API) |

**Regras dos handlers:**

- **Formato:** classe `sealed` com construtor e método `Handle`. O Wolverine encontra e cria o handler; não precisa de
  registro.
- **Transação e outbox:**
  - não chamam `SaveChanges` nem abrem transação: a transação e o outbox são do Wolverine;
  - tudo o que o handler alterou pelo repositório e enviou com `IMessageBus` é salvo junto no fim
    ([ADR-0007](adr/0007-transacao-e-outbox-do-wolverine.md)).
- **Envio para fila:** `await bus.SendAsync(new XCommand(...))`, só em handler com transação.
- **Sistema externo e trabalho longo** ([ADR-0030](adr/0030-salesforce-fora-da-transacao.md)):
  - handler que chama um sistema externo (recebe um `I*Port`: o `IUsuarioPort` do Keycloak, os `ICrm*Port` do
    Salesforce) ou faz trabalho longo (gerar exportação) leva **`[NonTransactional]`** e não altera o banco direto;
  - para gravar um resultado, chama um `Request` de gravação com `await bus.InvokeAsync(...)`, que roda na sua própria
    transação curta;
  - **handler `[NonTransactional]` não envia mensagem para fila.** Sem a transação, o Wolverine grava a mensagem no
    outbox só depois que o handler termina e, na versão 6, a descarta se essa gravação falhar. Quem precisa enviar é o
    `Request` de gravação, que tem transação;
  - **`Request` de gravação só é chamado de handler `[NonTransactional]`.** Dentro de um handler com transação, o
    `InvokeAsync` abriria uma segunda transação escondida.
- **Retorno:** handler de `Request` que devolve algo é chamado com `InvokeAsync<T>`. Assim o Wolverine devolve o valor
  a quem chamou, em vez de tratá-lo como mensagem em cascata.
- **Desfechos e falhas:** desfecho esperado (registro ignorado, lote com falhas) é resultado registrado; exceção é para
  falha técnica e regra violada: `BusinessRuleViolationException` (422, pela regra), `NotFoundException` (404),
  `ConflictException` (409), `ServiceUnavailableException` (503, sistema externo fora do ar, com erro de servidor ou
  lento, com o código e o texto do sistema) e `RejeitadoPeloCrmException` (422 "Recusado pelo CRM", a recusa do
  Salesforce na atualização imediata). A `RejeitadoPeloCrmException` tem mensagem fixa e guarda os erros do Salesforce
  na propriedade `Erros`, que vai só para o `detail`: o Wolverine escreve a exceção no log de erro, e o texto do
  Salesforce pode repetir o valor enviado. Sem `try/catch` para decidir fluxo; o único `catch` é o da ação auditada, que
  grava a falha e relança a mesma exceção.
- **Nenhum `Handle` devolve tipo primitivo** (`int`, `string`, `bool`): devolve um DTO (`record`) ou nada
  ([armadilha do Wolverine 6.67](GUIA-DE-IMPLEMENTACAO.md#11-armadilhas-conhecidas)).
- **`ToString()` sem dado pessoal:** quando um handler falha, o Wolverine escreve a mensagem no log de erro com o
  `ToString()` do record. Todo `Request` e DTO que leva nome, e-mail ou senha sobrescreve o `ToString()` com só o id e o
  que não é pessoal (`CriarUsuarioRequest`, `EditarUsuarioRequest`, `ListarUsuariosRequest`,
  `ListarRegistrosAuditoriaRequest`, `AutorDto`, `AlvoAuditoriaDto`, `UsuarioCriadoDto`, `SenhaTemporariaDto`). No
  Salesforce: o `ListarLeadsRequest` sem o filtro `nome`, os três `Atualizar<Objeto>Request` e os `Campos<Objeto>Dto`
  sem os valores, o `LeadDto` e o `CasoDto` só com o `IdCrm` e o `ResultadoAtualizacaoRegistroDto` sem o erro do
  Salesforce.
- **Texto da rota e da query numa linha só:** o texto livre que vem da rota ou da query e entra no `ToString()` passa pelo
  `LogHelper.UmaLinha` (`Application/Common/Logging`), que escreve o retorno de carro e a quebra de linha como o texto
  `\r` e `\n`. Assim um valor com quebra não abre linha nova no log de texto quando a validação ou o handler falha.
  Valem para o `IdCrm` dos `Obter<Objeto>Request`, do `ListarPrecosProdutoRequest` e dos `Atualizar<Objeto>Request`, o
  `ContaIdCrm` e o `Status` do `ListarCasosRequest`, o `Nome` do `ListarProdutosRequest` e o `Status` do
  `ListarLeadsRequest`. O id da rota de usuários tem a restrição `{id:guid}`, e os enums e as datas passam pelo binding.
- **Handler com port que usa `HttpClient` tipado:** o código que o Wolverine gera não monta um serviço que vem de uma
  fábrica (como o `KeycloakAdminClient` e o `SalesforceClient`). A Api registra cada port no `AlwaysUseServiceLocationFor`
  (`opts.CodeGeneration.AlwaysUseServiceLocationFor<IUsuarioPort>()`,
  `opts.CodeGeneration.AlwaysUseServiceLocationFor<ICrmLeadPort>()` e os demais `ICrm*Port`), e o handler recebe o
  adapter pelo contêiner; port novo nas mesmas condições entra do mesmo jeito.
- **Métricas próprias:** o handler recebe o `IIntegrationHubMetrics` (`Common/Metrics`), que o `IntegrationHubMetrics`
  implementa com um `Meter` criado pelo `IMeterFactory`; o teste do handler confere a métrica no fake.

**Ação auditada (sem transação, com o registro de auditoria):** todo handler que muda um usuário segue este formato. O
alvo é lido dentro do bloco, para a falha do Keycloak também virar registro; a ação sem mudança sai antes, sem registro.

```csharp
namespace IntegrationHub.Application.Commands.Usuarios.DesativarUsuario;

public sealed class DesativarUsuarioHandler(IUsuarioPort usuarios, IMessageBus bus)
{
    [NonTransactional]
    public async Task Handle(DesativarUsuarioRequest request, CancellationToken cancellationToken)
    {
        var registro = RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.Desativar, request.Autor, AlvoAuditoriaDto.SoId(request.Id));
        try
        {
            var alvo = await usuarios.ObterAsync(request.Id, cancellationToken)
                ?? throw new NotFoundException("usuarios.usuario_nao_encontrado", "Usuário não encontrado.");
            registro = registro with { Alvo = AlvoAuditoriaDto.Usuario(alvo) };
            if (!alvo.Ativo)
                return;

            TravaAcessoHelper.ConferirRetirada(request.Autor.Id, alvo.Id, await usuarios.ListarAdministradoresAtivosAsync(cancellationToken));
            await usuarios.DesativarAsync(alvo.Id, cancellationToken);
        }
        catch (Exception)
        {
            // A ação falhou: o registro fica como Falha, mesmo se quem chamou desistir da requisição.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, cancellationToken);
    }
}
```

- **`RegistrarAuditoriaRequest`** é o `Request` de gravação: o handler dele depende do repositório e do `TimeProvider`,
  roda na transação do Wolverine e lê o `traceId` da atividade atual. Só os handlers `[NonTransactional]` o chamam.
- **O autor** vem do controller (`ApiControllerBase.Autor`: o `sub` e o nome do token); na subida da Api, é
  `new AutorDto(null, "Sistema (subida)")`.
- **O alvo** é guardado como estava antes da ação; da edição, só os nomes dos campos alterados.
- **No Salesforce,** a atualização imediata (`Atualizar`) e as consultas na hora (`Consultar`) usam a sobrecarga
  `Iniciar(acao, objeto, autor, alvo)`, com o alvo só pelo idCrm (`AlvoAuditoriaDto.SoId`); as consultas de lista ficam
  sem alvo. Nas Fases 3 e 4, os lotes, o sincronismo manual e as exportações gravam as próprias ações com o mesmo
  formato, com um `ObjetoAuditoria` e as `AcaoAuditoria` delas.

**Atualização imediata (ação auditada que chama o Salesforce):** os três handlers de `PATCH` seguem o formato acima, sem
ler o registro antes. O `PATCH` e as duas gravações usam `CancellationToken.None`: depois de enviado, ele espera a
resposta do Salesforce mesmo se quem chamou desistir, e o resultado vai para a auditoria. A falha ao gravar o `Sucesso`
fica fora do `try` e sobe como 500, sem registro de `Falha`.

```csharp
namespace IntegrationHub.Application.Commands.Contas.AtualizarConta;

public sealed class AtualizarContaHandler(ICrmContaPort crm, IIntegrationHubMetrics metricas, IMessageBus bus)
{
    [NonTransactional]
    public async Task Handle(AtualizarContaRequest request)
    {
        var campos = new CamposContaDto(request.Nome, request.Telefone, request.Site, request.Setor);
        var registro = RegistrarAuditoriaRequest.Iniciar(
                AcaoAuditoria.Atualizar, ObjetoAuditoria.Conta, request.Autor, AlvoAuditoriaDto.SoId(request.IdCrm))
            with { CamposAlterados = CamposAlterados(campos) };
        try
        {
            // Depois de enviado, o PATCH espera a resposta do Salesforce mesmo se quem chamou desistir.
            var resultado = await crm.AtualizarAsync(request.IdCrm, campos, CancellationToken.None);
            metricas.RegistrarAtualizacaoImediata(ObjetoAuditoria.Conta, resultado);
            if (!resultado.Encontrado)
                throw new NotFoundException("contas.conta_nao_encontrada", "Conta não encontrada no Salesforce.");
            if (resultado.Erro is not null)
                throw new RejeitadoPeloCrmException(resultado.Erro);
        }
        catch (Exception)
        {
            // A atualização falhou: o registro fica como Falha, mesmo se quem chamou desistir da requisição.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        // O Salesforce já mudou: o registro sai mesmo se quem chamou desistir da requisição.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);
    }

    // Os nomes dos campos enviados, nunca os valores ("nome", "telefone", "site", "setor").
    private static List<string> CamposAlterados(CamposContaDto campos) => ...;
}
```

- **Request plano:** `AtualizarContaRequest(IdCrm, Nome, Telefone, Site, Setor, Autor)`, montado pelo controller a partir
  do `CamposContaDto` do corpo, com os textos aparados. Assim as chaves do 400 saem iguais às do corpo e da rota (`nome`,
  `idCrm`). O `ToString()` leva só o `IdCrm` e o autor.
- **Consultas na hora:** os handlers de `Listar<Objetos>`, `Obter<Objeto>` e `ListarPrecosProduto` seguem a mesma ação
  auditada, com a ação `Consultar`, `Sucesso` depois da leitura (inclusive lista vazia) e `Falha` no `catch`, sempre com
  `CancellationToken.None` na gravação. Calculam `pular = (pagina - 1) * tamanhoPagina` e `quantidade = tamanhoPagina + 1`
  e devolvem `PagedResponse.Criar`; a lista de preços volta dentro do `PrecosProdutoDto`, e a rota responde a lista.

**Request que grava e envia para a fila (com transação):**

```csharp
namespace IntegrationHub.Application.Commands.Sincronizacoes.IniciarSincronizacao;

public sealed class IniciarSincronizacaoHandler(
    IExecucaoSincronizacaoRepository execucoes,
    IMessageBus bus,
    TimeProvider relogio,
    IOptions<SincronismoOptions> opcoes)
{
    public async Task<Guid> Handle(IniciarSincronizacaoRequest request, CancellationToken cancellationToken)
    {
        var agora = relogio.GetUtcNow();
        var emAndamento = await execucoes.ObterEmAndamentoAsync(request.Objeto, cancellationToken);

        if (emAndamento is not null)
        {
            if (!emAndamento.EstaSemProgresso(agora, opcoes.Value.TempoMaximoSemProgresso))
                throw new ConflictException("sincronizacoes.sincronizacao_em_andamento", "Já existe uma sincronização em andamento deste objeto.");

            emAndamento.Falhar("Interrompida sem progresso.", agora);
        }

        var execucao = ExecucaoSincronizacao.Iniciar(request.Objeto, GatilhoSincronizacao.Manual, request.Completa, agora);
        execucoes.Adicionar(execucao);

        await bus.SendAsync(SincronizacaoCommands.Para(execucao));

        return execucao.Id;
    }
}
```

```csharp
namespace IntegrationHub.Application.Commands.Sincronizacoes;

public static class SincronizacaoCommands
{
    public static object Para(ExecucaoSincronizacao execucao) => execucao.Objeto switch
    {
        ObjetoCrm.Conta => new SincronizarContasCommand(execucao.Id),
        ObjetoCrm.Contato => new SincronizarContatosCommand(execucao.Id),
        ObjetoCrm.Oportunidade => new SincronizarOportunidadesCommand(execucao.Id),
        _ => throw new ArgumentOutOfRangeException(nameof(execucao), execucao.Objeto, null)
    };
}
```

O Wolverine roteia pela classe real da mensagem, então enviar o comando tipado como `object` chega à fila certa.

**Command de fila que lê o Salesforce (sem transação):**

```csharp
namespace IntegrationHub.Application.Commands.Contas.SincronizarContas;

public sealed class SincronizarContasHandler(
    ICrmContaPort crm,
    IContaQueries contas,
    IExecucaoSincronizacaoQueries execucoes,
    IMessageBus bus,
    IOptions<SincronismoOptions> opcoes)
{
    [NonTransactional]
    public async Task Handle(SincronizarContasCommand command, CancellationToken cancellationToken)
    {
        var execucao = await execucoes.ObterAsync(command.ExecucaoId, cancellationToken);
        if (execucao is null || execucao.Status != StatusSincronizacao.EmAndamento)
            return;

        var tamanhoPagina = opcoes.Value.TamanhoPagina;
        DateTimeOffset? desde = null;
        string? depoisDoIdCrm = null;

        if (!execucao.Completa)
            desde = await contas.ObterUltimaModificacaoNoCrmAsync(cancellationToken) - opcoes.Value.MargemDeSeguranca;

        IReadOnlyList<DadosConta> pagina;
        do
        {
            pagina = await crm.ListarAlteradasAsync(desde, depoisDoIdCrm, tamanhoPagina, cancellationToken);
            if (pagina.Count == 0)
                break;

            await bus.InvokeAsync(new GravarContasSincronizadasRequest(command.ExecucaoId, pagina), cancellationToken);

            desde = pagina[^1].ModificadoNoCrmEm;
            depoisDoIdCrm = pagina[^1].IdCrm;
        }
        while (pagina.Count == tamanhoPagina);

        await bus.InvokeAsync(new ConcluirSincronizacaoDeContasRequest(command.ExecucaoId), cancellationToken);
    }
}
```

Os handlers de gravação e de conclusão estão em [DOMINIO.md](DOMINIO.md#2-sincronismo).

**Request síncrono que chama o Salesforce (sem transação):** o `AtualizarContaHandler`, na atualização imediata acima,
também em [DOMINIO.md](DOMINIO.md#atualização-imediata).

**Request que cria um lote (com transação):**

```csharp
namespace IntegrationHub.Application.Commands.Contas.AtualizarContasEmLote;

public sealed class AtualizarContasEmLoteHandler(
    IAtualizacaoEmLoteRepository atualizacoes,
    IFormatadorAtualizacaoEmLote formatador,
    IMessageBus bus,
    TimeProvider relogio)
{
    public async Task<Guid> Handle(AtualizarContasEmLoteRequest request, CancellationToken cancellationToken)
    {
        var conteudo = formatador.GerarConteudo(request.Registros, request.Via);
        var lote = AtualizacaoEmLote.Criar(
            ObjetoCrm.Conta, request.Via, [.. request.Registros.Select(r => r.IdCrm)], conteudo, request.SolicitadaPor,
            relogio.GetUtcNow());
        atualizacoes.Adicionar(lote);

        await bus.SendAsync(new EnviarAtualizacaoEmLoteCommand(lote.Id));

        return lote.Id;
    }
}
```

O mesmo `Request` atende os dois endpoints de lote: o controller informa a `Via` (`Collections` em
`atualizacoes-em-lote`, `Bulk` em `atualizacoes-em-massa`). O handler da fila, que envia por Collections ou pelo Bulk,
está em [CONECTORES.md](CONECTORES.md#9-lote-grande-bulk-api-20).

**Validator da atualização imediata** (um por objeto, sobre o `Request` plano; o lote da Fase 4 reaproveita as mesmas
regras do `RuleBuilderExtensions` para os campos de cada registro):

```csharp
namespace IntegrationHub.Application.Commands.Contas.AtualizarConta;

public sealed class AtualizarContaValidator : AbstractValidator<AtualizarContaRequest>
{
    public AtualizarContaValidator()
    {
        RuleFor(request => request.IdCrm).IdCrm();
        RuleFor(request => request)
            .Must(request => request.Nome is not null || request.Telefone is not null || request.Site is not null || request.Setor is not null)
            .WithMessage("Informe pelo menos um campo para atualizar.");
        RuleFor(request => request.Nome).TextoAlteravel(255);
        RuleFor(request => request.Telefone).TextoAlteravel(40);
        RuleFor(request => request.Site).TextoAlteravel(255);
        RuleFor(request => request.Setor).TextoAlteravel(255);
    }
}
```

- A regra "pelo menos um campo" é do objeto (`RuleFor(request => request)`), então o 400 sai na chave `""` de `errors`.
- O contato usa `EmailAlteravel()` no `Email`, `TextoAlteravel(40)` no `Telefone` e `TextoAlteravel(128)` no `Cargo`; a
  oportunidade, `TextoAlteravel(255)` na `Etapa` e, no `Valor`, `≥ 0` com até 2 casas decimais. A data e o número em
  formato errado não chegam ao validator: o model binding responde 400 antes.

```csharp
namespace IntegrationHub.Application.Commands.Contas.AtualizarContasEmLote;

public sealed class AtualizarContasEmLoteValidator : AbstractValidator<AtualizarContasEmLoteRequest>
{
    public AtualizarContasEmLoteValidator(IOptions<AtualizacoesEmLoteOptions> opcoes)
    {
        RuleFor(x => x.Registros).NotEmpty()
            .Must((request, registros) => registros.Count <= opcoes.Value.MaximoDeRegistros(request.Via))
            .WithMessage(request => $"Envie no máximo {opcoes.Value.MaximoDeRegistros(request.Via)} registros por lote.");
        RuleFor(x => x.Registros).Must(r => r.Select(c => c.IdCrm).Distinct().Count() == r.Count)
            .WithMessage("O mesmo registro aparece mais de uma vez no lote.");
        RuleForEach(x => x.Registros).ChildRules(registro =>
        {
            registro.RuleFor(r => r.IdCrm).IdCrm();
            registro.RuleFor(r => r.Campos.Nome).TextoAlteravel(255);
            // ... os demais campos, com as mesmas regras do AtualizarContaValidator
        });
    }
}
```

`Common/Validation/RuleBuilderExtensions.cs` guarda as regras repetidas:
- `IdUsuario()`: o id do Keycloak, um GUID com hífens (36 caracteres);
- `NomeUsuario()`: obrigatório, até 100 caracteres, sem os sinais e os caracteres de controle que o perfil de usuário do
  Keycloak recusa;
- `EmailUsuario()`: obrigatório, e-mail válido, até 254 caracteres;
- `IdCrm()`: exatamente 18 letras ou dígitos ASCII, com "Informe um ID do Salesforce com 18 caracteres."; o id curto, de
  15 caracteres, é recusado;
- `TextoAlteravel(tamanho)`: nulo passa (campo não informado); vazio ou só espaços ("'{PropertyName}' não pode ficar
  vazio."), `#N/A` sem diferenciar maiúsculas e com as pontas aparadas ("'{PropertyName}' não aceita o valor #N/A.") e
  acima do tamanho são recusados, parando na primeira regra quebrada (`CascadeMode.Stop`);
- `EmailAlteravel()`: `TextoAlteravel(80)` e o mesmo formato de e-mail do usuário, com "Informe um e-mail válido.";
- `PaginaDentroDoLimiteDoCrm(tamanhoPagina)`: no máximo 2.000 registros pulados (`(pagina - 1) * tamanhoPagina`, contado
  em `long`), com "Use filtros para ir além dos 2.000 primeiros registros.".

**Consulta na hora (sem transação, auditada):**

```csharp
namespace IntegrationHub.Application.Queries.Leads.ListarLeads;

public sealed class ListarLeadsHandler(ICrmLeadPort crm, IMessageBus bus)
{
    [NonTransactional]
    public async Task<PagedResponse<LeadDto>> Handle(ListarLeadsRequest request, CancellationToken cancellationToken)
    {
        // A lista não tem alvo, e o registro não guarda filtros nem a página.
        var registro = RegistrarAuditoriaRequest.Iniciar(
            AcaoAuditoria.Consultar, ObjetoAuditoria.Lead, request.Autor, new AlvoAuditoriaDto(null, null, null));
        PagedResponse<LeadDto> pagina;
        try
        {
            // Um lead a mais só indica que existe próxima página.
            var leads = await crm.ListarAsync(
                request.Nome, request.Status, (request.Pagina - 1) * request.TamanhoPagina, request.TamanhoPagina + 1, cancellationToken);
            pagina = PagedResponse<LeadDto>.Criar(leads, request.Pagina, request.TamanhoPagina);
        }
        catch (Exception)
        {
            // A consulta falhou: o registro fica como Falha, mesmo se quem chamou desistir da requisição.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        // A leitura terminou: o registro sai mesmo se quem chamou desistir da requisição.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);

        return pagina;
    }
}
```

```csharp
namespace IntegrationHub.Application.Queries.Leads.ListarLeads;

public sealed class ListarLeadsValidator : AbstractValidator<ListarLeadsRequest>
{
    public ListarLeadsValidator()
    {
        RuleFor(request => request.Nome).MaximumLength(80);
        RuleFor(request => request.Status).MaximumLength(80);
        RuleFor(request => request.Pagina)
            .Cascade(CascadeMode.Stop)
            .GreaterThanOrEqualTo(1)
            .PaginaDentroDoLimiteDoCrm(request => request.TamanhoPagina);
        RuleFor(request => request.TamanhoPagina).InclusiveBetween(1, 100);
    }
}
```

- `ListarLeadsRequest(Nome, Status, Autor, Pagina = 1, TamanhoPagina = 20)`: o autor vem antes dos parâmetros com valor
  padrão. O `ToString()` não leva o `Nome`, que é dado pessoal.

**Consulta na cópia local:**

```csharp
namespace IntegrationHub.Application.Queries.Contas.ObterConta;

public sealed class ObterContaHandler(IContaQueries contas)
{
    public async Task<ContaDto> Handle(ObterContaRequest request, CancellationToken cancellationToken) =>
        await contas.ObterAsync(request.IdCrm, cancellationToken)
            ?? throw new NotFoundException("contas.conta_nao_encontrada", $"Conta {request.IdCrm} não encontrada.");
}
```

```csharp
namespace IntegrationHub.Application.Common.Pagination;

public sealed record PagedResponse<T>(IReadOnlyList<T> Itens, int Pagina, int TamanhoPagina, bool TemProximaPagina)
{
    // Recebe até tamanhoPagina + 1 itens: o item a mais só indica que existe próxima página.
    public static PagedResponse<T> Criar(IReadOnlyList<T> itens, int pagina, int tamanhoPagina) =>
        new(itens.Take(tamanhoPagina).ToList(), pagina, tamanhoPagina, itens.Count > tamanhoPagina);
}
```

**Exportação (trabalho longo, sem transação):**

```csharp
namespace IntegrationHub.Application.Commands.Exportacoes.GerarExportacao;

public sealed class GerarExportacaoHandler(
    IExportacaoQueries exportacoes,
    IContaQueries contas,
    IContatoQueries contatos,
    IOportunidadeQueries oportunidades,
    IGeradorCsv csv,
    IMessageBus bus,
    IOptions<ExportacoesOptions> opcoes)
{
    [NonTransactional]
    public async Task Handle(GerarExportacaoCommand command, CancellationToken cancellationToken)
    {
        var exportacao = await exportacoes.ObterParaGeracaoAsync(command.ExportacaoId, cancellationToken);
        if (exportacao is null)
            return;

        var maximo = opcoes.Value.MaximoDeLinhas;
        var arquivo = exportacao.Objeto switch
        {
            ObjetoCrm.Conta => await csv.GerarAsync(
                contas.ListarParaExportacaoAsync(Filtro<FiltroContasDto>(exportacao), cancellationToken), maximo, cancellationToken),
            ObjetoCrm.Contato => await csv.GerarAsync(
                contatos.ListarParaExportacaoAsync(Filtro<FiltroContatosDto>(exportacao), cancellationToken), maximo, cancellationToken),
            ObjetoCrm.Oportunidade => await csv.GerarAsync(
                oportunidades.ListarParaExportacaoAsync(Filtro<FiltroOportunidadesDto>(exportacao), cancellationToken), maximo, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(command), exportacao.Objeto, null)
        };

        await bus.InvokeAsync(new FinalizarExportacaoRequest(exportacao.Id, arquivo), cancellationToken);
    }

    private static T Filtro<T>(ExportacaoParaGeracaoDto exportacao) =>
        JsonSerializer.Deserialize<T>(exportacao.Filtros)
            ?? throw new InvalidOperationException($"Filtros inválidos na exportação {exportacao.Id}.");
}
```

O `ArquivoCsvDto` traz o conteúdo, o total de linhas e se passou do máximo; o `FinalizarExportacaoHandler` conclui ou
marca `Falhou`.

## 8. Persistence

**Hoje:**

```
IntegrationHub.Persistence/
├─ Context/         IntegrationHubDbContext.cs (DbSet RegistrosAuditoria) · IntegrationHubDbContextOptions.cs
│                   IntegrationHubDbContextFactory.cs
├─ Helpers/         SchemaHelper.cs · LikeHelper.cs
├─ Configurations/  RegistroAuditoriaConfiguration.cs
├─ Repositories/    RegistroAuditoriaRepository.cs   (só Adicionar)
├─ Queries/         RegistroAuditoriaQueries.cs      (AsNoTracking, projeção para o RegistroAuditoriaDto)
├─ Migrations/      CriarTabelaRegistrosAuditoria (com o .Designer.cs) · IntegrationHubDbContextModelSnapshot.cs
└─ DependencyInjection.cs
```

```csharp
namespace IntegrationHub.Persistence.Helpers;

public static class SchemaHelper
{
    public const string SchemaAplicacao = "integrationhub";
    public const string SchemaWolverine = "wolverine";
    public const string TabelaHistoricoMigrations = "__ef_migrations_history";

    public const string RegistrosAuditoria = "registros_auditoria";
}
```

**Com as Fases 3 e 4**, entram as configurações, os repositórios, as queries e as tabelas das cópias locais, das
execuções, dos lotes e das exportações, e o schema do Hangfire:

```
IntegrationHub.Persistence/
├─ Context/
│  ├─ IntegrationHubDbContext.cs
│  ├─ IntegrationHubDbContextOptions.cs     (opções iguais no runtime e no dotnet ef)
│  └─ IntegrationHubDbContextFactory.cs     (só para o dotnet ef)
├─ Helpers/
│  ├─ SchemaHelper.cs
│  └─ LikeHelper.cs                         (escapa % e _ nas buscas por texto)
├─ Configurations/
│  ├─ ContaConfiguration.cs · ContatoConfiguration.cs · OportunidadeConfiguration.cs
│  └─ ExecucaoSincronizacaoConfiguration.cs · AtualizacaoEmLoteConfiguration.cs · ExportacaoConfiguration.cs
├─ Repositories/
│  ├─ ContaRepository.cs · ContatoRepository.cs · OportunidadeRepository.cs
│  └─ ExecucaoSincronizacaoRepository.cs · AtualizacaoEmLoteRepository.cs · ExportacaoRepository.cs
├─ Queries/
│  ├─ ContaQueries.cs · ContatoQueries.cs · OportunidadeQueries.cs
│  └─ ExecucaoSincronizacaoQueries.cs · AtualizacaoEmLoteQueries.cs · ExportacaoQueries.cs
├─ Migrations/
└─ DependencyInjection.cs
```

```csharp
namespace IntegrationHub.Persistence.Helpers;

public static class SchemaHelper
{
    public const string SchemaAplicacao = "integrationhub";
    public const string SchemaWolverine = "wolverine";
    public const string SchemaHangfire = "hangfire";                 // com o Hangfire
    public const string TabelaHistoricoMigrations = "__ef_migrations_history";

    public const string RegistrosAuditoria = "registros_auditoria";
    public const string Contas = "contas";
    public const string Contatos = "contatos";
    public const string Oportunidades = "oportunidades";
    public const string ExecucoesSincronizacao = "execucoes_sincronizacao";
    public const string AtualizacoesEmLote = "atualizacoes_em_lote";
    public const string AtualizacoesEmLoteFalhas = "atualizacoes_em_lote_falhas";
    public const string Exportacoes = "exportacoes";
}
```

```csharp
namespace IntegrationHub.Persistence.Configurations;

public sealed class ContaConfiguration : IEntityTypeConfiguration<Conta>
{
    public void Configure(EntityTypeBuilder<Conta> builder)
    {
        builder.ToTable(SchemaHelper.Contas, SchemaHelper.SchemaAplicacao);
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.IdCrm).HasMaxLength(18);
        builder.Property(c => c.Nome).HasMaxLength(255);
        builder.Property(c => c.NumeroConta).HasMaxLength(40);
        builder.Property(c => c.Tipo).HasMaxLength(255);
        builder.Property(c => c.Setor).HasMaxLength(255);
        builder.Property(c => c.Telefone).HasMaxLength(40);
        builder.Property(c => c.Site).HasMaxLength(255);
        builder.Property(c => c.Cidade).HasMaxLength(40);
        builder.Property(c => c.Estado).HasMaxLength(80);
        builder.Property(c => c.Pais).HasMaxLength(80);

        // Npgsql mapeia uint com IsRowVersion para a coluna de sistema xmin.
        builder.Property<uint>("Versao").IsRowVersion();

        builder.HasIndex(c => c.IdCrm).IsUnique();
        builder.HasIndex(c => c.ModificadoNoCrmEm);
        builder.HasIndex(c => c.SincronizadoEm);
        builder.HasIndex(c => c.Nome);
    }
}
```

```csharp
namespace IntegrationHub.Persistence.Repositories;

public sealed class ContaRepository(IntegrationHubDbContext contexto) : IContaRepository, IInjectScoped
{
    public async Task<IReadOnlyDictionary<string, Conta>> ObterPorIdsCrmAsync(
        IReadOnlyCollection<string> idsCrm, CancellationToken cancellationToken) =>
        await contexto.Contas.Where(c => idsCrm.Contains(c.IdCrm)).ToDictionaryAsync(c => c.IdCrm, cancellationToken);

    public Task<int> MarcarNaoSincronizadasComoExcluidasAsync(DateTimeOffset sincronizadasAntesDe, CancellationToken cancellationToken) =>
        contexto.Contas
            .Where(c => !c.ExcluidoNoCrm && c.SincronizadoEm < sincronizadasAntesDe)
            .ExecuteUpdateAsync(c => c.SetProperty(conta => conta.ExcluidoNoCrm, true), cancellationToken);

    public void Adicionar(Conta conta) => contexto.Contas.Add(conta);
}
```

```csharp
namespace IntegrationHub.Persistence.Queries;

public sealed class ContaQueries(IntegrationHubDbContext contexto) : IContaQueries, IInjectScoped
{
    public async Task<PagedResponse<ContaDto>> ListarAsync(ListarContasRequest filtro, CancellationToken cancellationToken)
    {
        var contas = await Filtrar(filtro.Nome, filtro.Setor, filtro.IncluirExcluidos)
            .OrderBy(c => c.Nome).ThenBy(c => c.IdCrm)
            .Skip((filtro.Pagina - 1) * filtro.TamanhoPagina)
            .Take(filtro.TamanhoPagina + 1)
            .Select(ParaDto)
            .ToListAsync(cancellationToken);

        return PagedResponse<ContaDto>.Criar(contas, filtro.Pagina, filtro.TamanhoPagina);
    }

    public IAsyncEnumerable<ContaDto> ListarParaExportacaoAsync(FiltroContasDto filtro, CancellationToken cancellationToken) =>
        Filtrar(filtro.Nome, filtro.Setor, filtro.IncluirExcluidos)
            .OrderBy(c => c.Nome).ThenBy(c => c.IdCrm)
            .Select(ParaDto)
            .AsAsyncEnumerable();

    public Task<DateTimeOffset?> ObterUltimaModificacaoNoCrmAsync(CancellationToken cancellationToken) =>
        contexto.Contas.MaxAsync(c => (DateTimeOffset?)c.ModificadoNoCrmEm, cancellationToken);

    // ObterAsync segue o mesmo formato, filtrando pelo IdCrm.

    private IQueryable<Conta> Filtrar(string? nome, string? setor, bool incluirExcluidos)
    {
        var consulta = contexto.Contas.AsNoTracking();

        if (!incluirExcluidos)
            consulta = consulta.Where(c => !c.ExcluidoNoCrm);
        if (!string.IsNullOrWhiteSpace(nome))
            consulta = consulta.Where(c => EF.Functions.ILike(c.Nome, LikeHelper.ComecaCom(nome), LikeHelper.Escape));
        if (!string.IsNullOrWhiteSpace(setor))
            consulta = consulta.Where(c => c.Setor == setor);

        return consulta;
    }

    private static readonly Expression<Func<Conta, ContaDto>> ParaDto = c => new ContaDto(
        c.IdCrm, c.Nome, c.NumeroConta, c.Tipo, c.Setor, c.Telefone, c.Site, c.Cidade, c.Estado, c.Pais,
        c.ModificadoNoCrmEm, c.ExcluidoNoCrm, c.SincronizadoEm);
}
```

**Regras:**
- **Nomes de schema e tabela só pelo `SchemaHelper`.** Nenhuma string de tabela espalhada pelo código.
- **Mapeamento:** um arquivo por entidade em `Configurations/`, com construtor sem parâmetros, aplicado com
  `ApplyConfigurationsFromAssembly`. As falhas do lote são um `OwnsMany` da `AtualizacaoEmLote`, na tabela
  `atualizacoes_em_lote_falhas`.
- **Índices das cópias locais:** `IdCrm` único, `ModificadoNoCrmEm` (marca d'água), `SincronizadoEm` (sincronização
  completa), `ContaIdCrm` (contatos e oportunidades) e os campos usados como filtro.
- **Busca por texto:** sempre com `LikeHelper.ComecaCom`, que escapa `%` e `_` digitados pelo usuário.
- **Alteração em massa** (`ExecuteUpdateAsync`): só em operações de limpeza ou reconciliação documentadas, nunca junto
  com alterações rastreadas da mesma entidade na mesma transação.
- **Exportação:** a consulta de situação projeta só os metadados; o `Arquivo` (`bytea`) só é lido no download.
- **Repositório e query service:** `public sealed`, marcados com `IInjectScoped`. O registro é pelo tipo, então o
  Wolverine enxerga o `DbContext` e aplica a transação.
- **`DbContext` com o Wolverine:** o `AddPersistence` registra o contexto com `AddDbContext` e
  `optionsLifetime: ServiceLifetime.Singleton`. Com as opções `Scoped` (o padrão), o Wolverine recusa gerar o handler com
  transação; o `AddDbContextWithWolverineIntegration` também funcionaria, mas levaria o Wolverine ao Jobs, que ainda não
  o usa.
- **Enum como texto** (`HasConversion<string>()` com tamanho): o registro continua legível e não depende da ordem do
  enum. Lista de texto em `text[]`.
- **Migrations só pelo `dotnet ef`**, nunca na subida da aplicação
  ([DESENVOLVIMENTO-LOCAL.md](DESENVOLVIMENTO-LOCAL.md#6-migrations)), com o `dotnet-ef` na mesma versão do EF Core. O
  `IntegrationHubDbContextFactory` deixa o `dotnet ef` trabalhar sem subir a Api e **repete as mesmas opções do runtime**
  (Npgsql, `UseSnakeCaseNamingConvention`, tabela de histórico); sem isso a migration sai com nomes diferentes.
- **Migrations são código gerado:** a migration, o `.Designer.cs` e o snapshot saem do comando e não são editados à mão
  (nem para seguir estas convenções); o SQL é revisado com `dotnet ef migrations script` antes do commit.
- **Tabelas das bibliotecas:** as tabelas do Wolverine e do Hangfire são criadas pelas próprias bibliotecas, nos schemas
  `wolverine` (na subida da Api) e `hangfire` (quando o Hangfire entrar) ([ADR-0027](adr/0027-migrations-por-comando.md)).

## 9. Infrastructure

```
IntegrationHub.Infrastructure/
├─ Csv/GeradorCsv.cs        (Fase 4: implementa IGeradorCsv com CsvHelper, IInjectSingleton)
└─ DependencyInjection.cs   (hoje: ConfigurarWolverineComum com a persistência no PostgreSQL, a transação do EF Core,
                             a validação e a descoberta dos handlers; depois, RabbitMQ, filas, retry, DLQ e o
                             armazenamento do Hangfire)
```

Detalhes em [FILAS.md](FILAS.md) e [JOBS.md](JOBS.md).

## 10. Connectors e Identity

**Identity** ([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)): o adapter do Keycloak, provedor de
identidade do hub, num projeto próprio que só a Api referencia, com a mesma estrutura de um conector, mas fora da lista
de conectores do `GET /api/v1/status`.

```
IntegrationHub.Identity/
├─ Adapters/        KeycloakUsuarioAdapter               (IUsuarioPort, IInjectScoped)
├─ Authentication/  IKeycloakTokenProvider · KeycloakTokenProvider (IInjectSingleton) · KeycloakAutenticacaoHandler
├─ Http/            KeycloakAdminClient (HttpClient tipado) · KeycloakIndisponivelHandler
├─ Options/         KeycloakOptions                      (seção Identidade:Keycloak)
├─ ExternalModels/  UserRepresentation · RoleRepresentation · CredentialRepresentation · ErrorRepresentation · TokenResposta
├─ Mappers/         UsuarioMapper                        (representação ↔ DTO; papéis ↔ perfil)
└─ DependencyInjection.cs                                 (AddKeycloakIdentity)
```

- **Registro** (`AddKeycloakIdentity`, chamado só pela Api): `KeycloakOptions` validadas na subida (`UrlBase` e
  `ClientSecret` obrigatórios, `https` fora do `Development`); `HybridCache` para o token; um cliente nomeado para o
  token (`keycloak-token`) e o `KeycloakAdminClient`, os dois com `AddStandardResilienceHandler` (5 s por tentativa, 10 s no
  total, duas novas tentativas só nos métodos seguros); o `KeycloakIndisponivelHandler` por fora do
  `KeycloakAutenticacaoHandler`.
- **Token:** `HybridCache.GetOrCreateAsync` com `DisableDistributedCache` e 4 min de validade, pedido com
  `scope=kc-admin-api`. O 401 da Admin API descarta o token e repete uma vez. Erro de servidor no pedido do token vira
  indisponível (503); outra recusa é a credencial recusada (500).
- **Tradução:** 404 → `null` na leitura e `NotFoundException` na escrita; 409 → `ConflictException`; 400 →
  `ValidationException` com uma mensagem fixa (só o `errorMessage` do Keycloak vai para o log, sem os `params`); 401 e
  403 → `InvalidOperationException` sem o corpo (500); erro de servidor, conexão recusada e demora → a
  `ServiceUnavailableException("usuarios.keycloak_indisponivel", ...)` do `KeycloakIndisponivelHandler` (503).
- **Ordem segura:** trocar o perfil dá o papel novo antes de tirar o antigo; encerrar as sessões é o último passo, de
  melhor esforço (`Warning` com o id, sem lançar).
- **Logs:** só o id do usuário e o status HTTP; nunca nome, e-mail, termo de busca, corpo ou senha. A query string
  (`search`, `email`) já sai mascarada nos logs e traces do `HttpClient`.

**Salesforce** ([ADR-0042](adr/0042-conector-salesforce-sincrono.md)): o conector das consultas na hora e da atualização
imediata, que só a Api registra até a Fase 3.

```
IntegrationHub.Connectors.Salesforce/
├─ Adapters/        SalesforceLeadAdapter · SalesforceCasoAdapter · SalesforceProdutoAdapter
│                   SalesforceContaAdapter · SalesforceContatoAdapter · SalesforceOportunidadeAdapter   (IInjectScoped)
├─ Authentication/  ISalesforceTokenProvider · SalesforceTokenProvider (IInjectSingleton) · SalesforceAutenticacaoHandler
├─ Http/            SalesforceClient (HttpClient tipado) · SalesforceIndisponivelHandler · SalesforceUsoApiHandler
├─ Options/         SalesforceOptions                    (seção Conectores:Salesforce)
├─ Helpers/         SoqlHelper · DataHoraHelper
├─ ExternalModels/  RespostaConsulta · LeadRegistro · CaseRegistro · Product2Registro · PricebookEntryRegistro
│                   Pricebook2Registro · AccountCampos · ContactCampos · OpportunityCampos · ErroSalesforce · TokenResposta
├─ Mappers/         LeadMapper · CasoMapper · ProdutoMapper · ContaMapper · ContatoMapper · OportunidadeMapper
└─ DependencyInjection.cs                                 (AddSalesforceConnector(configuracao))
```

- **Registro** (`AddSalesforceConnector(builder.Configuration)`, chamado só pela Api): `SalesforceOptions` validadas na
  subida (`UrlDoDominio`, `ClientId` e `ClientSecret` obrigatórios, `https` fora do `Development`); `HybridCache` para o
  token; o cliente nomeado do token (`salesforce-token`) e o `SalesforceClient`, os dois com `AddStandardResilienceHandler`
  (10 s por tentativa, 30 s no total, duas novas tentativas só no `GET`); os handlers, de fora para dentro,
  `SalesforceIndisponivelHandler` → `SalesforceAutenticacaoHandler` → `SalesforceUsoApiHandler`.
- **Tradução** no `SalesforceClient`: a recusa do `PATCH` (400) e o 404 viram resultado
  (`ResultadoAtualizacaoRegistroDto`); a falha técnica vira exceção sem corpo, SOQL nem valor; a indisponibilidade vira a
  `ServiceUnavailableException("comum.salesforce_indisponivel", ...)` do `SalesforceIndisponivelHandler` (503).
- **Adapters:** montam o SOQL com campos, filtros e ordem fixos e os valores pelo `SoqlHelper`, e mapeiam o modelo externo
  para o DTO; leitura de registro que não existe devolve `null`.

Detalhes em [CONECTORES.md](CONECTORES.md).

## 11. Api

```
IntegrationHub.Api/
├─ Controllers/
│  ├─ ApiControllerBase.cs
│  └─ v1/  StatusController · UsuariosController · AuditoriaController
│          LeadsController · CasosController · ProdutosController             (consultas na hora)
│          ContasController · ContatosController · OportunidadesController    (atualização imediata)
│          (Fases 3 e 4: SincronizacoesController · AtualizacoesEmLoteController · ExportacoesController)
├─ Authorization/  Politicas (HubAnalista, HubAdmin) · RateLimitPolicies · KeycloakRolesClaimsTransformation
├─ Bootstrap/      AdministradorInicialHostedService (primeiro administrador na subida)
├─ ErrorHandling/  ProblemDetailsExceptionHandler · AutorizacaoProblemDetails · CodigosErro · TitulosErro
├─ HealthChecks/   RabbitMqHealthCheck · KeycloakHealthCheck · Dependencias (nomes e tag)
├─ Status/         InformacoesAplicacao · DependenciasService
├─ Swagger/        ConfigureSwaggerOptions
├─ Properties/launchSettings.json   (porta 5000)
├─ appsettings.json · appsettings.Development.json
├─ DependencyInjection.cs
└─ Program.cs
```

```csharp
namespace IntegrationHub.Api.Controllers.v1;

// Dados pessoais e a senha temporária nunca ficam em cache.
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/usuarios")]
[Authorize(Policy = Politicas.HubAdmin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UsuariosController(IMessageBus bus) : ApiControllerBase
{
    [HttpPost]
    [EndpointSummary("Cria o usuário no Keycloak com o perfil escolhido e devolve a senha temporária, uma única vez")]
    [ProducesResponseType<UsuarioCriadoDto>(StatusCodes.Status201Created)]
    public async Task<CreatedAtActionResult> Criar(NovoUsuarioDto dto, CancellationToken cancellationToken)
    {
        var criado = await bus.InvokeAsync<UsuarioCriadoDto>(
            new CriarUsuarioRequest(dto.Nome.Trim(), dto.Sobrenome.Trim(), dto.Email.Trim(), dto.Perfil, Autor), cancellationToken);

        return CreatedAtAction(nameof(Obter), new { id = criado.Id }, criado);
    }

    [HttpPost("{id}/desativacoes")]
    [EndpointSummary("Desativa o usuário no Keycloak e encerra as sessões dele")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> Desativar(string id, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new DesativarUsuarioRequest(id, Autor), cancellationToken);

        return NoContent();
    }

    // Listar, Obter, Editar, TrocarPerfil, Reativar, RedefinirSenha e Excluir seguem o mesmo formato.
}
```

Os controllers do Salesforce declaram a policy e a política `salesforce` no controller inteiro. O da atualização
imediata monta o `Request` plano com o autor, a partir do corpo, aparando os textos:

```csharp
namespace IntegrationHub.Api.Controllers.v1;

// Cada atualização gasta a cota do Salesforce. O idCrm inválido chega ao validator, que responde 400 sem chamar o
// Salesforce; o texto aparado que ficar vazio também.
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/contas")]
[Authorize(Policy = Politicas.HubAdmin)]
[EnableRateLimiting(RateLimitPolicies.Salesforce)]
public sealed class ContasController(IMessageBus bus) : ApiControllerBase
{
    [HttpPatch("{idCrm}")]
    [EndpointSummary("Atualiza os campos informados da conta, com a resposta direto do Salesforce")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> Atualizar(string idCrm, CamposContaDto campos, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(
            new AtualizarContaRequest(idCrm, campos.Nome?.Trim(), campos.Telefone?.Trim(), campos.Site?.Trim(), campos.Setor?.Trim(), Autor),
            cancellationToken);

        return NoContent();
    }
}
```

- **Consultas na hora** (`LeadsController`, `CasosController` e `ProdutosController`): `Politicas.HubAnalista` e a
  política `salesforce` no controller; os filtros de texto passam pelo `Filtro(...)` do `ApiControllerBase`, que apara e
  troca o vazio por `null`; leads e casos levam o `ResponseCache` com `NoStore`. O `{idCrm}` não tem restrição de rota: o
  validator responde 400 sem chamar o Salesforce.

Nas Fases 3 e 4, o `ContasController` ganha as rotas da cópia local, dos lotes e das exportações, com a policy de cada
action pelo papel (leitura e exportação com `hub.analista`, o resto com `hub.admin`); a política `salesforce` passa então
às actions que chamam o Salesforce:

```csharp
namespace IntegrationHub.Api.Controllers.v1;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/contas")]
public sealed class ContasController(IMessageBus bus) : ApiControllerBase
{
    [HttpGet]
    [Authorize(Policy = Politicas.HubAnalista)]
    [EndpointSummary("Lista as contas da cópia local")]
    [ProducesResponseType<PagedResponse<ContaDto>>(StatusCodes.Status200OK)]
    public Task<PagedResponse<ContaDto>> Listar([FromQuery] ListarContasRequest request, CancellationToken cancellationToken) =>
        bus.InvokeAsync<PagedResponse<ContaDto>>(request, cancellationToken);

    [HttpGet("{idCrm}")]
    [Authorize(Policy = Politicas.HubAnalista)]
    [EndpointSummary("Obtém uma conta da cópia local")]
    [ProducesResponseType<ContaDto>(StatusCodes.Status200OK)]
    public Task<ContaDto> Obter(string idCrm, CancellationToken cancellationToken) =>
        bus.InvokeAsync<ContaDto>(new ObterContaRequest(idCrm), cancellationToken);

    // Atualizar (PATCH), como acima, com [Authorize(Policy = Politicas.HubAdmin)] e a política salesforce na action.

    [HttpPost("sincronizacoes")]
    [Authorize(Policy = Politicas.HubAdmin)]
    [EndpointSummary("Inicia a sincronização das contas com o Salesforce")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Sincronizar([FromQuery] bool completa, CancellationToken cancellationToken)
    {
        var id = await bus.InvokeAsync<Guid>(new IniciarSincronizacaoRequest(ObjetoCrm.Conta, completa), cancellationToken);
        return AcceptedAtAction(nameof(SincronizacoesController.Obter), "Sincronizacoes", new { id, version = "1.0" }, null);
    }

    [HttpPost("atualizacoes-em-lote")]
    [Authorize(Policy = Politicas.HubAdmin)]
    [EndpointSummary("Atualiza até 2.000 contas no Salesforce pelo sObject Collections")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public Task<IActionResult> AtualizarEmLote(
        [FromBody] IReadOnlyList<AtualizacaoContaDto> registros, CancellationToken cancellationToken) =>
        CriarLoteAsync(registros, ViaAtualizacao.Collections, cancellationToken);

    [HttpPost("atualizacoes-em-massa")]
    [Authorize(Policy = Politicas.HubAdmin)]
    [EndpointSummary("Atualiza até 10.000 contas no Salesforce pelo Bulk API 2.0")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public Task<IActionResult> AtualizarEmMassa(
        [FromBody] IReadOnlyList<AtualizacaoContaDto> registros, CancellationToken cancellationToken) =>
        CriarLoteAsync(registros, ViaAtualizacao.Bulk, cancellationToken);

    [HttpPost("exportacoes")]
    [Authorize(Policy = Politicas.HubAnalista)]
    [EndpointSummary("Gera um CSV das contas da cópia local")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Exportar([FromQuery] FiltroContasDto filtro, CancellationToken cancellationToken)
    {
        var id = await bus.InvokeAsync<Guid>(new ExportarContasRequest(filtro, UsuarioId), cancellationToken);
        return AcceptedAtAction(nameof(ExportacoesController.Obter), "Exportacoes", new { id, version = "1.0" }, null);
    }

    private async Task<IActionResult> CriarLoteAsync(
        IReadOnlyList<AtualizacaoContaDto> registros, ViaAtualizacao via, CancellationToken cancellationToken)
    {
        var id = await bus.InvokeAsync<Guid>(new AtualizarContasEmLoteRequest(registros, via, UsuarioId), cancellationToken);
        return AcceptedAtAction(nameof(AtualizacoesEmLoteController.Obter), "AtualizacoesEmLote", new { id, version = "1.0" }, null);
    }
}
```

**Regras dos controllers:**
- **Herança:** todos herdam `ApiControllerBase`, que traz:
  - `[ApiController]` e `[Authorize]`;
  - os erros comuns no Swagger (`ProducesResponseType<ProblemDetails>` com `application/problem+json`), sem
    `[Produces("application/json")]`, que trocaria o tipo dos ProblemDetails;
  - as propriedades `UsuarioId` (claim `sub`) e `Autor` (o `sub` e o nome do token, claim `name` ou, sem ela, o
    `preferred_username`), que vai no `Request` das ações auditadas.
- **Limite `por-usuario`:** é o limitador global, configurado no `DependencyInjection.cs`; não vai em atributo.
- **Versão:** `[ApiVersion(1.0)]` e pasta `v1`.
- **Toda action** tem a policy de um dos dois papéis (`Politicas.HubAnalista` ou `Politicas.HubAdmin`, na action ou
  no controller inteiro), `[EndpointSummary]` e `ProducesResponseType`.
- **Dados pessoais ou segredo na resposta:** `[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]` no
  controller (`Cache-Control: no-store,no-cache`).
- **Rotas que gastam cota do Salesforce** (consulta na hora e atualização imediata; o sincronismo manual na Fase 3) levam
  `[EnableRateLimiting(RateLimitPolicies.Salesforce)]`: 30 requisições por minuto por usuário, somadas, além do limite
  global `por-usuario` ([SEGURANCA.md](SEGURANCA.md#3-rate-limit-e-cors)).
- **Corpo da action:** só monta o Request (aparando os textos do corpo com `Trim`) e chama o mediator. Sem `try/catch` e
  sem `ModelState`.

## 12. Jobs

Hoje o Jobs só sobe com as camadas de baixo, sem job nem Wolverine; os jobs entram com o Hangfire (o processo será
revisto no início da Fase 3, [ROADMAP.md](ROADMAP.md#proposta-processos-api-workers-e-scheduler)):

```
IntegrationHub.Jobs/
├─ RecurringJobs/
│  ├─ SincronizarCrmJob.cs
│  ├─ AcompanharAtualizacoesEmLoteJob.cs
│  ├─ ExpirarExportacoesJob.cs
│  └─ AgendaDeJobs.cs                 (registra os jobs recorrentes)
├─ appsettings.json
├─ DependencyInjection.cs
└─ Program.cs
```

```csharp
namespace IntegrationHub.Jobs.RecurringJobs;

[DisableConcurrentExecution(timeoutInSeconds: 60)]
[AutomaticRetry(Attempts = 0)]
public sealed class SincronizarCrmJob(IMessageBus bus)
{
    public Task ExecutarAsync(CancellationToken cancellationToken) =>
        bus.InvokeAsync(new IniciarSincronizacoesAgendadasRequest(), cancellationToken);
}
```

O job é fino como um controller: só chama o mediator, e a regra fica no `Application`. Detalhes em [JOBS.md](JOBS.md).

## 13. DependencyInjection.cs

```
Api/Program.cs  ─► Api/DependencyInjection.cs  ─┬─► Application · Persistence · Infrastructure
Jobs/Program.cs ─► Jobs/DependencyInjection.cs ─┘
Api/DependencyInjection.cs ─► Identity · Connectors.Salesforce   (só a Api; o Jobs volta a registrar o conector na Fase 3)
Bff/Program.cs  ─► Bff/DependencyInjection.cs       (sem referência a outro projeto)
```

| Projeto | O que registra |
|---|---|
| `Api` | Telemetria, health checks, autenticação, policies (`hub.analista` e `hub.admin`), rate limit, CORS, proxy confiável, controllers, ProblemDetails, versionamento, Swagger, Wolverine (sem consumir filas, com o `AlwaysUseServiceLocationFor` do `IUsuarioPort` e dos seis `ICrm*Port`), o serviço do primeiro administrador (`AddHostedService`) e as camadas de baixo, inclusive o `Identity` e o conector do Salesforce (`AddSalesforceConnector(builder.Configuration)`). O painel do Hangfire fica no Bff ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md)) |
| `Jobs` | Hoje, só o relógio e as camadas de baixo (sem o `Identity` e sem o conector do Salesforce: a referência ao projeto continua, mas o `AddSalesforceConnector` volta na Fase 3, quando o primeiro job usar o Salesforce, para a validação na subida não exigir as credenciais num processo que não as usa); com o Hangfire, telemetria, servidor do Hangfire e jobs recorrentes, Wolverine (consumindo as filas) |
| `Bff` | Telemetria, options validadas na subida, login (OIDC e cookie) com a renovação do token, policies, `/alive`, a sessão do app (`/bff/sessao`), o logout com antiforgery, a entrega do app Angular, a página de erro, a tela do Swagger e o repasse do YARP. Registra os serviços um a um, sem as interfaces `IInject*`, porque não referencia o `Application` ([ADR-0040](adr/0040-front-end-angular-com-bff.md)) |
| `Application` | Options (hoje o `BootstrapOptions`, sem validação na subida; nas Fases 3 e 4, `SincronismoOptions`, `AtualizacoesEmLoteOptions` e `ExportacoesOptions`), idioma pt-BR do FluentValidation e `AddInjectableServices` do próprio assembly |
| `Persistence` | `IntegrationHubDbContext` (`AddDbContext` com `optionsLifetime: ServiceLifetime.Singleton`, para a transação do Wolverine) e `AddInjectableServices` |
| `Infrastructure` | `ConfigurarWolverineComum` (persistência no PostgreSQL, transação do EF Core, validação, descoberta dos handlers e `Solo` no dev; a partir da Fase 3, RabbitMQ, filas e políticas de erro), armazenamento do Hangfire e `AddInjectableServices` (gerador de CSV) |
| `Identity` | `AddKeycloakIdentity`: `KeycloakOptions` validadas na subida, HybridCache, o cliente do token e o `KeycloakAdminClient` com os handlers e a resiliência, e `AddInjectableServices` |
| `Connectors.Salesforce` | `AddSalesforceConnector(configuracao)`: `SalesforceOptions` validadas na subida, HybridCache, o cliente do token e o `SalesforceClient` com os handlers e a resiliência, e `AddInjectableServices` |

```csharp
// IntegrationHub.Api/Program.cs
var builder = WebApplication.CreateBuilder(args);

builder.AddIntegrationHubApi();

var app = builder.Build();

app.UseIntegrationHubApi();

await app.RunAsync();
```

```csharp
// IntegrationHub.Jobs/Program.cs
var builder = Host.CreateApplicationBuilder(args);

builder.AddIntegrationHubJobs();

var host = builder.Build();

host.UseIntegrationHubJobs();

await host.RunAsync();
```

`TimeProvider.System` é registrado nos dois executáveis. Nenhum `DependencyInjection.cs` aplica migration.

## 14. Front-end (Angular)

O app Angular é o `IntegrationHub.Web`, um workspace do Angular CLI fora da `.slnx`, entregue pelo `IntegrationHub.Bff`.
O token fica no Bff e nunca chega ao app ([ADR-0040](adr/0040-front-end-angular-com-bff.md)). Angular 22, com Angular
Material.

```
src/app/
├─ app.ts · app.html · app.scss · app.spec.ts · app.config.ts · app.routes.ts
├─ core/        o que é do app inteiro: sessão, interceptors, guards, layout, menu e tema
├─ shared/      apresentação reutilizável, sem regra de área (cartão de aviso e formatos)
└─ features/
   ├─ status/   status.routes.ts · pagina-status/ · dados/ · regras/ · componentes/
   └─ avisos/   avisos.routes.ts · acesso-negado/ · nao-encontrada/
```

- **Três pastas em `src/app`:** `core/` para o que é do app inteiro, `shared/` para a apresentação reutilizável e
  `features/<area>/` para cada área, com o `<area>.routes.ts`, carregada por rotas lazy no `app.routes.ts`. Nada solto
  na raiz de `src/app` além dos `app.*` (componente raiz, configuração e rotas).
- **Separações:**
  - a página (`pagina-<nome>/`) é a dona do estado da tela e busca os dados por um serviço da própria área (`dados/`);
  - o componente de apresentação (`componentes/`) só tem inputs e outputs;
  - nenhum componente usa `HttpClient` direto: só os serviços;
  - a regra de tela (cálculos, rótulos, formatos e "Sem dados") fica em TypeScript puro, em `regras/` ou em
    `shared/formatos/`, sem importar o Angular, e é testada sem DOM.
- **Angular atual:** componentes standalone, signals para o estado (`signal`, `computed`), `input()` e `output()`,
  controle de fluxo nativo (`@if`, `@for`) e `inject()`. Sem `NgModule` e sem `any`. O `OnPush` é o padrão do Angular 22:
  ninguém escreve `changeDetection`, e `ChangeDetectionStrategy.Eager` e `Default` são proibidos.
- **Chamadas ao Bff:** o `csrfInterceptor` põe o `X-CSRF: 1` nas chamadas a `/api/` e `/bff/`, e o
  `sessaoExpiradaInterceptor` leva todo 401 ao login, com recarga completa e a volta à mesma página. O `SessaoService`
  carrega `GET /bff/sessao` uma vez, na subida, e o `papelGuard` manda para a `/acesso-negado` quem não tem o papel.
- **Nomes:** a R9 da [seção 2](#2-nomes): negócio em português e papel técnico em inglês (`PainelResumoComponent`,
  `StatusService`, `papelGuard`), com arquivos e pastas em kebab-case (`painel-resumo.component.ts`,
  `historico-sessao.ts`). O `angular.json` faz o `ng generate` gerar nesse padrão (`type` em componente e serviço,
  `typeSeparator: "."` em guard e interceptor).
- **Gerar pelo Angular CLI:** componente, serviço, guard e interceptor saem do `ng generate`, por exemplo
  `npm --prefix src/IntegrationHub.Web run ng -- generate component features/status/componentes/painel-resumo`.
- **Visual:** Angular Material com o tema verde do app (`_theme-colors.scss` e `styles.scss`), claro e escuro pelo
  `color-scheme` do `<html>`, e os ícones da fonte outlined do `material-icons`.
- **Testes:** cada regra, serviço, guard e interceptor tem o seu `.spec.ts`, e o `FrontEndTests` confere. Componente com
  interação é testado com o harness do Angular Material ou do CDK ([TESTES.md](TESTES.md#9-projeto-bff-e-app-angular)).
  O runner é o Vitest, o padrão do Angular CLI.
- **Gate de toda mudança no front-end,** sem erros nem warnings, além do `dotnet build` e do `dotnet test`:

```powershell
npm --prefix src/IntegrationHub.Web run build
npm --prefix src/IntegrationHub.Web run lint -- --max-warnings 0
npm --prefix src/IntegrationHub.Web run knip
npm --prefix src/IntegrationHub.Web test -- --watch=false
```

## 15. Referências

| Tema | Link oficial |
|---|---|
| `TimeProvider` e por que injetá-lo | [What is TimeProvider?](https://learn.microsoft.com/dotnet/standard/datetime/timeprovider-overview) |
| `FakeTimeProvider` nos testes | [Testing with FakeTimeProvider](https://learn.microsoft.com/dotnet/core/extensions/timeprovider-testing) |
| `Guid.CreateVersion7` | [Guid.CreateVersion7](https://learn.microsoft.com/dotnet/api/system.guid.createversion7?view=net-10.0) |
| `DateTimeOffset`, `DateOnly` | [Compare types related to date and time](https://learn.microsoft.com/dotnet/standard/datetime/choosing-between-datetime), [DateOnly e TimeOnly](https://learn.microsoft.com/dotnet/standard/datetime/how-to-use-dateonly-timeonly) |
| Fusos IANA e ICU | [FindSystemTimeZoneById](https://learn.microsoft.com/dotnet/api/system.timezoneinfo.findsystemtimezonebyid?view=net-10.0), [Globalization and ICU](https://learn.microsoft.com/dotnet/core/extensions/globalization-icu) |
| Transação automática e `[NonTransactional]` | [Wolverine: EF Core transactional middleware](https://wolverinefx.net/guide/durability/efcore/transactional-middleware.html) |
| Mediator e `InvokeAsync<T>` | [Wolverine as Mediator](https://wolverinefx.net/tutorials/mediator.html), [Message Bus](https://wolverinefx.net/guide/messaging/message-bus.html) |
| Scrutor | [Scrutor: Scanning](https://github.com/khellang/Scrutor#scanning) |
| FluentValidation | [Collections](https://docs.fluentvalidation.net/en/latest/collections.html), [Custom validators](https://docs.fluentvalidation.net/en/latest/custom-validators.html), [Localization](https://docs.fluentvalidation.net/en/latest/localization.html) |
| EF Core | [Owned entity types](https://learn.microsoft.com/ef/core/modeling/owned-entities), [Backing fields](https://learn.microsoft.com/ef/core/modeling/backing-field), [Concurrency](https://learn.microsoft.com/ef/core/saving/concurrency), [Design-time DbContext](https://learn.microsoft.com/ef/core/cli/dbcontext-creation) |
| Npgsql | [Date and time](https://www.npgsql.org/doc/types/datetime.html), [xmin](https://www.npgsql.org/efcore/modeling/concurrency.html), [ILike](https://www.npgsql.org/efcore/misc/collations-and-case-sensitivity.html) |
| Métricas com `IMeterFactory` | [Creating metrics](https://learn.microsoft.com/dotnet/core/diagnostics/metrics-instrumentation) |
| Angular | [Style guide](https://angular.dev/style-guide), [Signals](https://angular.dev/guide/signals), [Route loading strategies](https://angular.dev/guide/routing/loading-strategies), [Angular CLI](https://angular.dev/tools/cli), [Testing](https://angular.dev/guide/testing), [Component harnesses](https://angular.dev/guide/testing/component-harnesses-overview) |
| Angular Material | [Angular Material](https://material.angular.dev/) |
