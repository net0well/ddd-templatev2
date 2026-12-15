# Roadmap

Cada fase termina com tudo compilando, testes verdes e a documentação atualizada. Cada item com mais de um arquivo
passa pelo fluxo de [SDD.md](SDD.md) (spec → plano → tarefas).

O IntegrationHub é também um **template**: o ponto de partida bem estruturado para projetos de integração. Cada padrão
entra com um exemplo real e completo (código, testes e documentação), sem peças especulativas; quando um recurso só
precisa existir como referência, fica um exemplo só (como a mensageria, abaixo).

## Fase 0: Fundação e spikes

- [x] Repositório: `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `BannedSymbols.txt`, `.editorconfig`
      e `IntegrationHub.slnx`.
- [x] Escolher a ferramenta de SDD: TLC Spec-Driven ([SDD.md](SDD.md#1-ferramenta)); as funcionalidades 001 e 002
      usaram o GitHub Spec Kit.
- [x] Projetos com as referências permitidas e `IntegrationHub.ArchitectureTests`.
- [x] Interfaces de ciclo de vida + `AddInjectableServices` (Scrutor).
- [x] AppHost: PostgreSQL, RabbitMQ, Keycloak (realm `integrationhub`) e WireMock, com tags de imagem fixas
      ([ADR-0032](adr/0032-aspire-17-ambiente-local.md)).
- [x] **Org Salesforce Developer Edition** com usuário de integração e External Client App (client credentials); as
      respostas reais viraram mapeamentos do WireMock
      ([DESENVOLVIMENTO-LOCAL.md](DESENVOLVIMENTO-LOCAL.md#org-developer-edition)).
- [x] **Spike do Wolverine** ([FILAS.md](FILAS.md#9-pontos-validados-no-spike-da-fase-0)), comparando a 6.67.0 e a 7.0:
      os nove pontos passaram nas duas; escolhida a 6.67.0 ([ADR-0033](adr/0033-wolverinefx-6-67.md)).
- [x] **Spike do Salesforce** (na org de desenvolvimento), com os resultados em
      [CONECTORES.md](CONECTORES.md#14-pontos-validados-no-spike-da-fase-0) e o job abortado no
      [ADR-0034](adr/0034-nao-processados-de-job-bulk-abortado.md):
  - resposta do token (sem `expires_in`) e tempo de sessão efetivo;
  - `queryAll` com o filtro `SystemModstamp >= x AND (SystemModstamp > x OR Id > y)` e `ORDER BY SystemModstamp, Id`;
  - precisão do `SystemModstamp` devolvido;
  - `PATCH` com `null` num campo (limpa o campo?) e `PATCH` em registro na lixeira (status HTTP e código
    `ENTITY_IS_DELETED`), que o guia da REST não descreve;
  - sObject Collections: ordem dos resultados e falha sem `id`;
  - Bulk API 2.0: ciclo com `update`, `failedResults`, `unprocessedrecords` e abortar um job `Open`.
- [x] Confirmar que o Swashbuckle 11 lê o `[EndpointSummary]` e os documentos por versão (confirmado na Fase 1, com o
      `GET /api/v1/status`).

## Fase 1: Núcleo, persistência e API base

- [x] `SharedKernel` (`Entity`, regras e exceções de domínio) e `Domain/Crm` (`ObjetoCrm`, retirado sem uso na gestão
      de usuários; volta na Fase 3), com nada solto na raiz dos projetos
      ([ADR-0036](adr/0036-sharedkernel-e-organizacao-de-pastas.md)).
- [x] `Persistence`: `IntegrationHubDbContext`, `SchemaHelper`, `LikeHelper`, factory (com as mesmas opções do runtime).
- [x] `Api`:
  - autenticação Keycloak, policies (os papéis por assunto da época e o `hub.admin`, trocados por `hub.analista` e
    `hub.admin` na gestão de usuários), rate limit (429), CORS, forwarded headers e ProblemDetails;
  - versionamento e Swagger por ambiente;
  - telemetria e health checks anônimos (`/alive` e `/health`);
  - `GET /api/v1/status` ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md)).
- [x] `Application/Common`: exceções, `PagedResponse`, `RuleBuilderExtensions`, options, FluentValidation em pt-BR (o
      que ficou sem uso saiu na gestão de usuários; cada fase recria o que precisar).

## Página de status (projeto Web)

Funcionalidade própria depois da base da Fase 1 ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md),
[ADR-0038](adr/0038-projeto-web-administrativo.md)).

- [x] Projeto Web no AppHost, em `https://localhost:7110`, com login OIDC pelo Keycloak (client `integrationhub-web`
      confidencial, PKCE, tela de login em pt-BR), tokens só no servidor e renovados antes de vencer, e o papel
      `hub.admin`; as telas em Blazor foram trocadas pelo app Angular na funcionalidade seguinte.
