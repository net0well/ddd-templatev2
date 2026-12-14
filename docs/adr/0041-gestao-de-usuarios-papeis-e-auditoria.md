# ADR-0041: Gestão de usuários, dois papéis e auditoria

- **Status:** Aceita
- **Data:** 2026-12-11

## Contexto

O hub tinha cinco papéis: quatro por assunto do CRM (`crm.leitura`, `crm.atualizacao`, `crm.sincronizacao` e
`crm.exportacao`, do [ADR-0015](0015-keycloak-oidc.md)) e o `hub.admin` da página de status
([ADR-0035](0035-pagina-de-status-e-acesso-administrativo.md)). Os papéis `crm.*` ainda não protegiam nenhuma rota, e
dar acesso a uma pessoa exigia o console do Keycloak.

O time quer gerenciar os usuários pelo próprio app, com a trilha de quem fez o quê, sem que o processo exposto ao
navegador guarde uma credencial capaz de criar administradores. Também quer uma divisão de acesso simples: quem só lê e
quem altera.

Até aqui, o Wolverine da Api só tinha a validação e a descoberta de handlers, sem persistência nem transação automática
([ADR-0007](0007-transacao-e-outbox-do-wolverine.md)). Sem elas, um registro de auditoria não seria gravado.

## Decisão

### Papéis e rotas

- **Dois papéis:**
  - `hub.analista`: ver o status, consultar os dados de integração, acompanhar as execuções e os lotes, e gerar e
    baixar exportações (com dados pessoais; cada exportação vai para a auditoria);
  - `hub.admin`: papel **composto**, que inclui o `hub.analista` (o token de quem o tem traz os dois em
    `realm_access.roles`), mais alterar dados, a tela do Swagger, o painel do Hangfire, os usuários e a auditoria.
- **Os papéis por assunto saem** do realm, da Api, do Bff, do app, dos testes e dos docs. Cada rota exige um papel só.
- **Papel de cada rota** (a tabela completa, com as rotas das Fases 2 a 4, fica no `SEGURANCA.md` §1):

  | Rota | Papel |
  |---|---|
  | Api `GET /api/v1/status` e tela `/rest` do app | `hub.analista` (antes, `hub.admin`) |
  | Api `/api/v1/usuarios` e `/api/v1/auditoria`; telas `/usuarios` e `/auditoria` do app | `hub.admin` |
  | Bff: tela `/swagger` e JSON `/swagger/{versao}/swagger.json`; `/hangfire` na Fase 4 | `hub.admin` |
  | Bff: repasse `/api/...` (policy `HubAnalistaApi`) | `hub.analista`; a Api decide o papel de cada rota, e o 403 dela volta sem mudança |
  | Fases 2 a 4 | consultas, acompanhamento de execuções e de lotes, e exportações com `hub.analista`; atualização imediata, envio de lotes e disparo de sincronismo com `hub.admin` |

- **Acesso negado com o papel:** o guard do app e o Bff mandam `papel=` à `/acesso-negado`, e o app escreve "O usuário
  {login} não tem o papel `{papel}`, necessário para acessar esta página.". Só `hub.admin` e `hub.analista` aparecem; outro
  valor vira o texto sem o papel, para a query não pôr texto arbitrário na tela.

### Caminho da gestão de usuários

- **App → Bff → Api → Keycloak:** as telas (áreas `usuarios` e `auditoria` do app) chamam a Api pelo repasse do Bff, e
  só a Api fala com a Admin API do Keycloak, com a conta de serviço do client confidencial
  `integrationhub-gestao-usuarios`:
  - papéis `manage-users` e `view-realm` do `realm-management`, o mínimo (o `view-realm` é o que deixa ler um papel e
    quem o tem), postos no token por um mapper `oidc-usermodel-client-role-mapper`;
  - escopo `kc-admin-api`, pedido no client credentials (`scope=kc-admin-api`), que põe no token a audiência da Admin
    API. O realm declara esse client scope, com o mapper `oidc-admin-api-audience-mapper`, porque o vínculo ao escopo
    que o Keycloak cria sozinho não resolve na importação do realm;
  - token em cache na memória da Api (`HybridCache`, sem cache distribuído, 4 min, abaixo dos 5 do access token); o 401
    da Admin API descarta o token e repete a chamada uma vez;
  - o adapter só mexe nos papéis `hub.admin` e `hub.analista`; do `realm-management`, só lê os papéis efetivos de cada
    usuário.
