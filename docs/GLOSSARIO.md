# Glossário

Termos usados na documentação e no código. Numa spec, use estes termos com este sentido; se precisar de um termo novo,
acrescente-o aqui.

## Arquitetura

| Termo | Significado no projeto |
|---|---|
| **Hexagonal (ports e adapters)** | O núcleo (`SharedKernel`, `Domain` e `Application`) não conhece tecnologia. Ele declara **ports** (interfaces) e o mundo de fora entra e sai por **adapters** (controllers, jobs, banco, Salesforce) |
| **Port** | Interface que o núcleo usa para falar com algo de fora. Ex.: `IUsuarioPort` (Keycloak), `ICrmLeadPort` (Salesforce), `IRegistroAuditoriaRepository` (banco). Fica no `Application/Ports`, no `Application/Abstractions` ou no `Domain` |
| **Adapter** | Implementação de um port com uma tecnologia. Ex.: `KeycloakUsuarioAdapter` (Admin API do Keycloak), `SalesforceLeadAdapter` (HTTP + SOQL), `RegistroAuditoriaRepository` (EF Core) |
| **Domínio** | Entidades e regras de negócio, sem dependência de pacote nenhum |
| **SharedKernel** | Projeto com a base do domínio, usada por todas as entidades: `Entity`, `IBusinessRule` e as exceções de domínio. Não tem pacote nem referência ([ADR-0036](adr/0036-sharedkernel-e-organizacao-de-pastas.md)) |
| **Health checks** | Rotas anônimas que a plataforma consulta: `/alive` (o processo responde) e `/health` (PostgreSQL, RabbitMQ e Keycloak respondem), só com `Healthy` ou `Unhealthy` |
| **Status da aplicação** | `GET /api/v1/status`: aplicação, ambiente, versão com o commit, data do build, situação de cada dependência (`Conectado` ou `Erro`) e os conectores instalados. Com o papel `hub.analista` |
| **Conectores (no status)** | Lista `conectores` do status: os conectores ligados à Api, tirados dos assemblies `IntegrationHub.Connectors.<Nome>`, sem health check e sem chamar o sistema externo |
| **`hub.analista`** | Papel do Keycloak de quem só lê: status, consultas dos dados de integração, acompanhamento das execuções e dos lotes e exportações. Não altera nada ([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)) |
| **`hub.admin`** | Papel composto do Keycloak: inclui o `hub.analista` e dá também alterar dados, a tela do Swagger do Bff, o painel do Hangfire, a gestão de usuários e a auditoria. O token de quem o tem traz os dois papéis |
| **BFF** | *Backend for frontend*: o `IntegrationHub.Bff`, terceiro processo, host sem telas que faz o login no Keycloak, guarda a sessão em cookie, entrega o app Angular e repassa as chamadas dele para a Api com o token do usuário, que nunca vai para o navegador; serve também a tela do Swagger e, na Fase 4, o painel do Hangfire ([ADR-0040](adr/0040-front-end-angular-com-bff.md)) |
| **App Angular** | `IntegrationHub.Web`, o front-end: página `/rest` com o status, usuários, auditoria, menu, tema e páginas de aviso. Roda no navegador e fala só com o Bff ([ADR-0040](adr/0040-front-end-angular-com-bff.md)) |
| **Sessão do app** | `GET /bff/sessao`: login, papéis, ambiente, intervalo de atualização, token antiforgery do logout e links de observabilidade (a URL só para `hub.admin`), carregados uma vez na subida do app |
| **Repasse** | No Bff, a passagem das chamadas do app e da tela do Swagger para a Api (YARP), com o token do usuário no lugar do cookie |
| **Entidade** | Classe do domínio com identidade (`Id`) e métodos que mudam o estado respeitando as regras. Ex.: `Conta`, `AtualizacaoEmLote` |
| **Regra (`IBusinessRule`)** | Classe pequena que diz se uma condição de negócio foi violada; a entidade a verifica com `CheckRule` antes de mudar |
| **Repositório** | Port de escrita de uma entidade (`I<Entidade>Repository`): busca para alterar e adiciona. Sem genérico e sem `SaveChanges` |
| **Query service** | Port de leitura (`I<Entidade>Queries`): consulta com `AsNoTracking` e devolve DTO, sem carregar a entidade |
| **DTO** | Record só com dados, usado na API e nos ports de consulta. Fica em `TransferObjects/<Assunto>/` |
| **CQRS (aqui)** | Separação simples entre escrever (repositório + entidade) e ler (query service + DTO), com o mesmo banco |
| **Mediator** | O `IMessageBus` do Wolverine usado para chamar um caso de uso **na hora** (`InvokeAsync`), sem fila |
| **Identity** | O projeto `IntegrationHub.Identity`: o adapter da Admin API do Keycloak para a gestão de usuários, com a estrutura de um conector, mas fora da lista de conectores. Só a Api o referencia ([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)) |

