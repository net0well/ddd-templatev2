# Segurança

Sem gateway: autenticação, autorização, rate limit e CORS ficam na Api ([ADR-0015](adr/0015-keycloak-oidc.md),
[ADR-0016](adr/0016-sem-gateway.md)). O front-end é o app Angular, servido pelo Bff, que tem login próprio pelo
Keycloak e chama a Api com o token do usuário ([seção 9](#9-projeto-bff),
[ADR-0040](adr/0040-front-end-angular-com-bff.md)).

## 1. Keycloak

| Item | Valor no dev |
|---|---|
| Realm | `integrationhub`, importado de `src/IntegrationHub.AppHost/Realms/integrationhub-realm.json`, com o nome exibido "IntegrationHub" e o login em pt-BR (tela padrão do Keycloak). O e-mail é o login (`registrationEmailAsUsername`): o usuário criado pelo hub entra com o e-mail, e trocar o e-mail troca o login; e-mail repetido é recusado |
| Clients | `integrationhub-web` (o do Bff: confidencial, PKCE S256, sem Direct Access Grants, redirect e post-logout só para `https://localhost:7110`) · `integrationhub-api` (audience) · `integrationhub-gestao-usuarios` (conta de serviço da Api, abaixo) · `integrationhub-dev` (só dev, Direct Access Grants) |
| Secret do `integrationhub-web` | Parâmetro secreto `keycloak-segredo-client-web` do AppHost (User Secrets), que chega ao Keycloak pela variável `SEGREDO_CLIENT_WEB` (usada no realm como `${SEGREDO_CLIENT_WEB}`) e ao Bff como `Autenticacao:ClientSecret`; nunca no arquivo do realm nem no `appsettings*.json` |
| Conta de serviço da gestão de usuários | Client confidencial `integrationhub-gestao-usuarios`, só com client credentials (sem login de pessoa, sem Direct Access Grants), com os papéis `manage-users` e `view-realm` do `realm-management` (o mínimo para listar, criar, alterar e excluir usuários e ler quem tem cada papel), postos no token por um mapper de papéis de client, e o escopo opcional `kc-admin-api`, que a Api pede (`scope=kc-admin-api`) para o token levar a audiência da Admin API. O secret vem do parâmetro secreto `keycloak-segredo-client-gestao-usuarios` do AppHost, chega ao Keycloak pela variável `SEGREDO_CLIENT_GESTAO_USUARIOS` e à Api como `Identidade:Keycloak:ClientSecret`. Só a Api tem esse secret: o Jobs e o Bff não referenciam o projeto `IntegrationHub.Identity` ([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)) |
| Usuários de teste | `consulta.teste@integrationhub.local` (`hub.analista`) e `admin.teste@integrationhub.local` (`hub.admin`), que entram com o e-mail, com nome e sobrenome fictícios, só no realm do dev (nunca em produção). A senha vem do parâmetro secreto `keycloak-senha-usuarios-teste` do AppHost (User Secrets), chega ao Keycloak pela variável `SENHA_USUARIOS_TESTE` e é usada no realm como `${SENHA_USUARIOS_TESTE}`; nenhuma senha fica no arquivo versionado |
| Audience | *Client scope* `integrationhub-api-audience` com Audience Mapper incluindo `integrationhub-api` no token |
| Client scopes do realm | `basic` (`sub`), `roles` (`realm_access.roles`, no access token e no id token, que é de onde o Bff lê os papéis), `profile` (`preferred_username` e o nome completo na claim `name`, pelo mapper `oidc-full-name-mapper`: é o nome do autor na auditoria), o de audiência e o `kc-admin-api` (audiência da Admin API, pelo mapper `oidc-admin-api-audience-mapper`, só no client de serviço). Declarar `clientScopes` no arquivo do realm faz o Keycloak não criar os escopos padrão, por isso os usados estão no arquivo |

**Papéis e rotas.** São dois papéis ([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)). O `hub.admin` é
composto e inclui o `hub.analista`: o token de quem tem o `hub.admin` traz os dois em `realm_access.roles`, então cada
rota exige um papel só. A tabela diz o que cada papel permite e em quais rotas, as de hoje e as planejadas para as Fases
3 e 4 ([PADROES-API.md](PADROES-API.md#endpoints-da-v1)); as rotas que não pedem papel estão logo abaixo.

| Papel | Permite | Rotas |
|---|---|---|
| `hub.analista` | Ver o status da aplicação e das dependências; consultar os dados de integração (contas, contatos, oportunidades, leads, casos e produtos, inclusive dados pessoais de contatos e leads); acompanhar as execuções de sincronismo e os lotes; gerar e baixar exportações em CSV (cópia em massa de dados, inclusive pessoais; cada exportação vai para a auditoria). Não altera nada | Hoje: Api `GET /api/v1/status` e as consultas direto do Salesforce, `GET /api/v1/leads`, `GET /api/v1/leads/{idCrm}`, `GET /api/v1/casos`, `GET /api/v1/casos/{idCrm}`, `GET /api/v1/produtos`, `GET /api/v1/produtos/{idCrm}` e `GET /api/v1/produtos/{idCrm}/precos`; app `/rest`; no Bff, o repasse `/api/...` (policy `HubAnalistaApi`: a Api decide o papel de cada rota, e o 403 dela volta sem mudança). Fase 3: `GET /api/v1/contas`, `contatos` e `oportunidades` e `GET /api/v1/sincronizacoes`. Fase 4: `GET /api/v1/atualizacoes-em-lote`, `POST /api/v1/<objeto>/exportacoes` e `GET /api/v1/exportacoes` (com o download) |
| `hub.admin` | Tudo o que o `hub.analista` permite (o papel inclui o `hub.analista`), mais: alterar dados no Salesforce (atualização imediata e lotes), disparar sincronismos, a tela do Swagger do Bff (em `Development` e `Production`), o painel do Hangfire, gerenciar os usuários e ler a auditoria | Hoje: Api `PATCH /api/v1/contas/{idCrm}`, `PATCH /api/v1/contatos/{idCrm}` e `PATCH /api/v1/oportunidades/{idCrm}` (a atualização imediata), `/api/v1/usuarios` (todas as rotas) e `/api/v1/auditoria` e, em `Production`, o JSON do Swagger; Bff `/swagger` (policy `HubAdmin`) e `/swagger/{versao}/swagger.json` (policy `HubAdminApi`); app `/usuarios`, `/usuarios/{id}` e `/auditoria`. Fase 3: `POST /api/v1/<objeto>/sincronizacoes`. Fase 4: `POST /api/v1/<objeto>/atualizacoes-em-lote` e `/atualizacoes-em-massa`; Bff `/hangfire` |

Nas telas do app, o guard mostra a quem não tem o papel a página "Acesso negado" com o papel exigido
(`/acesso-negado?papel=hub.admin`), sem abrir a página nem chamar a Api. O menu mostra "Usuários", "Auditoria", o
Swagger e os links de observabilidade desabilitados, sem endereço no HTML, para quem não tem o `hub.admin`.

**Rotas sem papel:**
- só com sessão (qualquer usuário autenticado), no Bff, cada uma com a própria regra de acesso:
  - as rotas do app (`/rest`, `/acesso-negado`, `/nao-encontrada` e qualquer caminho que o Bff não atende, inclusive
    com ponto no último trecho, como `/usuarios/joao.silva`): todas recebem o `index.html`, e o app escolhe a tela; sem
    sessão, vão ao login do Keycloak e voltam ao caminho pedido, se ele for um endereço do próprio Bff;
  - os arquivos do build do app: sem sessão, vão ao login (`FallbackPolicy`); o que não existe dá 404;
  - `GET /bff/sessao` (policy `SessaoApi`): sem sessão, 401 sem redirecionar; a URL dos links de observabilidade só vai
    para quem tem `hub.admin`;
  - `/bff` e qualquer `/bff/...` que não existe, em qualquer método (policy `SessaoApi`): 404 com sessão e 401 sem ela,
    sem redirecionar e sem entregar o app;
- anônimas: na Api, `/alive`, `/health` e o Swagger (tela e JSON) do `Development`; no Bff:
  - `/alive`, `/` (redireciona para a `/rest`) e `/authentication/login` (só aceita `returnUrl` do próprio Bff);
  - `/erro`, a página de erro do servidor, em qualquer método, para aparecer mesmo quando o app não carrega;
  - `POST /authentication/logout`: com sessão, exige o token antiforgery dela (sem ele, 400 sem encerrar a sessão); sem
    sessão, leva ao end_session do Keycloak;
  - os retornos do OIDC (`/signin-oidc`, `/signout-callback-oidc` e `/signout-oidc`), tratados pelo próprio handler do
    OIDC.

**Rota nova ou alterada** (Api, Bff ou tela do app): declara a policy do papel que exige (nunca só a `FallbackPolicy`),
ganha a linha nesta tabela e tem teste de 401 e 403
([checklist](GUIA-DE-IMPLEMENTACAO.md#12-checklist-de-revisão)). Papel novo entra no realm do dev e tem de ser
atribuível pela gestão de usuários do app.

**Gestão de usuários** ([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)):
- **Caminho:** o app chama a Api pelo repasse do Bff; só a Api fala com a Admin API do Keycloak, com o token da conta de
  serviço em cache na memória (4 min, sem cache distribuído). O adapter só lê e mexe nos papéis `hub.admin` e
  `hub.analista`.
- **Antes do Keycloak:** a policy `HubAdmin` recusa o analista com 403 sem chamar o Keycloak e sem registro na auditoria.
- **Travas:** ninguém tira o próprio acesso (perfil sem `hub.admin`, desativar, excluir), e ninguém tira, desativa ou
  exclui o último `hub.admin` ativo (422). As travas olham o Keycloak na hora de cada ação.
  **Limite aceito:** duas ações de dois administradores ao mesmo tempo podem deixar o realm sem `hub.admin` ativo; o
  primeiro administrador da subida seguinte recria o acesso.
- **Administradores do Keycloak:** o hub não altera quem tem algum papel efetivo do client `realm-management`: direto,
  por grupo ou por papel composto. As ações sobre ele respondem 422 `usuarios.administrador_keycloak` antes de qualquer
  escrita no Keycloak e gravam a tentativa como `Falha` na auditoria; o detalhe no app mostra o usuário sem ações, com o
  aviso de usar o console do Keycloak. O adapter lê os papéis efetivos em
  `GET users/{id}/role-mappings/clients/{id-do-client}/composite`, sem permissão nova: a conta de serviço não lista os
  clients, então o id do `realm-management` sai dos papéis diretos dela (guardado em cache por uma hora). Se esse id não
  for achado, a leitura do usuário falha (500, com `Falha` na auditoria) e nenhuma ação passa como se o alvo não
  administrasse o Keycloak. Quem administra o Keycloak fica no realm `master`, não no `integrationhub`.
- **Senha temporária:** 16 caracteres de um gerador criptográfico, com troca obrigatória no primeiro login, devolvida uma
  única vez no corpo do 201 (criar) ou do 200 (redefinir). Nunca vai para log, auditoria, banco nem mensagem de erro.
- **Sessões:** trocar o perfil, desativar e redefinir a senha encerram as sessões do usuário no Keycloak; o token que o
  Bff guarda vale até a renovação seguinte (até 5 min), quando a recusa do Keycloak encerra a sessão ou os papéis novos
  chegam.
- **Respostas sem cache:** usuários e auditoria respondem com `Cache-Control: no-store,no-cache` e `Pragma: no-cache`
  (atributo `ResponseCache` com `NoStore` nos dois controllers). O repasse do Bff mantém os cabeçalhos e não registra o
  corpo.
- **Credencial recusada:** o 401 no pedido do token, o 401 da Admin API que se repete com um token novo e o 403 da Admin
  API são erro de configuração: 500 e `Error` no log, sem o corpo da resposta do Keycloak. O Keycloak fora (erro de
  servidor, conexão recusada, demora) dá 503 `usuarios.keycloak_indisponivel`.

**Primeiro administrador:** na subida, se nenhum usuário ativo do realm tiver o `hub.admin` direto, a Api cria um
usuário (ou devolve o perfil e reativa o que já existe, sem trocar a senha) com `Bootstrap:EmailAdministrador` e a senha
temporária de `Bootstrap:SenhaTemporaria`, que vem só do cofre de segredos. O Keycloak obriga a troca no primeiro login.
Com a configuração vazia, só um `Warning` com o nome da chave, nunca o valor. Em produção, nunca os usuários de teste.

## 2. Validação do token e autorização

```csharp
services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = configuracao["Autenticacao:Authority"];
        options.Audience = configuracao["Autenticacao:Audience"];
        options.RequireHttpsMetadata = !ambiente.IsDevelopment();
        options.IncludeErrorDetails = ambiente.IsDevelopment();
        options.MapInboundClaims = false;
        options.TokenValidationParameters.NameClaimType = "preferred_username";
        options.TokenValidationParameters.RoleClaimType = "role";
    });
```

- **Motivo da recusa só no dev:** fora do `Development`, o 401 responde `WWW-Authenticate: Bearer`, sem dizer por que o
  token foi recusado (vencido, assinatura, audiência).
- **Papéis:** o `KeycloakRolesClaimsTransformation` (marcado com `IInjectTransient`) transforma `realm_access.roles` em
  claims `role`.
- **Policies:** as constantes ficam em `Api/Authorization/Politicas.cs`: `Politicas.HubAnalista` (`hub.analista`) e
  `Politicas.HubAdmin` (`hub.admin`). Cada policy exige o papel de mesmo nome (`RequireRole`), e toda action declara a
  sua. Como o `hub.admin` inclui o `hub.analista`, a policy `hub.analista` aceita os dois.
- **401 e 403 com código:** o `AutorizacaoProblemDetails` (`IAuthorizationMiddlewareResultHandler`) responde token
  ausente ou inválido com 401 `comum.nao_autenticado` e papel faltando com 403 `comum.acesso_negado`, em ProblemDetails.
- **Rotas novas nascem protegidas:** a `FallbackPolicy` exige usuário autenticado. As únicas rotas anônimas são:
  - `/alive` e `/health`, mapeadas com `AllowAnonymous()` e sem detalhes das dependências no corpo. O `/health` abre
    conexão com o RabbitMQ, chama o Keycloak e consulta o banco a cada chamada, e fica fora do rate limit: em produção,
    o ingress libera o `/health` só para a rede interna (sondas da plataforma); o `/alive`, que não toca nas
    dependências, pode ficar público;
  - o Swagger (tela e JSON), **só no `Development`**; em `Production`, a Api não tem a tela e o JSON exige o papel
    `hub.admin` (policy `HubAdmin`).
- **Configuração:** `Autenticacao:Authority` (URL do realm) e `Autenticacao:Audience` (`integrationhub-api`). No dev, o
  AppHost passa as duas para a Api.
- **Quem fez:** a auditoria guarda o `sub` e o nome de quem fez cada ação ([seção 6](#6-dados-pessoais-lgpd-e-gdpr)); o
  controller monta o autor a partir do token (claim `name`, ou o `preferred_username` quando ela falta).

## 3. Rate limit e CORS

| Política | Onde | Partição | Padrão (`appsettings.json`) |
|---|---|---|---|
| `por-usuario` | Todas as rotas (limitador global) | Claim `sub`; sem usuário, IP | Token bucket: 100, repõe 50 a cada 10 s |
| `salesforce` | Só as 10 rotas que chamam o Salesforce (as consultas de leads, casos, produtos e preços e o `PATCH` de contas, contatos e oportunidades), pelo atributo `[EnableRateLimiting(RateLimitPolicies.Salesforce)]` nos controllers | Claim `sub`; sem usuário, IP | Janela fixa: 30 por minuto, somadas as 10 rotas, sem fila |

- **Cota do Salesforce:** as rotas que chamam o Salesforce têm a política `salesforce`, por usuário, porque gastam a cota
  diária de chamadas, que é da empresa inteira: um cliente com defeito em laço gasta no máximo 30 chamadas por minuto.
  As rotas de status, de usuários e de auditoria não gastam essa cota e ficam só com a `por-usuario`. O limitador global
  roda antes da política, e o 400 da validação também conta na `salesforce`, porque o limitador roda antes do handler
  ([ADR-0042](adr/0042-conector-salesforce-sincrono.md)).
- **Rate limit:**
  - limites em `Seguranca:RateLimit:PorUsuario` (`Limite`, `Reposicao`, `PeriodoReposicao`) e em
    `Seguranca:RateLimit:Salesforce:Limite` e `Seguranca:RateLimit:Salesforce:Janela` (30 e `00:01:00` no
    `appsettings.json`); nomes das políticas em `Api/Authorization/RateLimitPolicies.cs`;
  - requisição recusada recebe 429 com ProblemDetails e `Retry-After`. O ASP.NET Core responde 503 por padrão, então
    `RejectionStatusCode = StatusCodes.Status429TooManyRequests` é obrigatório;
  - a partição é sempre pelo `sub` do token validado, nunca por um valor que o cliente escolhe;
  - os contadores ficam na memória de cada réplica: com 3 réplicas da Api, o limite real é até 3 vezes maior;
  - o limitador roda depois da autorização: requisição sem token válido recebe 401 antes de contar no limite.
- **CORS:** origens em `Seguranca:Cors:Origens`; nunca `AllowAnyOrigin`.
- **Ordem do pipeline:** `UseForwardedHeaders` → `UseExceptionHandler` → `UseStatusCodePages` → `UseCors` →
  `UseAuthentication` → `UseAuthorization` → `UseRateLimiter` → controllers.
- **Proxy na frente:** o `UseForwardedHeaders` só confia nas redes de `Seguranca:ProxyConfiavel:Redes` (CIDR) e lê
  `X-Forwarded-For` e `X-Forwarded-Proto`. No .NET 10, a rede vai em `KnownIPNetworks` (o antigo `KnownNetworks` está
  obsoleto).
  - **Sem rede configurada, os cabeçalhos são ignorados:** com as listas de proxies e de redes vazias, o middleware
    confiaria em qualquer origem, então a Api desliga a leitura (`ForwardedHeaders.None`).

## 4. Acesso ao Salesforce

| Item | Como |
|---|---|
| App | **External Client App** só para o hub, com OAuth, escopo `api` e fluxo **client credentials**. Desde o Spring '26, criar Connected Apps novas é restrito |
| Usuário de execução (o "integration user" do app) | **Usuário de integração** dedicado: licença *Salesforce Integration* e perfil *Minimum Access - API Only Integrations*, com as permissões dadas por *Permission Set*. Nunca um usuário pessoal. A Developer Edition traz uma licença Salesforce Integration |
| Permissões do usuário de integração | `API Enabled`, que vem do perfil *Minimum Access - API Only Integrations* (a licença *Salesforce API Integration* do Permission Set não aceita essa permissão); leitura em `Account`, `Contact`, `Opportunity`, `Lead`, `Case`, `Product2` e `Pricebook2` (`PricebookEntry` segue as permissões de `Product2` e `Pricebook2`); edição em `Account`, `Contact` e `Opportunity`, **só nos campos** que o hub atualiza |
| Permissão por campo | Leitura nos campos lidos, inclusive `Case.Subject`, `Priority`, `Origin`, `AccountId` e `ClosedDate` (sem `Description`, que o hub não lê) e `Product2.ProductCode` e `Family`, e edição só em `Account.Phone`, `Website` e `Industry`, `Contact.Email`, `Phone` e `Title` e `Opportunity.Amount`. Campos obrigatórios (`Name`, `StageName`, `CloseDate`, `Company`, `Status`) não têm permissão por campo e seguem a do objeto; o endereço é liberado por `Account.BillingAddress`. Sem a leitura de um campo, a consulta dele responde 500 (`INVALID_FIELD` no log) |
| Proibido | `Modify All Data`, `View All Data`, `Bulk API Hard Delete` e permissão de exclusão |
| Credenciais | `ClientId` e `ClientSecret` em segredo ([seção 8](#8-segredos)); troca periódica do secret |
| Token | Só em memória, em cada processo ([CONECTORES.md](CONECTORES.md#2-autenticação-e-cache-do-token)) |
| Restrição de rede (produção) | Política do app restringindo os IPs de saída do hub, quando a plataforma de deploy tiver IP fixo |

- **O hub enxerga o que o usuário de integração enxerga.** O controle de quem vê cada dado no hub é pelos papéis do
  Keycloak, não pelo Salesforce.
- **SOQL montado como texto:** campos, filtros e ordem fixos no código, valores sempre escapados pelo `SoqlHelper` e
  `LIMIT`/`OFFSET` de inteiros calculados pelo hub, para que filtro da API nunca vire SOQL arbitrário
  ([CONECTORES.md](CONECTORES.md#5-consultas-na-hora-soql)).
- **Credenciais só na Api:** o Jobs não registra o conector até a Fase 3 e não recebe o `ClientId` nem o `ClientSecret`.

## 5. Painel do Hangfire

- **Onde:** `/hangfire`, no Bff (`IntegrationHub.Bff`), na Fase 4
  ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md), [ADR-0040](adr/0040-front-end-angular-com-bff.md)).
  A Api não serve o painel; até lá, o item "Hangfire" do menu do app fica como "em breve".
- **Acesso:** login OIDC pelo Keycloak e papel `hub.admin`. Sem senha própria do painel.
- **Banco:** o Bff só lê e opera o armazenamento do Hangfire (sem servidor de jobs), com um usuário de banco restrito ao
  schema `hangfire`.
- **Proteções:** só por HTTPS fora do dev; a connection string não aparece no painel.
- **Restrição de acesso:** em produção, recomenda-se também restringir o caminho `/hangfire` à rede interna no load
  balancer ou ingress.

## 6. Dados pessoais (LGPD e GDPR)

O hub **guarda** dados pessoais: a auditoria guarda o nome e o e-mail de quem fez e de quem foi alterado e, a partir da
Fase 3, a cópia local de contatos terá nome, e-mail e telefone. Os usuários (nome, sobrenome e e-mail) ficam no Keycloak;
a gestão de usuários só os lê e altera. Leads e casos passam pelo hub, mas não são gravados.

| Onde | Cuidado |
|---|---|
| Auditoria (`registros_auditoria`) | Guarda o `sub` e o nome do autor e o id, o nome e o e-mail do alvo como estavam na hora da ação, para a trilha continuar legível depois de uma edição ou exclusão. Da edição, só os nomes dos campos alterados, nunca os valores; nunca a senha. Na atualização imediata e nas consultas ao Salesforce, o alvo é só o `idCrm`, sem nome nem e-mail: a atualização guarda os nomes dos campos enviados, e a consulta (ação `Consultar`) não guarda filtros, SOQL, paginação nem os valores lidos. Leitura só com `hub.admin` (`GET /api/v1/auditoria`, sem cache). Só de inserção: nada altera um registro. Prazo de retenção definido na Fase 5 |
| Leads e casos (consulta na hora) | Lidos com `hub.analista` e nunca gravados, a não ser o registro da consulta na auditoria; as respostas saem com `Cache-Control: no-store,no-cache`. A descrição do caso não é lida. O filtro `nome` e os campos não vão para o log de nível `Information` ou acima, e o `ListarLeadsRequest`, o `LeadDto` e o `CasoDto` têm um `ToString()` sem eles |
| Usuários do Keycloak | Lidos e mostrados só para `hub.admin`, com as respostas sem cache. A senha temporária só existe no corpo da resposta que a cria e no diálogo do app, que não a guarda |
| Cópia local (`contatos`, e `contas` quando a conta é pessoa física; Fase 3) | Acesso só pela API com `hub.analista`; banco com acesso restrito e criptografia em repouso na produção |
| Contato excluído no Salesforce | Fica marcado (`ExcluidoNoCrm`). **Em aberto:** apagar os dados pessoais na hora de marcar, ou remover a linha depois de um prazo ([ROADMAP.md](ROADMAP.md#decisões-em-aberto)) |
| CSV do lote (`AtualizacaoEmLote.Conteudo`) | Apagado assim que o lote é enviado ou falha |
| Falhas do lote | Guardam só `IdCrm` e a mensagem de erro do Salesforce, sem as colunas enviadas |
| Exportações (Fase 4) | Exigem o papel `hub.analista`, e cada uma vai para a auditoria; só quem pediu baixa o arquivo (outro usuário recebe 404); o arquivo é apagado em 24 h; os filtros usados e o `sub` de quem pediu ficam registrados, e cada exportação gerada é registrada no log com o ID do usuário |
| Logs | Nada de dado pessoal em nível `Information` ou acima; só IDs, totais e status. O SOQL e o CSV nunca vão para o log. A gestão de usuários registra só o id do usuário e o status HTTP, nunca nome, e-mail, termo de busca, corpo ou senha. Os `Request` e DTOs que levam nome, e-mail ou senha têm um `ToString()` sem eles, porque o Wolverine escreve a mensagem no log de erro. O texto que vem da rota ou da query (`idCrm`, `contaIdCrm`, `status` e o `nome` dos produtos) entra nesse `ToString()` com o retorno de carro e a quebra de linha escritos como `\r` e `\n` (`LogHelper.UmaLinha`): um valor com quebra não forja uma linha nova no log de texto |
| Traces | A instrumentação HTTP mascara a query string (onde vão o SOQL e, na Admin API do Keycloak, o termo de busca e o e-mail); o hub nunca desliga essa máscara. Só no dev local o Aspire a desliga nos projetos que sobe, e o painel dele mostra a URL inteira; o deploy não leva essas variáveis ([OBSERVABILIDADE.md](OBSERVABILIDADE.md#2-o-que-é-instrumentado)) |
| Mensagens nas filas | Levam só IDs (`ExecucaoId`, `AtualizacaoEmLoteId`) |
| DLQ e histórico do Hangfire | Prazo de retenção definido e acesso restrito |

## 7. Transporte

- **HTTPS:** obrigatório fora do dev. O TLS termina no load balancer ou ingress.
- **Cabeçalhos de segurança:** `X-Content-Type-Options: nosniff`, `Referrer-Policy` e HSTS fora do dev (entram no
  endurecimento de produção, na Fase 5).
- **Host:** o `appsettings.json` versionado deixa `AllowedHosts` em `*`; em produção, a configuração do ambiente define
  o domínio real da Api e do Bff.
- **Conexões internas:** RabbitMQ e PostgreSQL com usuário próprio da aplicação e TLS em produção.
- **Salesforce:** sempre HTTPS, pelo domínio próprio da org (`https://<meu-dominio>.my.salesforce.com`).

## 8. Segredos

| Ambiente | Onde |
|---|---|
| Desenvolvimento | User Secrets e parâmetros do Aspire |
| Demais ambientes | Cofre de segredos da plataforma, lido como provedor de configuração |

Connection strings, `Conectores:Salesforce:ClientId`, `Conectores:Salesforce:ClientSecret`, o secret do client do Bff
(`Autenticacao:ClientSecret`), o secret da conta de serviço da gestão de usuários (`Identidade:Keycloak:ClientSecret`,
só na Api) e a senha do primeiro administrador (`Bootstrap:SenhaTemporaria`, só na Api) **nunca** vão para
`appsettings*.json`, para o banco ou para o log; o `SegredosTests` confere os `appsettings*.json` e os parâmetros secretos
do AppHost. No dev, o secret do Bff é o parâmetro `keycloak-segredo-client-web` e o da conta de serviço, o
`keycloak-segredo-client-gestao-usuarios` ([seção 1](#1-keycloak)); o `Bootstrap:*` só entra nos User Secrets da Api para
testar o primeiro administrador. O `Bootstrap:EmailAdministrador` é dado pessoal e vem da configuração do ambiente, não
do arquivo versionado. O app Angular não tem segredo.

**Troca do secret da conta de serviço:** quem tem esse secret consegue criar um `hub.admin` e, além disso, dar a
qualquer usuário do realm os papéis de administração que a conta concede (`manage-users`, `view-users`, `query-users`,
`query-groups`, `query-clients`, `query-realms`, `query-organizations` e `view-realm`) e pôr usuários em grupos. Esses
papéis continuam depois da troca do secret. Por isso:
- o secret fica no cofre e é trocado periodicamente; na troca, gera-se um secret novo no client do Keycloak, grava-se no
  cofre e reinicia-se a Api (o token em cache vence em até 4 min);
- num vazamento, além de trocar o secret, revisa-se quem tem papéis do `realm-management` e o que cada grupo do realm dá;
- o realm não tem grupo com papel de administração;
- em produção, os eventos de administração do realm ficam ligados, sem a representação do usuário, para rastrear o que
  a conta de serviço fez.

Os User Secrets **não são criptografados** (ficam num arquivo do perfil do usuário) e só são lidos no ambiente
`Development`: servem para o dev, nunca para servidor.

## 9. Projeto Bff

O `IntegrationHub.Bff` é o BFF do app Angular (`IntegrationHub.Web`): o navegador guarda só o cookie de sessão, nenhum
token vai para o navegador, e o Bff fala com o Keycloak e com a Api ([ADR-0040](adr/0040-front-end-angular-com-bff.md)).

- **Login:** OIDC (authorization code + PKCE S256) com o client confidencial `integrationhub-web`, sem `offline_access`,
  `MapInboundClaims = false` e nome pelo `preferred_username`. Quando o Keycloak anuncia o endpoint de PAR (pushed
  authorization request), o handler passa por ele: os parâmetros do login vão do Bff direto ao Keycloak, e o navegador
  só leva o `request_uri`. Fora do `Development`, os metadados do Keycloak só por HTTPS (`RequireHttpsMetadata`).
- **Destino depois do login:** sempre um endereço do próprio Bff. O `GET /authentication/login` só aceita `returnUrl`
  local, e o evento `OnRedirectToIdentityProvider` confere todo desafio, inclusive o de uma rota aberta sem sessão, em
  que o handler do OIDC guarda o caminho pedido: o destino que não passa no `RedirectHttpResult.IsLocalUrl` (como
  `//site-externo/x`, que o navegador lê como outro site, ou `https://site-externo/x`) vira `/rest` antes de o `state`
  ser cifrado. Assim um link `https://<bff>//site-externo/x` não leva o usuário, depois do login, para fora do Bff.
- **HTTPS fora do dev:** fora do `Development`, `Autenticacao:Authority` e `Api:UrlBase` têm de ser `https`; com
  `http`, o Bff não sobe e o erro nomeia a chave. Assim o secret do client e o token do usuário nunca trafegam sem
  cifra.
- **Atrás do ingress:** como na Api ([seção 3](#3-rate-limit-e-cors)), o `UseForwardedHeaders` é o primeiro middleware
  do Bff e só aceita `X-Forwarded-For` e `X-Forwarded-Proto` das redes de `Seguranca:ProxyConfiavel:Redes`; sem rede
  configurada, os cabeçalhos são ignorados. Com o TLS terminando no ingress, é isso que faz o login montar o
  `redirect_uri` em `https`.
- **Sessão:** cookie `HttpOnly`, `Secure` e `SameSite=Lax`. Access, refresh e id token ficam só dentro do cookie, cifrado
  pelo Data Protection; nunca vão para o app, para as respostas do Bff nem para a resposta repassada.
  - **Renovação:** faltando menos de 60 s para o access token vencer, o `CookieOidcRefresher` pede tokens novos com o
    refresh token, na própria requisição, e regrava o cookie. Se o Keycloak recusar (400 ou 401), a sessão local acaba,
    e o 401 leva o app ao login. Se ele responder com erro de servidor, a sessão segue com os tokens que tem. Se ele não
    responder, a chamada repassada recebe 500 sem chamar a Api, e o cookie fica como está: o app mostra a Api
    indisponível naquela verificação, e a chamada seguinte tenta renovar de novo.
  - **Papéis na renovação:** o id token da resposta é validado como no login (assinatura pelas chaves do Keycloak,
    emissor, audiência igual ao client e validade); ausente ou inválido, conta como recusa e a sessão acaba. O `sub` dele
    tem de ser o da sessão: um id token de outro usuário também conta como recusa, e a sessão acaba em vez de passar a
    ser desse outro usuário. Os papéis dele substituem os do cookie: quem ganha ou perde um papel no Keycloak passa a
    ter os papéis novos a partir da renovação seguinte, em até um ciclo do access token (5 min no padrão do Keycloak).
    Quem perde o `hub.analista` recebe 403 no repasse (a `/rest` aberta mostra a Api indisponível) e vê o "Acesso
    negado" quando o app carrega a sessão de novo; quem perde só o `hub.admin` recebe o 403 da Api nas rotas de
    administração.
  - **Mesmo refresh token:** duas abas, ou duas chamadas ao mesmo tempo com o mesmo cookie, renovam com o mesmo refresh
    token, cada uma por conta própria. Isso funciona porque o "Revoke Refresh Token" do Keycloak fica desligado (o
    padrão); se o realm de produção ligar essa rotação, quem renovar depois recebe `invalid_grant`, e a sessão cai.
  - **Duração:** a da sessão do Keycloak (30 min ociosa e 10 h no máximo, no padrão do realm). A `/rest` aberta consulta
    a Api a cada intervalo, e cada consulta pode renovar o token, então uma aba esquecida fica logada até o máximo.
  - **Sair:** o app envia um formulário (navegação do navegador, não `fetch`) `POST /authentication/logout` com o token
    antiforgery que veio em `/bff/sessao`. O Bff confere o token, encerra o cookie e leva o navegador ao end_session do
    Keycloak com o `id_token_hint`, que só aparece no redirecionamento e nunca passa pelo JavaScript do app. Com sessão
    e sem token antiforgery válido, 400 sem encerrar a sessão. Um formulário de outro site nem leva o cookie da sessão
    (`SameSite=Lax` não o manda num `POST` entre sites): o pedido chega sem sessão e cai no caso abaixo. O token
    antiforgery protege contra um formulário do mesmo site (outro subdomínio da empresa), que leva o cookie, mas não
    conhece o token. Sem sessão no Bff (cookie vencido ou apagado, ou o formulário de outro site), o pedido vai direto ao
    end_session do Keycloak, sem id token: o Keycloak pede ao usuário que confirme a saída, em vez de devolvê-lo logado
    pelo login único.
  - **Cookie antiforgery:** `HttpOnly`, `SameSite=Strict` e `SecurePolicy.SameAsRequest` (em https, ele só volta por
    conexão cifrada), gravado junto com a resposta de `/bff/sessao`.
- **Sessão para o app:** `GET /bff/sessao` (policy `SessaoApi`) devolve o login, os papéis, o nome do ambiente, o
  intervalo de atualização da `/rest`, o token antiforgery do logout e os links de observabilidade. A URL dos links só vai
  para quem tem `hub.admin`, porque a do painel do Aspire leva o token de login dele; os outros recebem só o nome, sem a
  URL, e o menu mostra o item desabilitado. Sem sessão, 401 sem redirecionar.
- **Arquivos do app:** os arquivos do app só saem com sessão. O `UseStaticFiles` roda depois do `UseAuthorization`, e o
  arquivo que não tem endpoint passa pela `FallbackPolicy`; sem sessão, o navegador vai ao login. Toda rota do app
  recebe o `index.html`, com `Cache-Control: no-cache`, para o navegador sempre pegar o build novo, inclusive a rota
  com ponto no último trecho (`/usuarios/joao.silva`); um arquivo do build que não existe (extensão de arquivo estático,
  como `.js`, `.css` ou `.woff2`) dá 404, sem o app no lugar. Os arquivos com hash no nome (também o hash base64url dos
  chunks, com `-` e `_`) saem com `private, max-age=31536000, immutable`: o cache longo fica só no navegador, e um cache
  compartilhado (CDN, proxy do ingress ou proxy corporativo) não pode entregá-los a quem não tem sessão. A casca do app é
  igual para todo usuário com sessão: quem não tem o papel vê o "Acesso negado" pelo guard do app, e a barreira de
  verdade é o repasse, que responde 403 aos dados. No dev, o Bff repassa ao `ng serve` o que não atende, sem o cookie da
  sessão.
- **Enquadramento:** o `index.html`, os arquivos do app (também os que vêm do `ng serve` no dev) e a `/erro` saem com
  `Content-Security-Policy: frame-ancestors 'self'`: outro site, mesmo um subdomínio da empresa, não põe o app num
  iframe para induzir cliques com a sessão do usuário.
- **Autorização:** a `FallbackPolicy` exige usuário autenticado. A policy `HubAdmin` protege a tela do Swagger (sem
  sessão, vai para o login do Keycloak; sem o papel, para a `/acesso-negado?papel=hub.admin` do app, que diz qual papel
  falta: o papel vem da própria policy da página). A policy `HubAnalistaApi` protege o repasse `/api/...`: exige sessão
  com o `hub.analista` (que o `hub.admin` inclui) e deixa a autorização de cada rota para a Api, cujo 403 volta ao app sem
  mudança; sem o papel, 403 sem chamar a Api. A `HubAdminApi` protege o JSON do Swagger, e a `SessaoApi`, o
  `/bff/sessao` e o `/bff/...` que não existe (404 com sessão):
  **401 e 403 sem redirecionar**, só com o esquema de cookie, porque quem chama é o app ou a tela do Swagger, não o
  navegador abrindo uma página. A escolha entre o status e o redirecionamento vem da policy do endpoint que a rota
  achou, não do caminho escrito: barra no fim ou maiúsculas não mudam a resposta.
- **Repasse para a Api:** o YARP repassa só `/api/...` e `/swagger/{versao}/swagger.json`. O `ApiForwardingTransform`
  tira o `Cookie` e o `Authorization` vindos do navegador, exige o cabeçalho `X-CSRF: 1` e põe o
  `Authorization: Bearer` com o access token da sessão. O app põe o `X-CSRF: 1` em toda chamada a `/api/` e `/bff/`, e
  a tela do Swagger também; um site de fora não consegue mandá-lo junto com o cookie. Sem o cabeçalho, 403 sem chamar a
  Api. A Api continua validando o token e aplicando as próprias policies e o rate limit.
- **Swagger em produção:** a tela e o JSON existem em `Development` e em `Production`, só para `hub.admin`, com o
  "Try it out" completo, que passa pelo mesmo repasse `/api/...` do app. **Atenção:** em produção, o "Try it out" chama a Api de produção de verdade, com o token de
  quem está logado; a chamada que altera dados altera dados reais (inclusive no Salesforce). Confira o método e o corpo
  antes de executar.
- **Painel do Aspire (só no dev):** com o AppHost, o link "Painel do Aspire" do menu traz a URL de login do painel com
  o token gerado na subida (`/login?t=<token>`) e abre já autenticado, em nova aba e sem referrer
  (`rel="noopener noreferrer"`). O token só existe no `Development`, muda a cada subida, não vai para arquivo
  versionado e só chega ao app pelo `/bff/sessao`, para quem tem `hub.admin`; fora do app, o painel continua pedindo o
  token.
- **Erros:** fora do `Development`, erro não tratado vai para a `/erro`, uma página HTML do próprio Bff, anônima, com o
  código de rastreio (`traceId`) e sem pilha nem mensagem interna; com o Keycloak fora do ar, o Bff sobe (`/alive`) e o
  login cai nessa página. Se o app não consegue carregar a sessão, ele também vai para a `/erro`. Na `/rest`, a Api que
  falha vira um aviso, sem detalhe da falha.
- **Logs:** a categoria `Yarp` fica em `Warning`, porque em `Information` o YARP registra o caminho repassado, com a query
  ([OBSERVABILIDADE.md](OBSERVABILIDADE.md#3-logs)). Token e cookie nunca vão para o log.
- **Fica para a Fase 5:** chaves do Data Protection compartilhadas (várias instâncias e reinício do container),
  cabeçalhos de segurança, HSTS e a CSP completa do Bff (para o app e para a `/swagger`, que ainda não tem o
  `frame-ancestors`; hoje o app e a `/erro` só têm o `frame-ancestors 'self'`), o `AllowedHosts` e as redes do proxy do
  Bff, e o limite de requisições por IP no ingress, porque o login anônimo faz o Bff chamar o Keycloak.

## 10. Referências

| Tema | Link oficial |
|---|---|
| JWT Bearer | [Configure JWT bearer authentication](https://learn.microsoft.com/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0), [Claims mapping](https://learn.microsoft.com/aspnet/core/security/authentication/claims?view=aspnetcore-10.0) |
| Policies e `FallbackPolicy` | [Policy-based authorization](https://learn.microsoft.com/aspnet/core/security/authorization/policies?view=aspnetcore-10.0) |
| Rate limit | [Rate limiting middleware](https://learn.microsoft.com/aspnet/core/performance/rate-limit?view=aspnetcore-10.0) |
| CORS | [Enable CORS](https://learn.microsoft.com/aspnet/core/security/cors?view=aspnetcore-10.0) |
| Proxy e load balancer | [Configure ASP.NET Core to work with proxy servers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0), [KnownNetworks obsoleto](https://learn.microsoft.com/aspnet/core/breaking-changes/10/ipnetwork-knownnetworks-obsolete?view=aspnetcore-10.0) |
| User Secrets | [Safe storage of app secrets in development](https://learn.microsoft.com/aspnet/core/security/app-secrets?view=aspnetcore-10.0) |
| Health checks | [Health checks in ASP.NET Core](https://learn.microsoft.com/aspnet/core/host-and-deploy/health-checks?view=aspnetcore-10.0) |
| BFF com OIDC e cookie | [Configure OpenID Connect Web (UI) authentication](https://learn.microsoft.com/aspnet/core/security/authentication/configure-oidc-web-authentication?view=aspnetcore-10.0), [Static file authorization](https://learn.microsoft.com/aspnet/core/fundamentals/static-files?view=aspnetcore-10.0#static-file-authorization), [Prevent CSRF attacks](https://learn.microsoft.com/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0) |
| YARP | [Direct forwarding](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/direct-forwarding?view=aspnetcore-10.0), [Transforms](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/transforms?view=aspnetcore-10.0) |
| Keycloak | [Server Administration Guide](https://www.keycloak.org/docs/latest/server_admin/index.html) (realms, clients, client scopes, [audience](https://www.keycloak.org/docs/latest/server_admin/index.html#audience-support)), [OIDC endpoints](https://www.keycloak.org/securing-apps/oidc-layers) |
| Salesforce: client credentials e External Client Apps | [Client Credentials Flow](https://help.salesforce.com/s/articleView?id=xcloud.remoteaccess_oauth_client_credentials_flow.htm&type=5), [External Client Apps](https://help.salesforce.com/s/articleView?id=xcloud.external_client_apps.htm&type=5) |
| Salesforce: usuário de integração | [Salesforce Integration User](https://help.salesforce.com/s/articleView?id=platform.integration_user.htm&type=5) |