- [x] Página `/rest`: versão, ambiente, dependências e conectores do `GET /api/v1/status`, atualizada a cada 30 s e no
      "Atualizar agora", com o gráfico do tempo de resposta e o histórico da sessão; páginas de acesso negado (403), erro
      e não encontrada; tema claro e escuro.
- [x] Menu lateral com as telas futuras desabilitadas, como "em breve": Sincronizações, Lotes, Exportações, Hangfire e
      Usuários.
- [x] Tela do Swagger no Web, em `Development` e `Production`, só para `hub.admin`, com o JSON e o "Try it out"
      completo repassados à Api com o token do usuário.
- [x] `conectores` no `GET /api/v1/status`, sem health check (o Salesforce não gasta cota a cada verificação).
- [x] Só `Development` e `Production`: a tela anônima da Api fica só no `Development`; em `Production`, a Api serve só
      o JSON, com `hub.admin`.
- [x] Link "Painel do Aspire" do menu já autenticado no dev: o AppHost entrega ao Web a URL de login do painel com o
      token da subida.
- [x] Regras de nomes do código aplicadas na solução, com o teste de arquitetura dos nomes
      ([ADR-0039](adr/0039-regras-de-nomes.md)).

## Front-end em Angular (projetos Bff e Web)

Funcionalidade própria, antes da gestão de usuários ([ADR-0040](adr/0040-front-end-angular-com-bff.md)).

- [x] App Angular 22 (`IntegrationHub.Web`) com Angular Material no lugar das telas Blazor: a `/rest`, o menu, o tema e
      as páginas de aviso, com o mesmo comportamento e o visual aprovado; o selo do ambiente mostra a sigla ("DEV",
      "PRD").
- [x] Host C# sem telas (`IntegrationHub.Bff`, em `https://localhost:7110`): login no Keycloak, sessão em cookie,
      `/bff/sessao`, logout por formulário com antiforgery, arquivos do app só com sessão e repasse de `/api/...` com o
      token do usuário, que nunca vai para o navegador.
- [x] App organizado em `core/`, `shared/` e `features/<area>/`, com as regras de tela em TypeScript puro, os testes do
      Angular (Vitest) no gate, junto do lint, do `knip` e do build, e o `FrontEndTests` conferindo a estrutura.
- [x] AppHost com o `ng serve` (`AddViteApp`) só ao rodar localmente; na publicação, o build do Angular vai dentro do
      Bff.
- [x] Código sem uso removido depois da migração, com o build e os testes verdes a cada remoção.

## Gestão de usuários e permissões (app Angular e Api)

Funcionalidade própria, depois do front-end em Angular, com as telas no app e protótipo no mesmo visual
([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)).

- [x] Dois papéis: `hub.analista` (status, consultas, acompanhamento e exportações; não altera nada) e `hub.admin`,
      composto, que inclui o `hub.analista` e dá também alterar dados, o Swagger, o Hangfire, os usuários e a auditoria.
      Os papéis por assunto saíram do realm, da Api, do Bff, do app, dos testes e dos docs. Clientes de máquina ficam de
      fora por enquanto.