## Usuários e acesso

| Termo | Significado no projeto |
|---|---|
| **Perfil** | O acesso de um usuário na língua do hub (`PerfilUsuario`): **Administrador** (tem o `hub.admin`), **Analista** (só o `hub.analista`) ou **Sem perfil** (nenhum dos dois). A tela de usuários dá e troca o perfil; o adapter traduz para os papéis do Keycloak |
| **Conta de serviço** | O usuário técnico do client confidencial `integrationhub-gestao-usuarios`, com que a Api chama a Admin API do Keycloak: só os papéis `manage-users` e `view-realm` e o escopo `kc-admin-api`. O secret dela fica só na Api |
| **Senha temporária** | Senha forte que o hub gera ao criar um usuário ou redefinir a senha, mostrada uma única vez ao administrador; o Keycloak obriga a troca no primeiro login. Nunca vai para log, banco ou auditoria |
| **Administrador inicial** | O primeiro `hub.admin`, criado (ou reativado) pela Api na subida quando o realm não tem nenhum `hub.admin` ativo, com o e-mail de `Bootstrap:EmailAdministrador` e a senha temporária de `Bootstrap:SenhaTemporaria`. O autor na auditoria é "Sistema (subida)" |
| **Trava de acesso** | Regra que recusa (422) tirar o próprio acesso ou tirar, desativar ou excluir o último `hub.admin` ativo |
| **Auditoria** | Trilha de quem fez o quê no hub: a tabela `registros_auditoria` (quando, ação, objeto, autor, alvo como estava na hora, resultado `Sucesso` ou `Falha`, campos alterados sem valores, perfil dado e `traceId`), com as ações de usuário, a atualização imediata e as consultas ao Salesforce, gravada só pelo `RegistrarAuditoriaRequest`, e a tela "Auditoria" do app, só para `hub.admin` |
| **Login pelo e-mail** | No realm, o e-mail é o login (`registrationEmailAsUsername`): trocar o e-mail troca o login, e os usuários de teste entram como `admin.teste@integrationhub.local` e `consulta.teste@integrationhub.local` |

## Mensageria e processamento

