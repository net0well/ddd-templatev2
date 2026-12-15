# Testes

Bibliotecas: **xUnit v3**, **FakeItEasy** e **Shouldly** ([ADR-0026](adr/0026-bibliotecas-de-teste.md)). Integração
com **Testcontainers** (PostgreSQL, RabbitMQ e o Keycloak dos testes do realm) e **Alba**. O Salesforce e a Admin API do
Keycloak são simulados com **WireMock.Net**. O app Angular
tem testes unitários com o **Vitest**, o runner padrão do Angular CLI ([seção 9](#9-projeto-bff-e-app-angular)).
Arquitetura verificada por testes próprios (leitura dos `.csproj` e dos arquivos do app, reflexão e Roslyn), sem
ArchUnitNET ([ADR-0037](adr/0037-testes-de-arquitetura-proprios.md)).

**Testes automáticos nunca chamam o Salesforce de verdade:** não gastam cota, não dependem de internet e não alteram
dados de uma org.

## 1. O que testar em cada nível

| Nível | Projeto | Cobre |
|---|---|---|
| Base do domínio | `IntegrationHub.SharedKernel.Tests` | `Entity` (ID e verificação de regras) |
| Domínio | `IntegrationHub.Domain.Tests` | `RegistroAuditoria` e as travas de acesso (`ProprioAcessoNaoPodeMudarRule`, `HubMantemAdministradorAtivoRule`, `TravaAcessoHelper`); nas Fases 3 e 4, `AplicarDoCrm` de cada cópia local e as transições da `ExecucaoSincronizacao` e da `AtualizacaoEmLote` |
| Aplicação | `IntegrationHub.Application.Tests` | Cada handler (sucesso, conflito, não encontrado, trava, recusa do Salesforce, sistema fora, ignorado) com o registro de auditoria certo, cada validator, as regras comuns do `RuleBuilderExtensions`, as métricas próprias (`MetricCollector<T>`), o `ToString()` sem dado pessoal e o gerador da senha temporária |
| Identity | `IntegrationHub.Identity.Tests` | Adapter da Admin API do Keycloak, token da conta de serviço, handlers HTTP, mapper e options, com o Keycloak falso no WireMock, sem Docker |
| Conector | `IntegrationHub.Connectors.Salesforce.Tests` | Opções, token em cache, handlers HTTP (indisponível, autenticação, uso da API), resiliência, cliente, `SoqlHelper`, `DataHoraHelper`, mappers e adapters, com o WireMock por teste, sem Docker; a leitura incremental entra na Fase 3, e o Bulk API e o CSV, na Fase 4 |
| Integração | `IntegrationHub.IntegrationTests` | Endpoint → banco (com a transação do Wolverine) → Admin API simulada; ProblemDetails; autenticação, policies, rate limit, CORS, proxy, health checks, status (com os conectores), o primeiro administrador, os logs sem dado pessoal e o realm do dev (lido do arquivo e importado num Keycloak de verdade); as rotas do Salesforce com o `SalesforceFalso` (endpoint → Salesforce simulado → auditoria). Na Fase 3, fila → Jobs → Salesforce simulado → banco |
| Bff | `IntegrationHub.Bff.Tests` | Pipeline HTTP do `IntegrationHub.Bff` com Alba (login e o destino depois dele, `/bff/sessao` e o 404 dos outros `/bff/...`, sair, 401 e 403, entrega do app com sessão, cache e `frame-ancestors`, rotas com ponto, repasse, renovação do token com o `sub` conferido, Swagger, `/alive`, erro), options e rótulos do ambiente, com o Keycloak e a Api falsos |
| App Angular | `src/IntegrationHub.Web/src/app/**/*.spec.ts` | Regras de tela em TypeScript puro, serviços, interceptors, guard e componentes, com o Vitest e os harnesses do Angular Material e do CDK |
| Arquitetura | `IntegrationHub.ArchitectureTests` | Dependências entre projetos, regras de organização, handlers, injeção, DTOs, segredos, papéis e a estrutura e as regras do app Angular (`FrontEndTests`) |

Sem meta numérica de cobertura. O critério é cada regra, handler e adapter ter teste.

## 2. Nomes e formato

- **Classe:** `<Alvo>Tests` (`ContaTests`, `GravarContasSincronizadasHandlerTests`).
- **Método:** `Deve<Resultado>_Quando<Condicao>`.
- **Corpo:** três blocos (preparar, executar, verificar) separados por linha em branco, **sem comentários**.
- **Tempo:** sempre `FakeTimeProvider` com data fixa.

## 3. Domínio

**Casos obrigatórios:**

| Alvo | Casos |
|---|---|
| `RegistroAuditoria` | `Registrar` com o id v7 pela hora, a hora em UTC e todos os campos, inclusive os campos alterados e o perfil |
| `ProprioAcessoNaoPodeMudarRule` e `HubMantemAdministradorAtivoRule` | Quebra no caso que a regra barra (o próprio autor; o único administrador ativo) e passa nos outros (outro alvo, alvo que não é administrador, dois administradores, sem autor na subida) |
| `TravaAcessoHelper` | Confere as duas regras, nessa ordem, e lança a `BusinessRuleViolationException` com o código de cada uma |
| `Conta`, `Contato`, `Oportunidade` (Fase 3) | Mais novo → `Atualizado`; igual → `Ignorado` (incremental) ou `Atualizado` (completa, `regravarIguais`); mais antigo → `Ignorado` sem mudar nada; excluído → `Excluido`; voltou da lixeira → `Atualizado` com `ExcluidoNoCrm = false` |
| `ExecucaoSincronizacao` | Totais somados por página; `Concluir` soma os não encontrados em `Excluidos`; `Concluir` e `Falhar` só em andamento; `EstaSemProgresso` antes e depois do limite |
| `AtualizacaoEmLote` | `RegistrarJob` mantém `Recebida`; `RegistrarEnvio` apaga o conteúdo; `Finalizar` com e sem falhas e com erro; mudar depois de finalizada viola a regra |
| `Exportacao` | `Concluir` define `ExpiraEm`; `Falhar`; finalizar duas vezes viola a regra |

```csharp
public sealed class ContaTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 3, 13, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ModificadaAs10 = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DeveIgnorar_QuandoModificacaoForIgual()
    {
        var conta = Conta.Criar(Dados(nome: "Acme", modificadoEm: ModificadaAs10), Agora);

        var resultado = conta.AplicarDoCrm(Dados(nome: "Acme Ltda", modificadoEm: ModificadaAs10), regravarIguais: false, Agora.AddMinutes(15));

        resultado.ShouldBe(ResultadoRegistroSincronizado.Ignorado);
        conta.Nome.ShouldBe("Acme");
        conta.SincronizadoEm.ShouldBe(Agora);
    }

    [Fact]
    public void DeveMarcarExcluida_QuandoCrmInformarExclusao()
    {
        var conta = Conta.Criar(Dados(nome: "Acme", modificadoEm: ModificadaAs10), Agora);

        var resultado = conta.AplicarDoCrm(
            Dados(nome: "Acme", modificadoEm: ModificadaAs10.AddHours(1), excluido: true), regravarIguais: false, Agora);

        resultado.ShouldBe(ResultadoRegistroSincronizado.Excluido);
        conta.ExcluidoNoCrm.ShouldBeTrue();
    }

    private static DadosConta Dados(string nome, DateTimeOffset modificadoEm, bool excluido = false) =>
        new("001Xx000003DGb2AAG", nome, null, null, null, null, null, null, null, null, modificadoEm, excluido);
}
```

## 4. Aplicação

**Handlers:** são classes com construtor. O teste cria o handler com fakes e chama `Handle`.

**Envios para fila e chamadas ao mediator:** são verificados no fake do `IMessageBus`.

| Handler | Casos |
|---|---|
| Handlers das ações de usuário (`CriarUsuario`, `EditarUsuario`, `TrocarPerfilUsuario`, `DesativarUsuario`, `ReativarUsuario`, `RedefinirSenhaUsuario`, `ExcluirUsuario`) | Sucesso com o `RegistrarAuditoriaRequest` `Sucesso`; 404, 409, 422 e 503 com o registro `Falha` e a mesma exceção; ação sem mudança sem alteração pelo port e sem registro; a senha entregue ao port igual à devolvida e fora do registro; dois registros quando o perfil não pôde ser dado na criação; os nomes dos campos alterados na edição |
| `ListarUsuariosHandler` | Ordem pelo nome em pt-BR (acentos e maiúsculas), desempate pelo e-mail e pelo id, item a mais para a próxima página |
| `GarantirAdministradorInicialHandler` | Nada com um administrador ativo; cria com o e-mail novo; devolve o perfil e reativa o existente sem trocar a senha; `Warning` com o nome da chave vazia, sem o valor; autor "Sistema (subida)" |
| `RegistrarAuditoriaHandler` e `ListarRegistrosAuditoriaHandler` | `traceId` da atividade atual e a hora do relógio; período padrão de 7 dias |
| `SenhaTemporariaHelper` | 16 caracteres, as quatro classes, sem os caracteres ambíguos, duas chamadas diferentes |
| `GravarContasSincronizadasHandler` | Insere a nova; ignora a excluída nunca vista; atualiza a existente; regrava a igual só na completa; soma os totais na execução |
| `SincronizarContasHandler` | Ignora execução que não está em andamento; aplica a margem na marca d'água; lê sem filtro na completa e com a cópia vazia; continua do último `(SystemModstamp, Id)`; para na página incompleta; chama a conclusão no fim |
| `ConcluirSincronizacaoDeContasHandler` | Na completa, marca os não sincronizados como excluídos e soma no total; na incremental, não marca nada |
| `IniciarSincronizacaoHandler` | Cria e envia o comando; 409 com execução progredindo; encerra a execução sem progresso e cria outra; repassa `completa` |
| `IniciarSincronizacoesAgendadasHandler` | Cria uma por objeto, sempre incremental; pula o objeto com execução progredindo |
| `AtualizarContaHandler`, `AtualizarContatoHandler`, `AtualizarOportunidadeHandler` e os validators | Sucesso com o registro `Atualizar` `Sucesso`, os nomes dos campos e a métrica `atualizado`; 404 e 422 com `Falha`, a métrica e a mesma exceção; 503 e 500 com `Falha` e sem métrica; `CancellationToken.None` no port e nas gravações; a falha ao gravar o `Sucesso` sobe sem registro de `Falha`; validators: `idCrm`, corpo sem campo, texto vazio, `#N/A`, tamanhos, e-mail e valor |
| `Atualizar<Objetos>EmLoteHandler` e validator | Cria o lote com a via recebida e o conteúdo gerado para ela, e envia o comando; recusa lote vazio, acima do limite da via (2.000 no Collections, 10.000 no Bulk) e com `idCrm` repetido |
| `EnviarAtualizacaoEmLoteHandler` | Envia só lote `Recebida`; Collections finaliza com as falhas; Bulk grava o job antes de enviar o CSV; com job já fechado só registra o envio; com job aberto aborta e cria outro; rejeição na criação finaliza como `Falhou` |
| `AcompanharAtualizacoesEmLoteHandler` | Não grava nada enquanto o job processa; baixa falhas só quando há falhas; em `Failed` baixa também os não processados; em `Aborted` calcula os não processados pelos `IdsCrm` do lote menos o `successfulResults` e o `failedResults`; resolve lote `Recebida` com job antigo |
| `ExpirarAtualizacoesNaoEnviadasHandler` | Marca `Falhou` só os lotes sem job e depois do tempo máximo |
| `GerarExportacaoHandler` e `FinalizarExportacaoHandler` | Gera só exportação `Solicitada`; usa os filtros gravados; acima do máximo de linhas finaliza como `Falhou` |
| `BaixarArquivoExportacaoHandler` | 404 para outro usuário, para exportação não concluída e para expirada |
| Consultas na hora (`ListarLeads`, `ObterLead`, `ListarCasos`, `ObterCaso`, `ListarProdutos`, `ObterProduto`, `ListarPrecosProduto`) | Monta `pular`/`quantidade` com o registro a mais; 404 com o código e o texto quando o port devolve `null`; registro `Consultar` com `Sucesso` (inclusive lista vazia) ou `Falha` (404, 503, 500), com o idCrm só nas rotas com `{idCrm}`; validators de página, limite de 2.000, filtros de 80 caracteres e `idCrm` |

```csharp
public sealed class GravarContasSincronizadasHandlerTests
{
    private readonly IContaRepository _contas = A.Fake<IContaRepository>();
    private readonly IExecucaoSincronizacaoRepository _execucoes = A.Fake<IExecucaoSincronizacaoRepository>();
    private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2026, 12, 3, 13, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task DeveIgnorar_QuandoRegistroNuncaVistoJaVierExcluido()
    {
        var execucao = ExecucaoSincronizacao.Iniciar(ObjetoCrm.Conta, GatilhoSincronizacao.Agendado, completa: false, _relogio.GetUtcNow());
        A.CallTo(() => _execucoes.ObterPorIdAsync(execucao.Id, A<CancellationToken>._)).Returns(execucao);
        A.CallTo(() => _contas.ObterPorIdsCrmAsync(A<IReadOnlyCollection<string>>._, A<CancellationToken>._))
            .Returns(new Dictionary<string, Conta>());
        var excluida = new DadosConta(
            "001Xx000003DGb2AAG", "Acme", null, null, null, null, null, null, null, null, _relogio.GetUtcNow(), ExcluidoNoCrm: true);
        var handler = new GravarContasSincronizadasHandler(_contas, _execucoes, _relogio);

        await handler.Handle(new GravarContasSincronizadasRequest(execucao.Id, [excluida]), CancellationToken.None);

        A.CallTo(() => _contas.Adicionar(A<Conta>._)).MustNotHaveHappened();
        execucao.Ignorados.ShouldBe(1);
    }
}
```

Os handlers das cópias locais, dos lotes e das exportações (de `GravarContasSincronizadasHandler` a
`BaixarArquivoExportacaoHandler`, menos os da atualização imediata) chegam nas Fases 3 e 4; os da atualização imediata e
das consultas na hora já existem.

**Jobs:** as classes de job só chamam o mediator, então o teste fica nos handlers que elas chamam.

## 5. Conector

**Identity** (`IntegrationHub.Identity.Tests`, sem Docker): o `KeycloakFalso` sobe um `WireMockServer` com o endpoint de
token do realm e a Admin API, guarda cada chamada, e o teste monta o `AddKeycloakIdentity` apontado para ele.

| Tema | Casos |
|---|---|
| Token | Pedido uma vez para três chamadas e uma vez para dez simultâneas, com `scope=kc-admin-api`; 401 → token novo e uma repetição; dois 401 → erro; erro de servidor no token → indisponível |
| Chamadas | Busca `*termo*` sem `*` nem `"`; páginas de 100 até a incompleta ou o máximo; perfil pelos papéis; id do `Location` na criação; id escapado no caminho; trocar o perfil dá o novo antes de tirar o antigo; falha só no encerramento das sessões não lança |
| Respostas | 404 → `null` na leitura e `NotFoundException` na escrita; 409 → `ConflictException`; 400 → `ValidationException`, com só o `errorMessage` no log; 401 e 403 → erro de configuração, sem o corpo |
| Indisponível | Erro de servidor, conexão recusada e demora → `ServiceUnavailableException`; `GET` repetido, `POST`, `PUT` e `DELETE` não |
| Mapper e options | `UsuarioMapper` (papéis → perfil, data de criação, troca de senha pendente); `KeycloakOptions` (faixas e `https` fora do `Development`) |

**Salesforce** (`IntegrationHub.Connectors.Salesforce.Tests`, sem Docker): o `SalesforceFalso` sobe um `WireMockServer`
com o pedido de token e a REST API, conta as chamadas e guarda o SOQL de cada consulta, e o teste monta o
`AddSalesforceConnector` apontado para ele. As respostas são montadas em código, no formato gravado da org de
desenvolvimento, sem dado pessoal, e as do sucesso trazem o `Sforce-Limit-Info`.

| Tema | Casos |
|---|---|
| Opções | `SalesforceOptions`: cada chave obrigatória com a mensagem que cita a chave, sem o valor; `https` fora do `Development`; faixa da `DuracaoDoToken` |
| Token | Três chamadas seguidas pedem **um** token; dez chamadas simultâneas com cache vazio pedem **um** token; o token nunca vai ao cache distribuído; erro de servidor no token → indisponível; credencial recusada → exceção sem o corpo; a métrica `tokens` |
| Autenticação | 401 → descarta, pede outro e repete uma vez, com a cópia da requisição (o corpo do `PATCH` também) e um `Warning` sem o token; dois 401 seguidos → a resposta volta ao cliente; sessão ociosa (`INVALID_SESSION_ID`) atendida |
| Indisponível | Erro de servidor, 429, conexão recusada, tempo esgotado, circuito aberto e 403 `REQUEST_LIMIT_EXCEEDED` → `ServiceUnavailableException`; o outro 403 volta legível; o cancelamento de quem chamou passa |
| Uso da API | O header `Sforce-Limit-Info` atualiza as métricas; sem o cabeçalho ou com outro formato, nada muda |
| Resiliência | `GET` repete 2 vezes no erro de servidor e no tempo esgotado; o `PATCH` e o token não repetem; 10 s por tentativa e 30 s no total |
| SOQL | Valores com `'`, `\`, `"`, `%`, `_`, quebra de linha, retorno e tabulação saem escapados; o SOQL exato de cada adapter, com e sem filtros, sem `Description` |
| Consultas | 400 → exceção só com o código do erro; zero registros → `null`; a subconsulta de preços (`PricebookEntries` nulo → lista vazia, `done: false` → `Warning`); datas `+0000` em UTC; campo vazio → `null` |
| Atualização imediata | JSON só com os campos preenchidos (nunca `null`), com os nomes da API; 204, 404 e 400 convertidos no resultado certo, com os erros separados por `; ` |
| Logs | Em todos os níveis, sem token, `ClientSecret`, SOQL com valores, JSON enviado nem corpo; a query string mascarada nos logs do `HttpClient` |
| Leitura incremental (Fase 3) | `queryAll` chamado (não `query`); `IsDeleted` e `SystemModstamp` convertidos; resposta em partes (`done: false`) seguida até o fim; o filtro de alteração nas três formas (sem marca, primeira página, página seguinte) |
| sObject Collections (Fase 4) | Grupos de 200; `allOrNone: false`; falha sem `id` associada ao registro da mesma posição; campos `null` fora do JSON |
| Bulk API (Fase 4) | Ordem das chamadas (criar, enviar CSV, fechar); abortar job aberto; 400 na criação → rejeição; CSV com `LF`, aspas, vírgula, quebra de linha e campo vazio; `failedResults` convertido só em `IdCrm` e `Erro`; `unprocessedrecords` convertido em falhas |

**WireMock do dev** (`src/IntegrationHub.AppHost/WireMock/mappings/`): os mesmos mapeamentos do
[DESENVOLVIMENTO-LOCAL.md](DESENVOLVIMENTO-LOCAL.md#wiremock), para rodar o app e testar pelo navegador sem a org. Os
testes automáticos não os usam. As respostas de `/services/data` com 2xx, 400 ou 404 trazem o `Sforce-Limit-Info` com
`api-usage=18/15000`.

| Arquivo | Simula |
|---|---|
| `salesforce-token.json` | `POST /services/oauth2/token`, com token falso e `instance_url` igual ao endereço do WireMock |
| `salesforce-query-lead.json` | `GET /services/data/*/query` (e o `/queryAll` da Fase 3) com `FROM Lead`: os 4 leads fictícios, em ordem de nome |
| `salesforce-query-lead-nome.json` | `Name LIKE 'lara%'`, sem diferenciar maiúsculas: só a "Lara Teste" |
| `salesforce-query-lead-pagina2.json` | `LIMIT 3 OFFSET 2` (a página 2 com `tamanhoPagina=2`): "Nina Ficticia" e "Otavio Amostra" |
| `salesforce-query-lead-id.json` | `WHERE Id = '00QgL00000m8lSjUAI'`: a "Lara Teste" |
| `salesforce-query-lead-id-vazio.json` | `WHERE Id =` com outro id de 18 caracteres: nenhum registro (404 no hub) |
| `salesforce-query-case.json` | `FROM Case`: os 6 casos fictícios, do mais recente ao mais antigo |
| `salesforce-query-case-conta.json` | `AccountId = '001gL00002ICAD8QAP'`: os 2 casos dessa conta |
| `salesforce-query-case-status.json` | `Status = 'New'`, com ou sem a conta `001gL00002ICAD8QAP`: o caso 00001029 |
| `salesforce-query-case-id.json` | `WHERE Id = '500gL00001naJnRQAU'`: o caso 00001030, fechado |
| `salesforce-query-case-vazio.json` | `AccountId` ou `Id` com outro id de 18 caracteres: nenhum registro (lista vazia ou 404) |
| `salesforce-query-product2.json` | `FROM Product2`: os 5 produtos fictícios, ativos e inativos |
| `salesforce-query-product2-ativo.json` | `IsActive = true` (com ou sem o filtro de nome): os 4 ativos |
| `salesforce-query-product2-id.json` | `WHERE Id = '01tgL00000WUBbYQAX'`: o "Produto Teste 04", inativo |
| `salesforce-query-product2-vazio.json` | `WHERE Id =` com outro id de 18 caracteres: nenhum registro (404) |
| `salesforce-query-product2-precos-dois-catalogos.json` | Preços de `01tgL00000WUBbVQAX`: dois catálogos ativos, em ordem de catálogo |
| `salesforce-query-product2-precos-entrada-inativa.json` | Preços de `01tgL00000WUBbWQAX`: a entrada inativa não volta, só a do catálogo padrão |
| `salesforce-query-product2-precos-catalogo-inativo.json` | Preços de `01tgL00000WUBbZQAX`: a entrada do catálogo inativo não volta, só a do padrão |
| `salesforce-query-product2-precos-sem-preco.json` | Preços de `01tgL00000WUBbXQAX`: `PricebookEntries` nulo (lista vazia no hub) |
| `salesforce-query-account.json`, `salesforce-query-contact.json`, `salesforce-query-opportunity.json` | `FROM Account`, `FROM Contact` e `FROM Opportunity`, para o sincronismo da Fase 3 |
| `salesforce-sobjects-204.json` | `PATCH /sobjects/<Objeto>/{id}` com sucesso (qualquer id) |
| `salesforce-sobjects-404.json` | O mesmo `PATCH` para o id `003gL00001ZZZZZQA5`, que nunca existiu, em qualquer objeto: 404 `INVALID_CROSS_REFERENCE_KEY` |
| `salesforce-sobjects-404-lixeira.json` | `PATCH` da conta `001gL00002IDMCDQA5`, na lixeira: 404 `ENTITY_IS_DELETED` |
| `salesforce-sobjects-400-validation-rule.json` | `PATCH` da oportunidade `006gL00000aqXzJQAU`: 400 `FIELD_CUSTOM_VALIDATION_EXCEPTION` (422 no hub) |
| `salesforce-sobjects-400-email.json` | `PATCH` de contato com `Email` igual a `nao-e-um-email`: 400 `INVALID_EMAIL_ADDRESS`. Só é alcançado direto no WireMock, porque o hub recusa esse e-mail com 400 antes |
| `salesforce-sobjects-400.json` | `PATCH` com `AccountNumber` no corpo: 400 `INVALID_FIELD_FOR_INSERT_UPDATE` |
| `salesforce-erro-401.json` | Consulta com `WHERE Id = '00QgL00000SESSAO01'`: sempre 401 `INVALID_SESSION_ID` (o hub renova o token, repete e responde 500) |
| `salesforce-erro-403-limite.json` | Consulta com `WHERE Id = '00QgL00000LIMITEAA'`: 403 `REQUEST_LIMIT_EXCEEDED` (503 no hub) |
| `salesforce-erro-503.json` | Consulta com `WHERE Id = '00QgL00000ERRO503A'`: 503 (o `GET` repete 2 vezes, e o hub responde 503) |
| `salesforce-collections.json` | `PATCH /composite/sobjects` com 3 registros e falha só no segundo (Fase 4) |
| `salesforce-bulk-criar.json`, `salesforce-bulk-enviar.json`, `salesforce-bulk-fechar.json`, `salesforce-bulk-abortar.json`, `salesforce-bulk-consultar.json` | Ciclo do job em `/jobs/ingest` (fechar e abortar casados pelo `state` do corpo; Fase 4) |
| `salesforce-bulk-failedresults.json`, `salesforce-bulk-unprocessedrecords.json` | CSV de falhas de um job concluído e de não processados de um job `Failed` (Fase 4) |

Os ids das respostas de erro: o `00QgL00000SESSAO01` (500), o `00QgL00000LIMITEAA` (503) e o `00QgL00000ERRO503A` (503),
pedidos como lead; no `PATCH`, a conta `001gL00002IDMCDQA5` na lixeira (404), a oportunidade `006gL00000aqXzJQAU` com a
validation rule (422) e o id `003gL00001ZZZZZQA5`, que dá 404 em qualquer objeto. O
`salesforce-query-product2-precos-catalogo-inativo.json` foi montado no formato gravado, sem uma gravação real.

## 6. Integração

- **Fixture:**
  - sobe PostgreSQL e RabbitMQ com Testcontainers; cada host da Api ganha um banco próprio (`CriarBancoAsync`), com a
    migration aplicada pelo teste (a aplicação nunca migra sozinha), para os hosts em paralelo não criarem o schema
    `wolverine` no mesmo banco. As conexões ociosas fecham em 2 s, para os muitos hosts não esgotarem as conexões do
    PostgreSQL;
  - sobe o WireMock com as respostas da Admin API do Keycloak e, nos testes do Salesforce, o `SalesforceFalso` de
    `Api/Salesforce/`, com o token e a REST API, as respostas montadas em código e o `Sforce-Limit-Info`;
  - inicia a Api (e, na Fase 3, o Jobs) com **Alba**; o `Identidade:Keycloak:UrlBase` de teste aponta para o WireMock, e o
    `AppTeste` passa chaves falsas `https` em `Conectores:Salesforce:*`, porque a Api não sobe sem elas. O
    `RangeAttributesFixture` inclui o assembly do conector.
- **Keycloak de verdade:** os testes do realm importado (`RealmImportadoTests`) sobem o `quay.io/keycloak/keycloak:26.8`,
  a mesma imagem do AppHost, com o realm do dev e segredos gerados a cada execução (`KeycloakTeste`), e conferem o login
  pelo e-mail, os papéis no token e o token da conta de serviço com `scope=kc-admin-api` listando os usuários.
- **Logs sem dado pessoal:** o `ColetorLogs` captura os logs de criar e redefinir a senha e confere que nenhum, de
  `Information` para cima, traz a senha, o e-mail ou o nome usados no teste.
- **Transação do Wolverine:** os testes das rotas de usuários conferem a linha gravada em `registros_auditoria`; um
  teste próprio (`TransacaoWolverineTests`) confere que o handler que só adiciona grava sem `SaveChanges` e o que lança
  não deixa linha.
- **Sessões rastreadas do Wolverine (`TrackActivity()`):** esperam todos os comandos enviados e processados antes de
  verificar o resultado.
- **Jobs do Hangfire:** o teste chama o handler do job pelo mediator, sem esperar o agendamento.
- **Cenários mínimos de hoje:** cada rota de usuários e de auditoria com o caminho feliz, 400, 401, 403 (o analista),
  404, 409, 422 e 503, o registro gravado e o `Cache-Control: no-store,no-cache`; a auditoria com os filtros, a ordem, a
  página de 50 e o período padrão; o `GET /api/v1/status` com `hub.analista` e 403 sem papel; o primeiro administrador
  pelo serviço da subida.
- **Cenários mínimos da Fase 2** (em vigor):
  - as 10 rotas do Salesforce com o caminho feliz (200 ou 204), o 400 sem chamada ao WireMock, 401, 403 (sem papel nas
    consultas; o analista nos `PATCH`), 404, 422 nos `PATCH`, 429, 500 e 503, com o código e o texto de cada erro;
  - a linha da auditoria (`Atualizar` ou `Consultar`, `Sucesso` ou `Falha`, objeto, idCrm, campos e `traceId`) e a falta
    dela no 400, 401, 403 e 429;
  - o `Cache-Control: no-store,no-cache` de leads e casos; uma chamada a `/services/data` por rota, sem `COUNT()`; o
    `OFFSET 2000` aceito e a página além dele recusada; o SOQL escapado; o `idCrm` de 15 caracteres recusado;
  - o `PATCH` só com os campos informados; o número entre aspas e a data fora do formato → 400; quem desiste do `PATCH`
    com a resposta atrasada (6 s) → o Salesforce responde e o `Sucesso` é gravado; o `PATCH` acima dos 10 s → 503 e
    `Falha`; dois `PATCH` do mesmo registro ao mesmo tempo → dois registros;
  - o Swagger com os seis grupos, o resumo "direto do Salesforce" e as respostas declaradas; o `/health` e o
    `GET /api/v1/status` sem chamar o Salesforce; a política `salesforce` só nas rotas dele; a Api que não sobe sem as
    chaves do Salesforce; os logs sem token, SOQL nem dado pessoal, inclusive a linha de falha do Wolverine.
- **Cenários mínimos das Fases 3 e 4:**
  - `POST /contas/sincronizacoes` → 202 → contas gravadas a partir de duas páginas do WireMock → execução `Concluida`
    com os totais;
  - segunda sincronização com um registro alterado e um excluído → `Atualizado` e `Excluido`; os demais `Ignorado`;
  - dois `POST` seguidos do mesmo objeto → o segundo recebe 409;
  - `GET /contas` não traz excluídos, a não ser com `incluirExcluidos=true`;
  - sincronização completa com um registro a menos no Salesforce → esse registro marcado como excluído;
  - `POST /contatos/atualizacoes-em-lote` com 3 registros → Collections no WireMock → lote `ConcluidaComFalhas` e
    `GET .../falhas` com o registro recusado;
  - `POST /contatos/atualizacoes-em-lote` com 2.001 registros → 400;
  - `POST /contatos/atualizacoes-em-massa` com 3 registros → job do Bulk criado no WireMock com o CSV esperado →
    acompanhamento → lote finalizado;
  - `POST /contatos/atualizacoes-em-massa` com 10.001 registros → 400;
  - `POST /contas/exportacoes` → arquivo gerado → download pelo mesmo usuário (200, `text/csv`) e por outro (404).

## 7. Testes de arquitetura

Testes próprios, sem ArchUnitNET ([ADR-0037](adr/0037-testes-de-arquitetura-proprios.md)). A coluna "Desde" diz se a
regra já é conferida ou em que fase entra, junto com o código que ela protege.

| Regra | Desde |
|---|---|
| Cada projeto só referencia os projetos permitidos ([ESTRUTURA-SOLUCAO.md](ESTRUTURA-SOLUCAO.md#3-referências-permitidas)) | Em vigor |
| `SharedKernel` não depende de nenhum pacote nem projeto | Em vigor |
| `Domain` depende só do `SharedKernel`, sem pacote | Em vigor |
| `Application` não depende de `Persistence`, `Infrastructure`, conector, EF Core nem ASP.NET Core | Em vigor |
| O conector depende só de `Application` e não usa pacote de banco nem de web | Em vigor |
| O `Identity` depende só de `Application`, não usa pacote de banco nem de web e só a Api o referencia | Em vigor |
| `Api` e `Jobs` não se referenciam | Em vigor |
| Nenhuma interface tem mais de uma classe marcada com `IInject*` | Em vigor |
| Controllers da Api ficam em `Controllers.v<n>`, herdam `ApiControllerBase` e têm `[ApiVersion]` | Em vigor |
| Na raiz de cada projeto de `src/` só ficam `DependencyInjection.cs` e `Program.cs` | Em vigor |
| Os tipos-base ficam nas pastas combinadas (`SharedKernel`, `Domain/Usuarios` e `Domain/Auditoria`, `Application/Common/*`, `Application/Ports`, `Persistence/Context` e `Helpers`) | Em vigor |
| No máximo um tipo de primeiro nível por arquivo, com o nome do arquivo | Em vigor |
| Nenhum nome de tipo de `src/` e `tests/` usa "De", "Da", "Do", "Dos" ou "Das" como palavra ([ADR-0039](adr/0039-regras-de-nomes.md)) | Em vigor |
| Tipos em `TransferObjects` terminam em `Dto` e são `record` (`TransferObjectsTests`) | Em vigor |
| Tipos em `ExternalModels` só são usados dentro do próprio projeto, o `Identity` ou o conector (`ExternalModelsTests`) | Em vigor |
| Handlers que recebem um `I*Port` têm `[NonTransactional]` (`HandlersTests`); o `IGeradorCsv` entra na regra com a exportação, na Fase 4 | Em vigor |
| Repositórios, queries e adapters são marcados com `IInjectScoped` (`InjecaoPorLifetimeTests`) | Em vigor |
| Handlers são classes `sealed` com um método `Handle` (`HandlersTests`) | Em vigor |
| Handlers com `[NonTransactional]` não chamam `IMessageBus.SendAsync` (`HandlersTests`) | Em vigor |
| Handlers sem `[NonTransactional]` não chamam `IMessageBus.InvokeAsync` (`HandlersTests`) | Em vigor |
| Nenhum arquivo de `src/` e `tests/` cita os papéis antigos por assunto (`PapeisTests`) | Em vigor |
| Nenhum `appsettings*.json` traz `ClientSecret` ou `SenhaTemporaria` preenchido, e o AppHost declara secretos os parâmetros dos segredos (`SegredosTests`) | Em vigor |
| O `.editorconfig` barra membro privado sem uso (`IDE0051` e `IDE0052` como erro) (`CodigoMortoTests`) | Em vigor |
| Tipos terminados em `Command` têm rota para uma fila do RabbitMQ | Fase 3 |
| Tipos terminados em `Request` não têm rota para fila | Fase 3 |
| Não existe repositório genérico | Fase 3 |
| Os validators de lote usam as mesmas regras do `RuleBuilderExtensions` que os da atualização imediata (`IdCrm()`, `TextoAlteravel`, `EmailAlteravel`) | Fase 4 |
| O app Angular fica em `src/IntegrationHub.Web`, sem projeto .NET, e o host C# em `src/IntegrationHub.Bff`, sem telas (`FrontEndTests`) | Em vigor |
| O Bff, os testes dele e o `Directory.Packages.props` não têm nada de Blazor, MudBlazor ou bUnit | Em vigor |
| O `src/app` só tem `core/`, `shared/` e `features/`, cada área com rotas lazy, e nada solto na raiz além dos `app.*` | Em vigor |
| Nenhum componente usa `HttpClient`; os arquivos de `regras/` e de `shared/formatos/` não importam o Angular | Em vigor |
| Sem `@NgModule`, sem `any` fora dos testes e sem `ChangeDetectionStrategy.Eager` ou `Default` | Em vigor |
| Arquivos e pastas do app em kebab-case; a classe de `.component.ts` termina em `Component`, e a de `.service.ts`, em `Service` | Em vigor |
| Toda regra, serviço, guard e interceptor do app tem o seu `.spec.ts` | Em vigor |

**Um tipo por arquivo:** verificado por um teste (Roslyn) que aceita no máximo um tipo de primeiro nível por arquivo, com
o nome do arquivo, qualquer que seja a visibilidade.
**Namespace igual à pasta:** o build barra a diferença (IDE0130 com `TreatWarningsAsErrors`).

`DateTime.Now`, `DateTime.UtcNow` e `Guid.NewGuid` não precisam de teste: o `BannedSymbols.txt` já faz a compilação falhar.

## 8. Rodar

```powershell
dotnet test
dotnet test --project tests/IntegrationHub.Application.Tests --filter-method "*Sincroniza*"
npm --prefix src/IntegrationHub.Web test -- --watch=false
```

Os testes de integração precisam do Docker em execução; os do Bff e os do app Angular, não. Os do app rodam com o
relatório `verbose`, uma linha `✓ <describe> > <it>` por teste.

- **xUnit v3:** os projetos de teste são executáveis (`OutputType Exe`), só com o pacote `xunit.v3` e usings globais de
  `Xunit` e `Shouldly` no `.csproj`.
- **Microsoft.Testing.Platform:** o `xunit.v3` roda sobre o MTP v2, e o `global.json` liga o modo MTP do `dotnet test`
  (`"test": { "runner": "Microsoft.Testing.Platform" }`). Os pacotes `xunit.runner.visualstudio` e
  `Microsoft.NET.Test.Sdk`, do modo VSTest, não são usados.
- **Cancelamento:** chamadas assíncronas nos testes recebem `TestContext.Current.CancellationToken`; o analisador
  `xUnit1051` acusa a falta, e o warning vira erro no build.
- **Filtros:** `--filter-class`, `--filter-method`, `--filter-namespace` e `--filter-trait`, do xUnit. Use com `--project`:
  na solução inteira, um projeto sem teste no filtro termina com o código 8 ("nenhum teste executado").
- **Testcontainers:** fixe a tag da imagem no builder, igual à usada no AppHost (por exemplo
  `new PostgreSqlBuilder("postgres:18.6")`; a lista está em [ESTRUTURA-SOLUCAO.md](ESTRUTURA-SOLUCAO.md#5-aspire)).

## 9. Projeto Bff e app Angular

### Bff

O `IntegrationHub.Bff.Tests` roda sem Docker: o Keycloak e a Api são falsos, no WireMock.

- **Host do Bff com Alba** (`BffTeste`): o Bff inteiro, com a configuração obrigatória de teste (Authority, client,
  secret e `Api:UrlBase`) e o build de teste do app no `wwwroot` (`index.html`, arquivos com hash no nome e sem hash). O
  coletor OTLP falso e esse build sobem uma vez para todos os testes (`Infraestrutura`, fixture do assembly).
- **Limites das options convertidos antes dos hosts** (`RangeAttributesFixture`, fixture do assembly, também no
  `IntegrationHub.IntegrationTests`): o `RangeAttribute` com limites em texto não é seguro na primeira validação em
  paralelo, e os hosts dos testes sobem juntos no mesmo processo.
- **Keycloak falso** (`KeycloakFalso`): discovery, chaves de assinatura e endpoint de token do realm. O teste de
  renovação sobe o seu e decide a resposta do endpoint de token: sucesso, recusa, erro de servidor ou nenhuma resposta
  (a resposta segura além do tempo que o Bff espera o Keycloak, encurtado no teste). O id token, no login e na
  renovação, sai assinado pela chave do JWKS, com o emissor, a audiência do client e os papéis em `realm_access.roles`;
  para os casos de id token inválido, ele também gera um assinado por outra chave ou para outro client.
- **Sessão de teste** (`SessaoTeste`): cookie igual ao que o Bff grava depois do login, cifrado pelo próprio host, com o
  usuário, os papéis e os tokens; a requisição com ele passa pelo handler de cookie de verdade.
- **Api falsa:** WireMock para o `GET /api/v1/status` e para as chamadas repassadas, com contagem das chamadas recebidas.
  O mesmo WireMock faz o papel do `ng serve` no teste do repasse de desenvolvimento. Fora do `Development` o Bff só sobe
  com o Keycloak e a Api em `https`: o teste de `Production` do repasse usa a Api falsa em `https` e um repasse de teste
  que aceita o certificado autoassinado dela (`ForwarderHttpClientFactoryTeste`).
- **Relógio:** o `FakeTimeProvider` substitui o relógio para o vencimento do token, sem esperar 5 min.
- **Casos mínimos de toda rota do Bff:** caminho feliz, sem sessão (login do Keycloak na página; 401 no repasse e no
  `/bff/sessao`), sem o papel (403), sem `X-CSRF` no repasse (403 sem chamar a Api), Api fora do ar (502 no repasse) e
  `Production` (a tela e o repasse do Swagger para `hub.admin`, com o "Try it out" completo). Os logs em `Information` não
  trazem token, cookie nem o caminho repassado.
- **Realm:** os testes de integração leem o arquivo do realm e conferem o client confidencial `integrationhub-web`, os
  escopos, os papéis no id token e o idioma pt-BR; e também os dois papéis (o `hub.admin` composto), os usuários de teste
  com o e-mail como login, o client da conta de serviço com o escopo `kc-admin-api` e os papéis `manage-users` e
  `view-realm`, e o mapper do nome completo.
- **Repasse com o papel:** o analista e o admin são repassados; sem papel, 403 sem chamar a Api; o 403 da Api volta sem
  mudança; o analista que abre a `/swagger` vai à `/acesso-negado` com `papel=hub.admin`.

### App Angular

Os testes ficam ao lado do código (`<arquivo>.spec.ts`) e rodam com o `ng test`, que usa o Vitest e o jsdom. O nome do
teste diz o comportamento, em português e sem acento (`deve mostrar sem dados quando a api nao respondeu na ultima
verificacao`).

- **Regras puras, sem DOM:** situação geral, contagens, rótulos, formatos de data, versão curta, disponibilidade, médias,
  janela do histórico, escala do gráfico e "Sem dados" são testados como funções TypeScript, sem `TestBed`.
- **Serviços, interceptors e guard:** `HttpTestingController` para as chamadas ao Bff (caminho feliz, 401, falha e o
  timeout de 10 s da Api), `RouterTestingHarness` para o guard e um `WINDOW_LOCATION` falso para as idas ao login e à
  `/erro`, sem sair da página do teste.
- **Componentes:** `TestBed`, com os harnesses do Angular Material e do CDK (`MatButtonHarness`, `MatSidenavHarness`,
  `MatDialogHarness`, `MatInputHarness`, `MatTableHarness`) nos que têm interação: "Atualizar agora", menu, tema, "Sair",
  a busca e as páginas da lista de usuários, os diálogos (criar, editar, trocar perfil, confirmação e senha temporária
  com o "Copiar") e os filtros da auditoria. O teste faz o gesto (clica, abre o menu) e confere o
  que a tela mostra depois. O intervalo da `/rest` usa os relógios falsos do Vitest (`vi.useFakeTimers`).
- **Arquitetura do app:** o `FrontEndTests`, do `IntegrationHub.ArchitectureTests`, lê os arquivos de `src/app` e confere
  a estrutura, as separações e os nomes ([seção 7](#7-testes-de-arquitetura)).
- **Gate:** os testes, o lint sem warnings, o `knip` e o build do app rodam em toda mudança no front-end
  ([CONVENCOES-CODIGO.md](CONVENCOES-CODIGO.md#14-front-end-angular)).

### Teste pelo navegador

Tela ou rota nova também é testada com o Aspire rodando e o Keycloak de verdade: login do
`admin.teste@integrationhub.local` (chega à `/rest`, com Usuários e Auditoria) e do `consulta.teste@integrationhub.local`
(chega à `/rest` e vê o "Acesso negado" com o papel em `/usuarios`, `/auditoria` e `/swagger`), a `/rest` com uma
dependência parada, o Swagger com o "Try it out", as ações da gestão de usuários com o Keycloak de verdade, o "Sair" e as
larguras de 375 a 1920 px, sem rolagem horizontal. Os scripts ficam fora do repositório e nunca guardam senha ou token.

## 10. Referências

| Tema | Link oficial |
|---|---|
| xUnit v3 | [Getting started with xUnit.net v3](https://xunit.net/docs/getting-started/v3/getting-started) |
| FakeItEasy | [Documentação](https://fakeiteasy.github.io/docs/stable/) |
| Shouldly | [ShouldBe](https://docs.shouldly.org/documentation/equality/shouldbe) |
| `FakeTimeProvider` | [Testing with FakeTimeProvider](https://learn.microsoft.com/dotnet/core/extensions/timeprovider-testing) |
| Testes de integração | [Integration tests in ASP.NET Core](https://learn.microsoft.com/aspnet/core/test/integration-tests?view=aspnetcore-10.0), [Alba](https://jasperfx.github.io/alba/guide/gettingstarted.html) |
| Wolverine nos testes | [Testing (tracked sessions)](https://wolverinefx.net/guide/testing.html) |
| Testcontainers | [PostgreSQL](https://dotnet.testcontainers.org/modules/postgres/), [RabbitMQ](https://dotnet.testcontainers.org/modules/rabbitmq/) |
| WireMock.Net | [WireMock.Net](https://wiremock.org/dotnet/) |
| Testes do Angular | [Testing](https://angular.dev/guide/testing), [Component harnesses](https://angular.dev/guide/testing/component-harnesses-overview), [Vitest](https://vitest.dev/) |
| ArchUnitNET | [ArchUnitNET](https://archunitnet.readthedocs.io/en/latest/) |