- **Projeto `IntegrationHub.Identity`:** o port `IUsuarioPort` fica na Application, e o adapter `KeycloakUsuarioAdapter`
  num projeto próprio, referenciado só pela Api, com a estrutura de um conector (Adapters, Authentication, Http, Options,
  ExternalModels, Mappers) e sem pacote de banco nem de web. Complementa o
  [ADR-0018](0018-conectores-um-projeto-por-sistema.md): conector é sistema de dados do negócio e aparece em
  `conectores` na `/rest`; o Keycloak é a infraestrutura de identidade e não aparece. O Jobs e o Bff não recebem a
  credencial.
- **Perfil:** Administrador (`hub.admin` direto, mesmo com o `hub.analista` junto), Analista (só `hub.analista`) ou Sem
  perfil. Trocar o perfil dá o papel novo antes de tirar o antigo: uma falha no meio deixa o usuário Administrador, nunca
  sem papel.
- **Sessões:** trocar o perfil, desativar e redefinir a senha encerram as sessões do usuário, como último passo e de
  melhor esforço (se só ele falhar, a mudança vale e chega à sessão na renovação seguinte); excluir encerra junto.
- **Travas:** ninguém tira o próprio acesso (perfil sem `hub.admin`, desativar, excluir), e ninguém tira, desativa ou
  exclui o último `hub.admin` ativo. As travas olham o Keycloak na hora de cada ação e respondem 422
  (`usuarios.proprio_acesso` e `usuarios.sem_administrador_ativo`). **Limite aceito:** duas ações de dois administradores
  ao mesmo tempo podem deixar o realm sem `hub.admin` ativo; o primeiro administrador da subida seguinte recria o acesso.