| Termo | Significado no projeto |
|---|---|
| **Request** | Mensagem chamada pelo mediator e processada na hora, no mesmo processo (`<Acao>Request`) |
| **Command** | Mensagem enviada para uma **fila** do RabbitMQ e processada depois, no `Jobs` (`<Acao>Command`) |
| **Handler** | Classe com o método `Handle` que processa um Request ou um Command (`<Acao>Handler`) |
| **Evento** | **Não usamos.** Não há "aconteceu X, quem quiser que reaja"; todo trabalho tem destino certo |
| **Fila** | Fila do RabbitMQ com o nome do comando em kebab-case. Uma fila por comando |
| **Fila quorum** | Tipo de fila do RabbitMQ gravada em disco e replicada entre os nós do cluster |
| **DLQ** | Fila de erros (`<fila>-erros`) para onde vai a mensagem que esgotou as tentativas. Ninguém a reprocessa sozinho |
| **Outbox** | Tabela do Wolverine onde a mensagem é gravada **na mesma transação** dos dados, antes de ir para o RabbitMQ |
| **Inbox** | Tabela do Wolverine onde a mensagem recebida é gravada antes de processar, para não processar duas vezes |
| **Transação automática** | O Wolverine abre a transação antes do handler e faz o commit (dados + outbox) no fim |
| **`[NonTransactional]`** | Atributo do Wolverine que tira um handler da transação automática. Usado em quem chama o Salesforce ou faz trabalho longo; esse handler grava por `Request` e não envia mensagem |
| **Request de gravação** | `Request` chamado com `InvokeAsync` por um handler `[NonTransactional]` para gravar um resultado na sua própria transação |
| **Modo de durabilidade** | Como o Wolverine coordena os processos: `Solo` (um processo, só no dev) ou `Balanced` (vários, com líder) |
| **Circuit breaker** | Pausa uma fila (ou as chamadas HTTP) quando a taxa de falhas passa do limite, para não insistir num sistema fora do ar |
| **Idempotência** | Processar a mesma mensagem duas vezes dá o mesmo resultado que processar uma |
| **Job recorrente** | Job do Hangfire que roda por horário (cron). Só para trabalho disparado pelo relógio |

## Salesforce

| Termo | Significado no projeto |
|---|---|
| **Org** | Uma instância do Salesforce (de uma empresa). No dev, uma org **Developer Edition** gratuita |
| **Objeto (sObject)** | Tabela do Salesforce: `Account` (Conta), `Contact` (Contato), `Opportunity` (Oportunidade), `Lead`, `Case` (Caso), `Product2` (Produto), `PricebookEntry` (Preço) |
| **`ObjetoCrm`** | Enum do hub com os objetos que têm cópia local e atualização em lote: `Conta`, `Contato`, `Oportunidade` |
| **`IdCrm`** | O `Id` do registro no Salesforce, sempre com **18 caracteres** (a API REST devolve 18; a versão de 15 diferencia maiúsculas) |
| **SOQL** | Linguagem de consulta do Salesforce (`SELECT Id, Name FROM Account WHERE ...`). Vai na URL do `GET /query` |
| **`query` e `queryAll`** | Recursos REST que executam SOQL. O `queryAll` também traz os registros excluídos (na lixeira) |
| **`SystemModstamp`** | Data e hora da última alteração do registro, incluindo as feitas pelo sistema. É a base do sincronismo |
| **`IsDeleted`** | Indica que o registro está na lixeira do Salesforce (só aparece com `queryAll`) |
| **Lixeira** | Onde o registro excluído fica por 15 dias antes de sumir de vez |
| **Atualização imediata** | Alteração de um registro pela REST (`PATCH /sobjects/...`), com resposta na hora (204, 404, 422 ou 503), pelos `PATCH` de contas, contatos e oportunidades da Api; cada uma vai para a auditoria com a ação `Atualizar` |
| **Recusado pelo CRM** | O 422 (`comum.rejeitado_pelo_crm`) de quando o Salesforce recusa a atualização imediata (validation rule, campo obrigatório, campo sem permissão, picklist restrita); o `detail` traz os erros dele |
| **`Sforce-Limit-Info`** | Cabeçalho das respostas do Salesforce com o uso da cota (`api-usage=18/15000`); o hub o publica nas métricas `integrationhub.salesforce.api_usada` e `api_limite` |
| **sObject Collections** | Recurso REST que altera até 200 registros numa chamada, de forma síncrona, com resultado por registro. Usado pelo endpoint `atualizacoes-em-lote` (até 2.000) |
| **Bulk API 2.0** | API assíncrona para gravar muitos registros: cria um **job de ingestão**, envia um CSV e consulta o resultado depois. Usada pelo endpoint `atualizacoes-em-massa` (até 10.000) |
| **Job de ingestão** | Trabalho do Bulk API no Salesforce (`JobIdCrm`). Não confundir com job do Hangfire |
| **External Client App** | Cadastro do hub no Salesforce que permite o OAuth (client id e secret) |
| **Client credentials** | Fluxo OAuth em que o hub se autentica sozinho, sem usuário humano, rodando como o usuário de integração |
| **Usuário de integração** | Usuário do Salesforce só para o hub, com o mínimo de permissões (o "integration user" do app) |
| **Token (sessão)** | Credencial temporária para chamar a API. Fica em cache em memória |
| **Cota de API** | Limite de chamadas à API do Salesforce em 24 horas, compartilhado pela org inteira. Toda chamada HTTP conta (REST, Collections e Bulk) |
| **Integration user** | O usuário de integração configurado na External Client App para o fluxo client credentials |