- [x] Papel de cada rota da Api, do Bff e das telas do app, hoje e nas Fases 2 a 4, na tabela de
      [SEGURANCA.md](SEGURANCA.md#1-keycloak): a `/rest` e o `GET /api/v1/status` passaram ao `hub.analista`, o repasse
      do Bff exige o `hub.analista` e deixa o papel de cada rota para a Api, e o "Acesso negado" diz o papel que falta.
- [x] Telas de usuários no app, só para `hub.admin`: listar com busca, ver, criar com senha temporária (mostrada uma
      vez), editar nome e e-mail, trocar o perfil, desativar, reativar, redefinir a senha e excluir, pela Admin API do
      Keycloak com uma conta de serviço restrita (`manage-users` e `view-realm`) que só a Api tem, no projeto
      `IntegrationHub.Identity`; travas contra tirar o próprio acesso e o último administrador ativo; o e-mail como
      login.
- [x] Auditoria: tabela `registros_auditoria` com cada ação na gestão de usuários (sucesso e falha), gravada pelo
      `RegistrarAuditoriaRequest`, e a tela "Auditoria" do app, só para `hub.admin`.
- [x] Persistência e transação automática do Wolverine em uso (schema `wolverine`), sem o RabbitMQ; a Api passa a
      depender do PostgreSQL na subida.
- [x] Primeiro administrador: na subida, se nenhum usuário ativo do realm tiver o `hub.admin`, a Api cria (ou reativa)
      o do e-mail da configuração, com a senha temporária do cofre, e o Keycloak obriga a troca no primeiro login.
      Idempotente. Nunca os usuários de teste, que ficam só no realm do dev.
- [x] Código morto removido (papéis antigos, options, helpers e exceções sem chamador da base das Fases 2 a 4), cada
      remoção provada pelo build e pelos testes; as próximas fases recriam o que precisarem, a partir destes docs.

## Fase 2: Conector Salesforce, consultas na hora e atualização imediata

Feita ([ADR-0042](adr/0042-conector-salesforce-sincrono.md)): as consultas e a atualização imediata respondem dentro da
requisição, sem tela própria no app; quem chama é outro sistema ou a tela do Swagger do Bff.

- [x] `Connectors.Salesforce`: options validadas na subida, `SalesforceTokenProvider` com HybridCache
      (`DisableDistributedCache`), `SalesforceIndisponivelHandler` (503 `comum.salesforce_indisponivel`, também na cota
      esgotada), `SalesforceAutenticacaoHandler` (renova no 401), `SalesforceUsoApiHandler`, `SalesforceClient`,
      `SoqlHelper`, `DataHoraHelper` e resiliência (10 s por tentativa, 30 s no total, só o `GET` repete).
- [x] Ports, adapters e endpoints de leads, casos e produtos/preços (200, 400, 404, 429, 503), com o `hub.analista`.
- [x] Atualização imediata (`PATCH`) de contas, contatos e oportunidades (204, 400, 404, 422, 429, 503), com o
      `hub.admin`; o JSON enviado nunca leva `null`.
- [x] Testes do conector com o WireMock por teste (`IntegrationHub.Connectors.Salesforce.Tests`: token, SOQL, escape,
      `PATCH`, resiliência, métricas e logs) e de integração das 10 rotas.
- [x] Recriado o que saiu sem uso e a fase usa: a política de limite `salesforce` (30 requisições por minuto por
      usuário), a exceção da recusa do Salesforce (422 "Recusado pelo CRM"), as validações do CRM (`IdCrm()`,
      `TextoAlteravel`, `EmailAlteravel` e o limite de página) e o 503 com o código do Salesforce.
- [x] Atualização imediata e consultas gravadas na auditoria, no padrão da gestão de usuários: ações `Atualizar` e
      `Consultar`, o objeto e o idCrm no alvo, sem os valores. A tela de auditoria do app ganhou "Atualizar" e
      "Consultar" no filtro de ação e mostra o objeto e o idCrm no alvo.
- [x] Métricas do Salesforce (`integrationhub.salesforce.tokens`, `api_usada` e `api_limite`) e da atualização
      imediata (`integrationhub.atualizacoes_imediatas`).
- [x] Sem health check do Salesforce: o conector não entra no `/health` nem nas dependências do `GET /api/v1/status`
      (gastaria cota de API a cada verificação); o status só o lista em `conectores`.
- [x] WireMock do dev com casos, produtos, preços, o cabeçalho `Sforce-Limit-Info` e as respostas de erro; o Jobs fica
      sem o conector até a Fase 3, e só a Api recebe as credenciais do Salesforce.

Papéis das rotas novas ([SEGURANCA.md](SEGURANCA.md#1-keycloak)): consultas de leads, casos e produtos com
`hub.analista` (que o `hub.admin` inclui); `PATCH` de contas, contatos e oportunidades com `hub.admin`.

## Fase 3: Filas e sincronismo

> **A reorganizar no início da fase** ([proposta](#proposta-processos-api-workers-e-scheduler)): cada sincronismo vira
> um **job recorrente do Hangfire** (sincronismo de contas, de contatos, de oportunidades e assim por diante), rodando
> no `Scheduler`; por isso o Hangfire sobe da Fase 4 para esta. A mensageria fica só para trabalho pesado sob demanda,
> como os relatórios e as exportações, com um exemplo completo no `Workers`. Os itens abaixo, escritos com o
> sincronismo pela fila, serão revistos no estudo.

- [ ] `Infrastructure`: Wolverine com RabbitMQ, filas quorum, DLQ, políticas de erro, circuit breaker e consumidor único
      nas filas de sincronismo (a persistência e a transação já estão em uso desde a gestão de usuários).
- [ ] Processos separados por papel ([proposta abaixo](#proposta-processos-api-workers-e-scheduler)): `Workers`
      consumindo as filas e o atual `Jobs` renomeado para `Scheduler`, só com o Hangfire.
- [ ] Entidades `Conta`, `Contato`, `Oportunidade` e `ExecucaoSincronizacao`, com configurações, repositórios, queries e
      a migration; o `ObjetoCrm`, o `SincronismoOptions` e as constantes das tabelas (e do schema do Hangfire) no
      `SchemaHelper` voltam com elas.
- [ ] Sincronismo manual gravado na auditoria.
- [ ] O Jobs (ou o `Workers` e o `Scheduler`) volta a registrar o conector do Salesforce
      (`AddSalesforceConnector(builder.Configuration)`), com as credenciais passadas pelo AppHost também a ele, e a
      telemetria (OpenTelemetry, serviço `integrationhub-jobs`).
- [ ] Políticas de erro do Wolverine só nos `Command` de fila: elas valem também para o `InvokeAsync` local, e uma
      repetição registrada para todas as mensagens repetiria o `PATCH` da atualização imediata.
- [ ] Leitura incremental nos adapters; `Sincronizar<Objetos>`, `Gravar<Objetos>Sincronizadas` e
      `ConcluirSincronizacaoDe<Objetos>`; sincronização completa.
- [ ] Endpoints: `POST /<objeto>/sincronizacoes`, `GET /sincronizacoes`, consultas da cópia local.
- [ ] Testes: carga inicial em páginas, alteração, exclusão, volta da lixeira, completa com registro sumido, 409,
      execução sem progresso.
- [ ] App Angular: tela de consulta das execuções de sincronismo, habilitando o item "Sincronizações" do menu (em
      discussão: ver "Logs de erro no app" nas decisões em aberto).

Papéis das rotas novas: consultas da cópia local (`GET /contas`, `/contatos`, `/oportunidades`) e `GET /sincronizacoes`
com `hub.analista`; `POST /<objeto>/sincronizacoes` com `hub.admin`.

## Fase 4: Lotes, exportações e jobs do Hangfire

- [ ] Armazenamento do Hangfire no PostgreSQL e servidor no `Jobs`.
- [ ] **Painel do Hangfire no Bff** (`/hangfire`, papel `hub.admin`), só com o armazenamento (sem servidor de jobs) e
      usuário de banco restrito ao schema `hangfire`; habilita o item "Hangfire" do menu do app
      ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md),
      [ADR-0040](adr/0040-front-end-angular-com-bff.md)).
- [ ] `SincronizarCrmJob` (a cada 15 min) e `IniciarSincronizacoesAgendadas`.
- [ ] `AtualizacaoEmLote` com a migration; formatador (JSON e CSV); adapter de sObject Collections e do Bulk API 2.0.
- [ ] Endpoints `POST /<objeto>/atualizacoes-em-lote` (Collections), `POST /<objeto>/atualizacoes-em-massa` (Bulk) e
      `GET /atualizacoes-em-lote` (com falhas).
- [ ] Fila `enviar-atualizacao-em-lote`, `AcompanharAtualizacoesEmLoteJob`, envio interrompido e expiração.
- [ ] `Exportacao` com a migration, `IGeradorCsv`, fila `gerar-exportacao`, endpoints e `ExpirarExportacoesJob`; o
      `AtualizacoesEmLoteOptions` e o `ExportacoesOptions` voltam com os lotes e as exportações.
- [ ] Lotes e exportações gravados na auditoria.
- [ ] Testes: lote por Collections e por Bulk (concluído, com falhas, rejeitado, interrompido, expirado); exportação
      (filtro, limite, download por outro usuário); painel sem sessão (login) e sem o papel (403).
- [ ] App Angular: tela de exportações, para pedir a exportação de dados, acompanhar e baixar o CSV, habilitando o item
      "Exportações" do menu.
- [ ] App Angular: tela de Lotes, habilitando o item "Lotes" do menu (mantida pelo usuário; detalhes a discutir no
      início da Fase 3): lista com objeto, via, situação, total, processados, com falha, quem pediu e quando, e o
      detalhe com as falhas registro a registro (`IdCrm` e mensagem do Salesforce), para quem precisa corrigir e
      reenviar. Complementa os logs de erro: as falhas de um lote são, em geral, de negócio (um registro recusado), e
      os logs cobrem as falhas técnicas.

Papéis das rotas novas: exportações (`POST /<objeto>/exportacoes`, `GET /exportacoes` e o download) e
`GET /atualizacoes-em-lote` com `hub.analista`; `POST /<objeto>/atualizacoes-em-lote` e `/atualizacoes-em-massa` com
`hub.admin`; painel do Hangfire com `hub.admin`.

## Fase 5: Endurecimento

- [ ] Observabilidade: demais métricas próprias (sincronismo, lotes e exportações; as do Salesforce e da atualização
      imediata já existem), painéis e alertas no Grafana, inclusive os do Salesforce, e amostragem no Collector.
- [ ] Grafana acessado só a partir do app, por quem é `hub.admin`, com login automático pelo mesmo Keycloak (OAuth
      genérico, client próprio no realm), como o painel do Aspire no dev: quem tem `hub.admin` entra como Admin do
      Grafana e quem não tem não entra (sem cair em Viewer); link em "Ferramentas", habilitado só para `hub.admin`.
- [ ] Imagens de container da Api, do Jobs e do Bff, com o build do Angular dentro do Bff (com ICU, para os fusos
      horários).
- [ ] CI: build, testes, testes de arquitetura, build, lint, `knip` e testes do app Angular, script idempotente de
      migrations e pacotes vulneráveis (NuGet e npm).
- [ ] Produção: HTTPS, restrição de rede do `/hangfire` e do `/health` (só a rede interna), `AllowedHosts` com o domínio
      real, org e usuário de integração de produção, retenção (logs, DLQ, histórico do Hangfire, execuções, lotes,
      exportações e auditoria).
- [ ] Gestão de usuários em produção: o client `integrationhub-gestao-usuarios` no Keycloak de produção, com o secret no
      cofre e a troca periódica; o `Bootstrap:*` no cofre; a Api chamando o Keycloak pelo mesmo endereço do token (a
      audiência da Admin API depende dele); os eventos de administração do Keycloak sem a representação do usuário.
- [ ] Bff em produção: chaves do Data Protection compartilhadas (várias instâncias e reinício do container), cabeçalhos
      de segurança, HSTS e CSP completa (cobrindo o app e a tela do Swagger em `/swagger`, com o `frame-ancestors 'self'`
      que o app e a `/erro` já têm e a `/swagger` ainda não), `AllowedHosts` com o domínio do Bff, as
      redes do ingress em `Seguranca:ProxyConfiavel:Redes`, limite de requisições por IP no ingress para o Bff (o login
      anônimo faz o Bff chamar o Keycloak) e o client `integrationhub-web` no Keycloak de produção com o secret no cofre.
- [ ] Realm de produção, no mínimo: proteção contra força bruta, política de senha e tempos de sessão revisados, sem os
      usuários de teste. O "Revoke Refresh Token" fica desligado: duas abas com a mesma sessão renovam no Bff com o
      mesmo refresh token, e com ele ligado a sessão cairia.
- [ ] Auditoria: guardar e mostrar também o login (ou o `sub`) do autor, com filtro por ele; hoje a tela mostra só o
      nome, que o próprio autor pode trocar.
- [ ] Primeiro administrador: tirar o `Bootstrap:*` do cofre depois do primeiro login e registrar um `Warning` com o id
      quando a subida reativar ou promover alguém.
- [ ] Máscara da query string nos traces: o hub nunca a desliga, e o deploy não leva as variáveis
      `OTEL_DOTNET_EXPERIMENTAL_ASPNETCORE_DISABLE_URL_QUERY_REDACTION` e
      `OTEL_DOTNET_EXPERIMENTAL_HTTPCLIENT_DISABLE_URL_QUERY_REDACTION`, que só o Aspire define no dev local, para o SOQL, a
      busca de usuários e o filtro da auditoria nunca aparecerem nos spans.
- [ ] Realm de produção: tirar do usuário a edição do próprio nome, sobrenome e e-mail no perfil de usuário, ou desligar
      o console de conta, para ninguém trocar o próprio nome ou o login fora do hub.
- [ ] Lista de usuários: acompanhar o custo na Admin API (até 30 chamadas por página com 1.000 usuários) quando o realm
      crescer, e a categoria `Polly` em `Warning` no `appsettings.json` da Api.
- [ ] Senha temporária: o diálogo lembra de entregá-la por um canal seguro, porque ela fica na área de transferência do
      sistema (e no histórico dela, no Windows).
- [ ] Revisão de segurança e de dados pessoais.

## Definição de pronto (qualquer tarefa)

- Compila sem warnings e sem símbolos proibidos.
- Testes de unidade das regras, handlers e adapters novos; integração quando muda endpoint, banco, fila ou job.
- `IntegrationHub.ArchitectureTests` verde.
- Código simples, nomes no padrão (`Command` ou `Request`) e um tipo por arquivo.
- Tabela nova declarada no `SchemaHelper`, com mapeamento em `Configurations/`.
- Migration gerada quando muda o banco, e nunca aplicada fora do ambiente local.
- Nenhuma chamada nova ao Salesforce sem pensar no custo de cota.
- Toda rota nova ou alterada (Api, Bff ou tela do app) com a policy do papel que exige (`hub.analista` ou `hub.admin`), na
  tabela do [SEGURANCA.md](SEGURANCA.md#1-keycloak), e teste de 401 e 403.
- Ação que muda dado a pedido de uma pessoa gravada na auditoria.
- Mudança no front-end com o build, o lint, o `knip` e os testes do Angular verdes, sem warnings.
- [Checklist de revisão](GUIA-DE-IMPLEMENTACAO.md#12-checklist-de-revisão) cumprido.
- Documentação e ADR atualizados quando a decisão muda.

## Proposta: processos Api, Workers e Scheduler

Decidido pelo usuário para o início da Fase 3, com estudo antes (detalhes viram ADR, revendo o ADR-0003):

| Processo | Papel | Não faz |
|---|---|---|
| `IntegrationHub.Api` | Só HTTP: recebe a requisição, executa o comando (ou responde a consulta) e, quando precisa, publica na fila | Consumir fila, rodar job |
| `IntegrationHub.Workers` (novo) | Escuta as filas do RabbitMQ e processa as mensagens (sincronismo, lotes, exportações) | Atender HTTP, agendar job |
| `IntegrationHub.Scheduler` (o atual `Jobs`, renomeado) | Só o Hangfire: jobs em segundo plano, sobretudo os recorrentes (a função principal); um job pode publicar na fila | Consumir fila, atender HTTP |

**Papel de cada um no trabalho em segundo plano** (decidido pelo usuário):

- **Sincronismo por job recorrente do Hangfire:** um job por objeto (sincronismo de contas, de contatos, de
  oportunidades e assim por diante), no `Scheduler`, que faz o trabalho ele mesmo, sem passar pela fila. O job é fino:
  chama o handler da `Application` pelo mediator, e a lógica fica lá.
- **Mensageria só para trabalho pesado sob demanda,** como relatórios e exportações: a Api publica, o `Workers`
  processa. Como o projeto é um template, basta um exemplo completo (a exportação), sem pôr fila em tudo.

**A estudar antes** (com o MCP do Microsoft Learn para o .NET e a documentação oficial do Wolverine e do Hangfire):

- **Nome:** `Scheduler`, escolhido pelo usuário; `Hangfire` foi descartado porque o namespace `IntegrationHub.Hangfire`
  esconderia o do pacote (`Hangfire.X` apontaria para o projeto).
- **Mensagens sem projeto de contratos** (decidido pelo usuário): os comandos (`<Acao>Command`) continuam na
  `Application` (`Commands/<Assunto>/<Acao>/`), que a Api, o `Scheduler` e o `Workers` referenciam. A estudar: onde
  ficam os handlers das filas e como configurar as rotas para a Api e o `Scheduler` publicarem na fila em vez de
  executar na hora, já que o Wolverine encontra o handler no próprio processo.
- **Wolverine em cada processo:** a Api e o Hangfire só enviam (outbox no PostgreSQL); o `Workers` só escuta. Conferir
  como desligar os listeners na Api e no Hangfire e como garantir o consumidor único das filas de sincronismo com mais
  de uma instância do `Workers` (single active consumer do RabbitMQ).
- **Sincronismo no Hangfire:** um job por objeto sem duas execuções ao mesmo tempo (o `DisableConcurrentExecution` ou
  um lock próprio, no lugar do consumidor único da fila); job longo com o tempo de invisibilidade do armazenamento no
  PostgreSQL (para outra instância não pegar o mesmo job no meio); o sincronismo manual
  (`POST /<objeto>/sincronizacoes`) enfileirando um job do Hangfire pela Api, que só usa o cliente do armazenamento,
  sem servidor; e o que muda no `DOMINIO.md` §2, no ADR-0006 (filas de comando) e no ADR-0020.
- **Lotes:** job em segundo plano do Hangfire (como o acompanhamento do Bulk, que já é job) ou fila; a recomendação
  inicial é o Hangfire, deixando a fila só no exemplo da exportação.
- **Transporte da fila do exemplo:** RabbitMQ (ADR-0006, já no AppHost) ou o transporte do Wolverine no próprio
  PostgreSQL, que dispensa um serviço a mais num template.
- **Hangfire:** servidor só no processo dele; o painel no Bff (Fase 4) só com o armazenamento; registro dos jobs
  recorrentes na subida; várias instâncias sem rodar o mesmo job duas vezes.
- **AppHost e status:** os três processos no Aspire, com `WaitFor` do banco e do RabbitMQ; se a `/rest` mostra se o
  `Workers` e o Hangfire estão de pé.
- **Testes de arquitetura:** a Api não referencia o `Workers` nem o Hangfire; o `Workers` não tem controller; os jobs só
  enviam comandos.

## Proposta: logs de erro no app (integração e aplicação)

Proposta para discutir no início da Fase 3. O app continua como ponto central de status, com os caminhos para o
Hangfire, o Swagger e o Grafana, e passa a mostrar os erros: quando algo dá errado, a falha fica registrada com
detalhes, para o analista não precisar abrir o Grafana ou o Hangfire, mas com os links para eles. O objetivo é ninguém
precisar entrar no servidor nem abrir os logs da Api ou do contêiner para saber se aconteceu algum erro: o problema
aparece no app, com o detalhe e a origem.

Cobre dois tipos de problema, que podem ficar juntos ou separados (a decidir junto com o usuário):

- **integração:** falhas ao falar com um sistema externo (Salesforce hoje, outros conectores amanhã);
- **aplicação:** qualquer erro do próprio hub (exceção não tratada na Api, no Jobs ou no Bff, mensagem que vai para a
  DLQ, job do Hangfire que falha, erro de configuração na subida).

Com isso, a tela de Sincronizações talvez não seja necessária; as de Exportações e Lotes ficam. O
acompanhamento dos jobs fica no painel do Hangfire.

**Pesquisa antes da Fase 3**, para escolher a melhor forma junto com o usuário, sempre com pacote não comercial e
sem dado pessoal:

- uma tabela ou duas (integração e aplicação), e o que cada uma guarda;
- como capturar sem `catch` espalhado: middleware e políticas de erro do Wolverine, `IExceptionHandler` do ASP.NET Core,
  filtro do Hangfire, `DelegatingHandler`, ou um provedor de `ILogger` que grava só `Error` e acima no banco;
- gravar pelo próprio hub ou reaproveitar o que a Fase 5 já traz (OpenTelemetry com Loki e Grafana, alertas) e mostrar
  no app só um resumo com o link;
- ferramentas de rastreio de erros auto-hospedadas e livres (por exemplo, compatíveis com o protocolo do Sentry) frente
  a uma tabela própria: custo de operar, agrupamento de erros repetidos, alertas;
- como agrupar o mesmo erro repetido (contagem e última ocorrência, em vez de mil linhas iguais);
- desempenho: gravação assíncrona, sem atrasar a requisição nem derrubar o processo se o banco do log falhar.
- padrões de projeto que deixem a captura limpa, num lugar só e fácil de testar, comparando:
  - **Decorator** nos ports dos conectores (`ICrm*Port` e os próximos), registrado pelo `Decorate` do Scrutor, que já
    está no projeto: envolve cada chamada ao conector e sabe a origem (conector, port e método) sem tocar no adapter;
  - **Chain of Responsibility** no pipeline do `HttpClient` (`DelegatingHandler`), para o que é HTTP (status, rota,
    duração, novas tentativas);
  - **Middleware/Pipeline** do Wolverine nos handlers e nas filas;
  - interceptadores e proxies dinâmicos (AOP), só para registrar por que ficariam de fora, se ficarem;
  - logging de alto desempenho do .NET (`LoggerMessage` gerado em compilação) para a parte que vai ao `ILogger`.

**Captura num ponto só, sem `catch` espalhado:**

| Onde a falha acontece | Quem registra |
|---|---|
| Handler de mediator ou de fila (inclusive a mensagem que vai para a DLQ) | Middleware do Wolverine |
| Chamada HTTP de saída de qualquer conector (hoje Salesforce e Keycloak) | Um `DelegatingHandler` comum, registrado no `HttpClient` de cada conector com o nome dele |
| Requisição que falha na Api | Tratamento central de exceções (o mesmo que monta o ProblemDetails) |
| Job do Hangfire | Filtro do Hangfire |
| Exceção não tratada no Bff ou erro na subida de um processo | Tratamento central de exceções do processo |

**Serve a qualquer conector.** Hoje só existe o Salesforce, mas a tabela, as categorias e a captura não citam nenhum
sistema: um conector novo grava no mesmo log só por registrar o `DelegatingHandler` comum e usar os handlers do
Wolverine, sem migration nem tela nova, e aparece no filtro "Sistema" assim que registrar a primeira falha. Um teste de
arquitetura confere que todo `HttpClient` de conector tem o handler do log.

**Campos de cada registro** (estruturados, para filtrar e agrupar):

| Grupo | Campos | Exemplo |
|---|---|---|
| Quando e gravidade | `Quando` (UTC), `Nivel` | `Erro`, `Aviso` |
| Origem | `Processo`, `Camada`, `Componente`, `Operacao` | `Jobs` · `Connectors.Salesforce` · `SalesforceContaAdapter` · `LerContasAlteradas` |
| Sistema externo | `Sistema` (nome do conector, texto livre, não uma lista fixa) | `Salesforce`, `Keycloak`, um conector futuro, nenhum |
| Assunto | `Objeto`, `Referencia` (execução, lote ou exportação) e `IdExterno` (id do registro no sistema de origem) | `Conta` · lote `0193a5d0-...` · `001...` |
| Falha | `Categoria`, `Codigo`, `Mensagem` (sem dado pessoal), `TipoExcecao` | `Indisponivel`, `RejeitadoPeloSistema`, `LimiteDeApi`, `Timeout`, `Validacao`, `Autenticacao`, `ErroInterno` |
| HTTP | `Metodo`, `Rota` (modelo, sem valores), `StatusHttp`, `DuracaoMs` | `PATCH` · `sobjects/Account/{id}` · `503` · `5012` |
| Mensageria | `Fila`, `MensagemId`, `Tentativa` e `TotalTentativas`, `FoiParaDlq` | `sincronizar-contas` · `3/3` · sim |
| Rastreio | `TraceId`, `JobHangfireId`, `VersaoAplicacao` | link para o Grafana e para o job no Hangfire |

**Tela de erros:** do mais recente ao mais antigo, com o tipo (integração ou aplicação) quando ficarem juntos, com filtros por período, nível, processo, camada,
componente, sistema, objeto, categoria e status HTTP, e o detalhe de cada registro com os links. Exemplo de leitura:
"Jobs › Connectors.Salesforce › SalesforceContaAdapter: 503 do Salesforce ao ler contas alteradas, 3ª tentativa,
foi para a DLQ".

**O que entra:** só o que deu problema, com as informações úteis para entender e resolver (origem, detalhe do erro,
rastreio); sucesso e aviso não entram (decidido pelo usuário).

**Limpeza:** um job do Hangfire, uma vez por dia, apaga os registros com mais de 90 dias, para a tabela não crescer
sem limite (prazo definido pelo usuário; configurável).

**A discutir:**

- o Hangfire mostra só o disparo: o `SincronizarCrmJob` só enfileira, a leitura roda na fila do Wolverine e o
  sincronismo manual nem passa pelo Hangfire, então o resultado de cada execução depende do log;
- o painel do Hangfire e o Grafana são só `hub.admin`; o papel da tela (o analista vê, mas os links são do admin);
- novas tentativas: uma linha por tentativa ou só a falha final;
- gravação fora da transação que falhou, senão o registro some junto com o rollback;
- detalhe sem corpo, SOQL, CSV ou JSON enviado, como nos logs;
- as entidades `ExecucaoSincronizacao`, `AtualizacaoEmLote` e `Exportacao` continuam sustentando a Api e as regras.

## Decisões em aberto

| Tema | Quando decidir |
|---|---|
| Migração para o WolverineFx 7.x (papel "só HTTP" na Api, gravação antecipada do outbox, `EnableRelayOfUserName`) | Quando a 7.x sair estável, com ADR |
| Campos das cópias locais (os das consultas na hora e os atualizáveis foram decididos na Fase 2) | Antes da Fase 3, com o negócio |
| Intervalo do sincronismo agendado (proposta: 15 min) e limite de registros por endpoint de lote (propostas: 2 mil em `atualizacoes-em-lote` e 10 mil em `atualizacoes-em-massa`) | Antes da Fase 3 |
| Contato excluído no Salesforce: apagar os dados pessoais ao marcar, ou remover a linha depois de um prazo (LGPD) | Antes da Fase 3 |
| Sincronização completa também agendada (por exemplo, semanal) ou só manual | Depois da Fase 3, olhando o custo de API |
| Tabelas do Wolverine e do Hangfire em produção: criadas na subida (exige permissão de DDL) ou por script aplicado pelo pipeline | Fase 5 |
| Org Salesforce de produção e quem administra o usuário de integração | Antes da Fase 5 |
| Como o Bff registra o armazenamento do Hangfire sem referenciar o `Infrastructure` (o Bff não referencia nenhum projeto de `src/`) | Fase 4, antes do painel |
| **Logs de erro no app** (integração e aplicação): pesquisa, forma final das tabelas, da captura e da tela ([proposta acima](#proposta-logs-de-erro-no-app-integração-e-aplicação)) e se a tela de Sincronizações deixa de existir | Início da Fase 3 |
| Plataforma de deploy (containers, Kubernetes, nuvem) | Fase 5 |
| RabbitMQ em produção: gerenciado (CloudAMQP, Amazon MQ), Kubernetes (Cluster Operator) ou VMs; cluster de 3 nós ou nó único | Fase 5, junto com o deploy |
| Grafana auto-hospedado ou Grafana Cloud | Fase 5 |
| Prazos de retenção | Fase 5 |