- **Administradores do Keycloak:** o hub não altera quem tem algum papel do client `realm-management`. Editar, trocar o
  perfil, desativar, reativar, redefinir a senha e excluir respondem 422 `usuarios.administrador_keycloak` ("Não é
  possível alterar um administrador do Keycloak pelo hub.") antes de qualquer escrita no Keycloak, e a tentativa vai
  para a auditoria como `Falha`. O detalhe no app mostra os dados sem ações, com o aviso de usar o console do Keycloak.
  Vale o papel efetivo: direto, por grupo ou por papel composto. O adapter lê os papéis diretos do realm (o perfil) em
  `GET users/{id}/role-mappings` e os efetivos do `realm-management` em
  `GET users/{id}/role-mappings/clients/{id-do-client}/composite`. A conta de serviço não ganhou permissão para isso:
  ela não lista os clients, então o id do `realm-management` sai dos papéis diretos dela (`clientMappings`). A conta é
  achada pelo username `service-account-integrationhub-gestao-usuarios`, e o id fica em cache por uma hora. Sem esse
  id, a leitura do usuário falha e a ação não passa. Sem a recusa, um `hub.admin` redefiniria a senha de um operador do
  Keycloak e entraria no console de administração com a conta dele, fora das travas e da auditoria.
- **Senha temporária:** gerada pelo hub (16 caracteres, gerador criptográfico), devolvida uma única vez ao administrador;
  o Keycloak obriga a troca no primeiro login. Nunca vai para log, auditoria, banco ou mensagem de erro, e os DTOs que a
  levam têm um `ToString()` sem ela.
- **E-mail como login:** o realm tem `registrationEmailAsUsername`: o usuário criado pelo hub entra com o e-mail, e
  trocar o e-mail troca o login. Os usuários de teste do realm do dev também entram pelo e-mail:
  `admin.teste@integrationhub.local` (`hub.admin`) e `consulta.teste@integrationhub.local` (`hub.analista`). Com um
  login curto, qualquer `PUT` no usuário o trocaria pelo e-mail.

### Primeiro administrador

Na subida da Api, um serviço em segundo plano espera a aplicação subir e confere se algum usuário ativo tem o
`hub.admin` direto. Havendo, nada muda. Sem nenhum, lê `Bootstrap:EmailAdministrador` e `Bootstrap:SenhaTemporaria`
(esta, só de segredo):

- e-mail novo: cria o usuário ativo, com o perfil Administrador e a senha temporária, com troca obrigatória;
- e-mail que já existe: devolve o perfil Administrador e reativa, sem trocar a senha;
- chave vazia: só um `Warning` com o nome da chave, nunca o valor.

O autor na auditoria é "Sistema (subida)". Com o Keycloak fora, quatro novas tentativas com espera crescente;
esgotadas, um `Warning`, e a Api segue no ar.

### Auditoria

- **Tabela única `registros_auditoria`**, no schema da aplicação, só de inserção: quando, ação, objeto, autor (`sub` e
  nome), alvo como estava antes da ação (id, nome e e-mail, para continuar legível depois da exclusão), resultado, campos
  alterados (só os nomes, nunca os valores), perfil dado e o `traceId` do trace.
- **Nomes no tamanho do Keycloak:** `autor_nome` e `alvo_nome` com até 511 caracteres (nome e sobrenome de até 255 cada
  no Keycloak, mais o espaço) e `alvo_email` com até 255, o máximo que o Keycloak aceita. Um nome longo, editado fora do
  hub, não deixa a ação sem registro.
- **Gravação só pelo `RegistrarAuditoriaRequest`, com transação própria**, chamado pelo handler `[NonTransactional]` da
  ação: `Sucesso` depois da ação; `Falha` no `catch`, que grava o registro e relança a mesma exceção, sem decidir fluxo.
- **O que vira registro:** a ação que passou da validação e da autorização, com sucesso ou com falha: também as recusas
  404, 409, 422 e 503 (e o 500), inclusive com o Keycloak fora. O 400 da validação, o 401 e o 403 não viram registro. A
  ação sem mudança (já desativado, mesmo perfil, mesma edição) responde 204 sem alterar nada no Keycloak e sem registro.
- **Perfil dado:** `Criar` e `TrocarPerfil` gravam o perfil, que responde "quem deu esse acesso?".
- **Tela:** "Administração › Auditoria" no app, só `hub.admin`, com os últimos 7 dias por padrão e 50 registros por
  página.
- **Dados pessoais fora do log:** os `Request` e os DTOs que levam nome, e-mail ou senha têm um `ToString()` sem esses
  dados, porque o Wolverine escreve a mensagem no log de erro.
- **Fases 2 a 4:** a atualização imediata, os lotes, o sincronismo manual e as exportações gravam as próprias ações no
  mesmo padrão. A retenção fica para a Fase 5.

### Wolverine, erros e respostas

- **Persistência e transação do Wolverine entram agora:** `PersistMessagesWithPostgresql` no schema `wolverine`,
  `UseEntityFrameworkCoreTransactions`, `AutoApplyTransactions` e `Solo` no `Development`, sem o RabbitMQ, que entra na
  Fase 3. O `AddDbContext` continua simples, com `optionsLifetime: ServiceLifetime.Singleton`. Complementa o ADR-0007: a
  transação automática passa a valer antes das filas.
- **A Api depende do PostgreSQL para subir:** o Wolverine cria o schema `wolverine` e registra o nó na subida. Se o banco
  cair depois, a Api segue no ar, e o health check e a `/rest` mostram o erro.
- **Falha de sistema externo com texto próprio:** a `ServiceUnavailableException`, com código e mensagem, vira 503 com o
  código `<assunto>.<sistema>_indisponivel` e o texto do sistema, traduzida por um `DelegatingHandler` no projeto do
  sistema.
  No Keycloak, o `KeycloakIndisponivelHandler` traduz o erro de servidor, a conexão recusada e a demora em
  `usuarios.keycloak_indisponivel`. Substitui o 503 genérico com o texto do CRM; o conector do Salesforce faz o mesmo na
  Fase 2. A credencial recusada pelo Keycloak é erro de configuração: 500 e `Error` no log.
- **Respostas sem cache:** os controllers de usuários e de auditoria respondem com `no-store` no `Cache-Control`, por
  causa dos dados pessoais e da senha temporária.
- **`Location` relativo:** o 201 da criação devolve `Location: /api/v1/usuarios/{id}`, sem o esquema, o host e a porta
  internos da Api, que o repasse do Bff não reescreve.
- **Só GUID no id:** as rotas de usuários com id usam `{id:guid}`. Um id que não é GUID responde 404 sem chegar ao
  handler, então não vira log de erro com o valor recebido (que poderia forjar linhas no log de texto). O validator
  continua conferindo o formato do id, como defesa.
- **Regras de arquitetura com o primeiro código que protegem:** as regras planejadas para as Fases 2 e 3 que já têm alvo
  (handler com port leva `[NonTransactional]`, adapters e queries com `IInjectScoped`, `TransferObjects` como records
  `Dto`, `ExternalModels` só no próprio projeto, chamadas ao bus) passam a valer agora.

### O que a implementação ajustou

- **Trocar o perfil faz 7 a 8 chamadas** à Admin API, não 6 a 7: ler o usuário e os papéis dele, os administradores
  ativos (quando o perfil novo tira o `hub.admin`), os dois papéis, dar o novo, tirar o antigo e encerrar as sessões.
- **Erro de servidor no pedido do token vira 503**, como na Admin API: o token é pedido dentro do
  `KeycloakIndisponivelHandler`. Outra recusa do token continua 500.
- **O cliente do token (`keycloak-token`) tem a mesma resiliência** da Admin API: 5 s por tentativa e 10 s no total. Por
  ser `POST`, não repete.

## Consequências

**Positivas:**
- a credencial que gerencia usuários fica só na Api, longe do processo exposto ao navegador e do Jobs;
- as travas e a auditoria ficam na Application, testadas com o WireMock no lugar do Keycloak;
- a trilha de quem fez o quê inclui as recusas, também com o Keycloak fora;
- dois papéis simples de explicar, e o composto evita dar os dois a cada administrador;
- o padrão de auditoria e o 503 por sistema servem às Fases 2 a 4.

**Negativas e riscos:**
- o `manage-users` cria usuários e dá o `hub.admin`: quem tiver o segredo da conta de serviço vira administrador, e
  ainda dá papéis de administração do Keycloak que continuam depois da troca do segredo (`SEGURANCA.md` §8). O segredo
  fica no cofre e é trocado periodicamente;
- um administrador do Keycloak que estiver no realm do hub só é alterado pelo console do Keycloak;
- ler um usuário custa uma chamada a mais à Admin API (os papéis efetivos do `realm-management`);
- o `view-realm` lê a configuração do realm, além dos papéis;
- a auditoria guarda dado pessoal (nome e e-mail do autor e do alvo) sem prazo até a Fase 5; só o `hub.admin` a lê;
- com o banco fora logo depois do sucesso no Keycloak, a ação acontece sem registro; o 500 registra um `Error` com a ação
  e o id do alvo;
- a lista de usuários ordena por nome e pagina na memória, até `Identidade:Keycloak:MaximoUsuarios` (padrão 1.000); acima
  disso, um `Warning`, e a ordem vale só para os primeiros que o Keycloak devolve. A busca, feita no Keycloak, acha
  qualquer usuário;
- a Api não sobe sem o PostgreSQL;
- o token do usuário guarda o papel até a renovação no Bff (até 5 min): quem perde o papel, ou é desativado, ainda o
  usa nesse intervalo;
- a audiência da Admin API depende do endereço do Keycloak: a Api pede o token e chama a Admin API pelo mesmo
  `Identidade:Keycloak:UrlBase`;
- o Wolverine não monta o código de um handler que depende de `HttpClient` tipado: a Api registra
  `AlwaysUseServiceLocationFor<IUsuarioPort>()`;
- o realm do dev mudou (papéis, client de serviço, e-mail como login): o volume local do Keycloak precisa ser recriado.

## Alternativas consideradas

- App → Bff → Keycloak, com a auditoria pela Api: o Bff ganharia regra de negócio e a credencial poderosa, e a ação
  aconteceria sem registro se a Api caísse.
- Usar o token do próprio administrador na Admin API: dispensa a conta de serviço, mas cada `hub.admin` viraria
  administrador de usuários do realm e contornaria as travas pelo console do Keycloak.
- Adapter num conector (`IntegrationHub.Connectors.Keycloak`): o Keycloak apareceria em `conectores` na `/rest`, e o
  ADR-0018 trata de sistemas de dados do negócio.
- Adapter numa pasta do `Infrastructure`: o Jobs também carrega o `Infrastructure` e receberia a credencial (ou não
  subiria no `Development`, pela validação do contêiner sem o `HttpClient` e as options).
- Manter os papéis por assunto, com o `hub.admin` à parte: cinco papéis a dar a cada pessoa, para uma divisão que, na
  prática, é "quem lê" e "quem altera".