## Sincronismo e lotes

| Termo | Significado no projeto |
|---|---|
| **Cópia local** | Tabela do hub com os registros de um objeto do Salesforce (`contas`, `contatos`, `oportunidades`). Só o sincronismo grava nela |
| **Consulta na hora** | Consulta que vai ao Salesforce a cada requisição (leads, casos, produtos e preços), sem cópia local; cada uma gasta uma chamada da cota e vai para a auditoria com a ação `Consultar`, sem os valores |
| **Sincronismo incremental** | Trazer do Salesforce só o que mudou desde a última vez |
| **Sincronização completa** | Ler o objeto inteiro, regravar até os registros iguais e marcar como excluído o que não veio. Manual (`?completa=true`); usada depois de campo novo ou de muito tempo parado |
| **Reconciliação** | Marcar como excluídos os registros locais que não existem mais no Salesforce; feita no fim da sincronização completa |
| **Marca d'água** | O maior `ModificadoNoCrmEm` já gravado na cópia local; o sincronismo lê a partir dela |
| **Margem de segurança** | Os 5 minutos que a leitura volta antes da marca d'água, para pegar gravações atrasadas do Salesforce |
| **Paginação por chave** | Cada página começa depois do `(SystemModstamp, Id)` do último registro lido, em vez de pular N registros |
| **`ExecucaoSincronizacao`** | Registro de uma execução do sincronismo de um objeto, com gatilho, status e totais |
| **Execução sem progresso** | Execução `EmAndamento` cuja `AtualizadaEm` não muda há mais de 30 min; a próxima a encerra como `Falhou` |
| **`AtualizacaoEmLote`** | Registro de um lote de atualizações enviado ao Salesforce (pelo sObject Collections ou pelo Bulk API 2.0), com via, status e falhas por registro |
| **Atualização em massa** | Lote enviado pelo Bulk API 2.0, pedido em `atualizacoes-em-massa`. Também é uma `AtualizacaoEmLote`, com `Via = Bulk` |
| **Falha por registro** | Registro do lote que o Salesforce recusou, ou que ele não chegou a processar (`IdCrm` + mensagem de erro). O resto do lote é aplicado |
| **Via** | Caminho de um lote: `Collections` (endpoint `atualizacoes-em-lote`, até 2.000) ou `Bulk` (endpoint `atualizacoes-em-massa`, até 10.000), escolhido por quem chama |
| **Envio interrompido** | Lote que parou no meio do envio; é resolvido sem aplicar o mesmo job duas vezes |
| **Exportação** | Arquivo CSV gerado da cópia local em segundo plano, guardado por 24 h e baixado só por quem pediu |

## Tempo e identificadores

| Termo | Significado no projeto |
|---|---|
| **`TimeProvider`** | Relógio do .NET injetado nas classes. Única fonte de "agora" no código ([CONVENCOES-CODIGO.md](CONVENCOES-CODIGO.md#5-relógio-e-datas)) |
| **`FakeTimeProvider`** | Relógio controlado usado nos testes |
| **Guid v7** | Guid que começa com o instante da criação (`Guid.CreateVersion7(agora)`); fica em ordem de criação no índice do banco |
| **UTC** | Toda data com hora é gravada e trafega em UTC; a conversão para o fuso do usuário é do front |
