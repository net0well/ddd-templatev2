# Segurança

Sem gateway: autenticação, autorização, rate limit e CORS ficam na Api ([ADR-0015](adr/0015-keycloak-oidc.md),
[ADR-0016](adr/0016-sem-gateway.md)). O projeto Web tem login próprio pelo Keycloak e chama a Api com o token do usuário
([seção 9](#9-projeto-web), [ADR-0038](adr/0038-projeto-web-administrativo.md)).

## 1. Keycloak

| Item | Valor no dev |
|---|---|
| Realm | `integrationhub`, importado de `src/IntegrationHub.AppHost/Realms/integrationhub-realm.json`, com o nome exibido "IntegrationHub" e o login em pt-BR (tela padrão do Keycloak) |
| Clients | `integrationhub-web` (confidencial, PKCE S256, sem Direct Access Grants, redirect e post-logout só para `https://localhost:7110`) · `integrationhub-api` (audience) · `integrationhub-dev` (só dev, Direct Access Grants) |
| Secret do `integrationhub-web` | Parâmetro secreto `keycloak-segredo-client-web` do AppHost (User Secrets), que chega ao Keycloak pela variável `SEGREDO_CLIENT_WEB` (usada no realm como `${SEGREDO_CLIENT_WEB}`) e ao Web como `Autenticacao:ClientSecret`; nunca no arquivo do realm nem no `appsettings*.json` |
| Usuários de teste | `consulta.teste` (só `crm.leitura`) e `admin.teste` (todos os papéis), com nome, sobrenome e e-mail fictícios, só no realm do dev (nunca em produção). A senha vem do parâmetro secreto `keycloak-senha-usuarios-teste` do AppHost (User Secrets), chega ao Keycloak pela variável `SENHA_USUARIOS_TESTE` e é usada no realm como `${SENHA_USUARIOS_TESTE}`; nenhuma senha fica no arquivo versionado |
| Audience | *Client scope* `integrationhub-api-audience` com Audience Mapper incluindo `integrationhub-api` no token |
| Client scopes do realm | `basic` (`sub`), `roles` (`realm_access.roles`, no access token e no id token, que é de onde o Web lê os papéis), `profile` (só `preferred_username`) e o de audiência. Declarar `clientScopes` no arquivo do realm faz o Keycloak não criar os escopos padrão, por isso os usados estão no arquivo |

**Papéis e rotas.** A tabela diz o que cada papel permite e em quais rotas; as rotas que não pedem papel estão logo
abaixo. As rotas dos papéis `crm.*` chegam com as Fases 2 a 4 ([PADROES-API.md](PADROES-API.md#endpoints-da-v1)).

| Papel | Permite | Rotas |
|---|---|---|
| `crm.leitura` | Consultar contas, contatos, oportunidades, leads, casos e produtos (inclui dados pessoais de contatos e leads) | Api: `GET /api/v1/leads`, `casos` e `produtos` (Fase 2); `GET /api/v1/contas`, `contatos` e `oportunidades` (Fase 3) |
| `crm.atualizacao` | Atualizar registros no Salesforce (imediata e em lote) e acompanhar os lotes | Api: `PATCH /api/v1/<objeto>/{idCrm}` (Fase 2); `POST /api/v1/<objeto>/atualizacoes-em-lote` e `/atualizacoes-em-massa` e `GET /api/v1/atualizacoes-em-lote` (Fase 4) |
| `crm.sincronizacao` | Disparar sincronismos (incremental e completa) e acompanhar as execuções | Api: `POST /api/v1/<objeto>/sincronizacoes` e `GET /api/v1/sincronizacoes` (Fase 3) |
| `crm.exportacao` | Gerar e baixar exportações em CSV (cópia em massa de dados, inclusive pessoais) | Api: `POST /api/v1/<objeto>/exportacoes` e `GET /api/v1/exportacoes` (Fase 4) |
| `hub.admin` | Ver o status da aplicação e das dependências, a tela do Swagger do Web (em `Development` e `Production`) e o painel do Hangfire (Fase 4). Não dá acesso aos dados do CRM ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md)) | Api: `GET /api/v1/status` e, em `Production`, o JSON do Swagger. Web: `/rest`, `/swagger`, `/swagger/{versao}/swagger.json` e o repasse `/api/...`; `/hangfire` na Fase 4 |

**Rotas sem papel:**
- só com sessão (qualquer usuário autenticado), cada uma com a própria regra de acesso: no Web, `/acesso-negado`, a
  página "Página não encontrada" (`[Authorize]`) e o `POST /authentication/logout` (`RequireAuthorization`);
- anônimas: na Api, `/alive`, `/health` e o Swagger (tela e JSON) do `Development`; no Web, `/alive`, `/` (redireciona para a `/rest`),
  `/authentication/login`, `/erro`, os arquivos estáticos e os retornos do OIDC (`/signin-oidc`,
  `/signout-callback-oidc` e `/signout-oidc`), tratados pelo próprio handler do OIDC.

**Rota nova ou alterada** (Api ou página do Web): declara a policy do papel que exige (nunca só a `FallbackPolicy`),
cria o papel no realm do dev quando ele é novo, ganha a linha nesta tabela e tem teste de 401 e 403
([checklist](GUIA-DE-IMPLEMENTACAO.md#12-checklist-de-revisão)).

**Simplificação planejada:** na funcionalidade de gestão de usuários ([ROADMAP.md](ROADMAP.md)), os papéis passam a ser
só dois: `hub.admin` (tudo: status, Swagger, Hangfire, usuários e as operações que alteram dados) e `hub.analista` (só
leitura: a `/rest`, os dados de integração e a exportação de relatórios, sem alterar nada). Os papéis `crm.*` deixam de
existir, e a tabela acima é refeita com os dois.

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
- **Policies:** as constantes ficam em `Api/Authorization/Politicas.cs` (`CrmLeitura`, `CrmAtualizacao`,
  `CrmSincronizacao`, `CrmExportacao`, `HubAdmin`); cada policy exige o papel de mesmo nome, e toda action declara a sua.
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
- **Quem pediu:** a `AtualizacaoEmLote` guarda o `sub` do usuário (só o ID, sem nome nem e-mail).

## 3. Rate limit e CORS

| Política | Onde | Partição | Padrão (`appsettings.json`) |
|---|---|---|---|
| `por-usuario` | Todas as rotas (limitador global) | Claim `sub`; sem usuário, IP | Token bucket: 100, repõe 50 a cada 10 s |
| `salesforce` | Consultas na hora (leads, casos, produtos), `PATCH` e `POST` de sincronismo, de lote e em massa | Claim `sub`; sem usuário, IP | Janela fixa: 30 por minuto |

- **Por que a política `salesforce`:** essas rotas gastam a cota diária de chamadas do Salesforce, que é da empresa
  inteira. Um cliente com defeito em laço não pode esgotá-la.
- **Rate limit:**
  - limites em `Seguranca:RateLimit:PorUsuario` (`Limite`, `Reposicao`, `PeriodoReposicao`) e
    `Seguranca:RateLimit:Salesforce` (`Limite`, `Janela`); nomes das políticas em `Api/Authorization/RateLimitPolicies.cs`;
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
| Permissão por campo | Leitura nos campos lidos e edição só em `Account.Phone`, `Website` e `Industry`, `Contact.Email`, `Phone` e `Title` e `Opportunity.Amount`. Campos obrigatórios (`Name`, `StageName`, `CloseDate`, `Company`, `Status`) não têm permissão por campo e seguem a do objeto; o endereço é liberado por `Account.BillingAddress` |
| Proibido | `Modify All Data`, `View All Data`, `Bulk API Hard Delete` e permissão de exclusão |
| Credenciais | `ClientId` e `ClientSecret` em segredo ([seção 8](#8-segredos)); troca periódica do secret |
| Token | Só em memória, em cada processo ([CONECTORES.md](CONECTORES.md#2-autenticação-e-cache-do-token)) |
| Restrição de rede (produção) | Política do app restringindo os IPs de saída do hub, quando a plataforma de deploy tiver IP fixo |

- **O hub enxerga o que o usuário de integração enxerga.** O controle de quem vê cada dado no hub é pelos papéis do
  Keycloak, não pelo Salesforce.
- **SOQL montado como texto:** campos fixos e valores sempre escapados, para que filtro da API nunca vire SOQL arbitrário
  ([CONECTORES.md](CONECTORES.md#5-consultas-na-hora-soql)).

## 5. Painel do Hangfire

- **Onde:** `/hangfire`, no projeto Web (`IntegrationHub.Web`), na Fase 4
  ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md), [ADR-0038](adr/0038-projeto-web-administrativo.md)).
  A Api não serve o painel; até lá, o item "Hangfire" do menu do Web fica como "em breve".
- **Acesso:** login OIDC pelo Keycloak e papel `hub.admin`. Sem senha própria do painel.
- **Banco:** o Web só lê e opera o armazenamento do Hangfire (sem servidor de jobs), com um usuário de banco restrito ao
  schema `hangfire`.
- **Proteções:** só por HTTPS fora do dev; a connection string não aparece no painel.
- **Restrição de acesso:** em produção, recomenda-se também restringir o caminho `/hangfire` à rede interna no load
  balancer ou ingress.

## 6. Dados pessoais (LGPD e GDPR)

O hub **guarda** dados pessoais: a cópia local de contatos tem nome, e-mail e telefone. Leads e casos passam pelo hub,
mas não são gravados.

| Onde | Cuidado |
|---|---|
| Cópia local (`contatos`, e `contas` quando a conta é pessoa física) | Acesso só pela API com `crm.leitura`; banco com acesso restrito e criptografia em repouso na produção |
| Contato excluído no Salesforce | Fica marcado (`ExcluidoNoCrm`). **Em aberto:** apagar os dados pessoais na hora de marcar, ou remover a linha depois de um prazo ([ROADMAP.md](ROADMAP.md#decisões-em-aberto)) |
| CSV do lote (`AtualizacaoEmLote.Conteudo`) | Apagado assim que o lote é enviado ou falha |
| Falhas do lote | Guardam só `IdCrm` e a mensagem de erro do Salesforce, sem as colunas enviadas |
| Exportações | Exigem o papel `crm.exportacao`; só quem pediu baixa o arquivo (outro usuário recebe 404); o arquivo é apagado em 24 h; os filtros usados e o `sub` de quem pediu ficam registrados, e cada exportação gerada é registrada no log com o ID do usuário |
| Logs | Nada de dado pessoal em nível `Information` ou acima; só IDs, totais e status. O SOQL e o CSV nunca vão para o log |
| Traces | A instrumentação HTTP mascara a query string (onde vai o SOQL); essa máscara não é desligada |
| Mensagens nas filas | Levam só IDs (`ExecucaoId`, `AtualizacaoEmLoteId`) |
| DLQ e histórico do Hangfire | Prazo de retenção definido e acesso restrito |

## 7. Transporte

- **HTTPS:** obrigatório fora do dev. O TLS termina no load balancer ou ingress.
- **Cabeçalhos de segurança:** `X-Content-Type-Options: nosniff`, `Referrer-Policy` e HSTS fora do dev (entram no
  endurecimento de produção, na Fase 5).
- **Host:** o `appsettings.json` versionado deixa `AllowedHosts` em `*`; em produção, a configuração do ambiente define
  o domínio real da Api e do Web.
- **Conexões internas:** RabbitMQ e PostgreSQL com usuário próprio da aplicação e TLS em produção.
- **Salesforce:** sempre HTTPS, pelo domínio próprio da org (`https://<meu-dominio>.my.salesforce.com`).

## 8. Segredos

| Ambiente | Onde |
|---|---|
| Desenvolvimento | User Secrets e parâmetros do Aspire |
| Demais ambientes | Cofre de segredos da plataforma, lido como provedor de configuração |

Connection strings, `Conectores:Salesforce:ClientId`, `Conectores:Salesforce:ClientSecret` e o secret do client do Web
(`Autenticacao:ClientSecret`) **nunca** vão para `appsettings*.json`, para o banco ou para o log. No dev, o secret do
Web é o parâmetro `keycloak-segredo-client-web` do AppHost ([seção 1](#1-keycloak)).

Os User Secrets **não são criptografados** (ficam num arquivo do perfil do usuário) e só são lidos no ambiente
`Development`: servem para o dev, nunca para servidor.

## 9. Projeto Web

O `IntegrationHub.Web` é um BFF: o navegador guarda só o cookie de sessão, e o Web fala com o Keycloak e com a Api
([ADR-0038](adr/0038-projeto-web-administrativo.md)).

- **Login:** OIDC (authorization code + PKCE S256) com o client confidencial `integrationhub-web`, sem `offline_access`,
  `MapInboundClaims = false` e nome pelo `preferred_username`. Quando o Keycloak anuncia o endpoint de PAR (pushed
  authorization request), o handler passa por ele: os parâmetros do login vão do Web direto ao Keycloak, e o navegador
  só leva o `request_uri`. Fora do `Development`, os metadados do Keycloak só por HTTPS (`RequireHttpsMetadata`).
  `GET /authentication/login` só aceita `returnUrl` do próprio Web.
- **HTTPS fora do dev:** fora do `Development`, `Autenticacao:Authority` e `Api:UrlBase` têm de ser `https`; com
  `http`, o Web não sobe e o erro nomeia a chave. Assim o secret do client e o token do usuário nunca trafegam sem
  cifra.
- **Atrás do ingress:** como na Api ([seção 3](#3-rate-limit-e-cors)), o `UseForwardedHeaders` é o primeiro middleware
  do Web e só aceita `X-Forwarded-For` e `X-Forwarded-Proto` das redes de `Seguranca:ProxyConfiavel:Redes`; sem rede
  configurada, os cabeçalhos são ignorados. Com o TLS terminando no ingress, é isso que faz o login montar o
  `redirect_uri` em `https`.
- **Sessão:** cookie `HttpOnly`, `Secure` e `SameSite=Lax`. Access, refresh e id token ficam dentro do cookie cifrado
  pelo Data Protection e na memória do circuito; nunca vão para a página, para as mensagens do SignalR nem para a resposta
  repassada.
  - **Renovação:** faltando menos de 60 s para o access token vencer, o Web pede tokens novos com o refresh token: o
    `CookieOidcRefresher` nas requisições HTTP (regrava o cookie) e o `CircuitTokenStore` no circuito da `/rest`. Se o
    Keycloak recusar (400 ou 401), a sessão local acaba e o navegador volta ao login. Se ele estiver indisponível (erro
    de servidor ou sem resposta), a sessão continua: o cookie fica como está, a `/rest` mostra a Api indisponível
    naquela verificação, e a renovação é tentada de novo na próxima.
  - **Papéis na renovação:** o id token da resposta é validado como no login (assinatura pelas chaves do Keycloak,
    emissor, audiência igual ao client do Web e validade); ausente ou inválido, conta como recusa e a sessão acaba. Os
    papéis dele substituem os do cookie: quem ganha ou perde um papel no Keycloak passa a ter os papéis novos a partir
    da renovação seguinte, em até um ciclo do access token (5 min no padrão do Keycloak). Quem perde o `hub.admin`
    recebe 403 no repasse e vai para a `/acesso-negado` nas páginas. O circuito aberto da `/rest` fica com os papéis do
    começo: se os do id token renovado forem diferentes, ele encerra a própria sessão e volta pelo login, que traz os
    papéis atuais.
  - **Mesmo refresh token:** o cookie e o circuito renovam com o mesmo refresh token, cada um por conta própria. Isso
    funciona porque o "Revoke Refresh Token" do Keycloak fica desligado (o padrão); se o realm de produção ligar essa
    rotação, quem renovar depois recebe `invalid_grant` e a sessão cai.
  - **Duração:** a da sessão do Keycloak (30 min ociosa e 10 h no máximo, no padrão do realm). A `/rest` aberta renova o
    token sozinha, então uma aba esquecida fica logada até o máximo.
  - **Sair:** `POST /authentication/logout`, com antiforgery; encerra o cookie e a sessão do Keycloak (`id_token_hint`) e
    volta para o login.
- **Autorização:** a `FallbackPolicy` exige usuário autenticado. A policy `HubAdmin` protege as páginas (sem sessão, vai
  para o login do Keycloak; sem o papel, para a `/acesso-negado`, que responde **403**). A policy `HubAdminApi` protege o
  repasse e o JSON do Swagger: **401 e 403 sem redirecionar**, só com o esquema de cookie, porque quem chama é a tela do
  Swagger, não o navegador abrindo uma página. A escolha entre o status e o redirecionamento vem da policy do endpoint
  que a rota achou, não do caminho escrito: barra no fim ou maiúsculas não mudam a resposta.
- **Repasse para a Api:** o YARP repassa só `/api/...` e `/swagger/{versao}/swagger.json`. O
  `ApiForwardingTransform` tira o `Cookie` e o `Authorization` vindos do navegador, exige o cabeçalho `X-CSRF: 1`
  (posto pela tela do Swagger; um site de fora não consegue mandá-lo junto com o cookie) e põe o `Authorization: Bearer`
  com o access token da sessão. Sem o cabeçalho, 403 sem chamar a Api. A Api continua validando o token e aplicando as
  próprias policies e o rate limit.
- **Swagger em produção:** a tela e o repasse existem em `Development` e em `Production`, só para `hub.admin`, com o
  "Try it out" completo. **Atenção:** em produção, o "Try it out" chama a Api de produção de verdade, com o token de
  quem está logado; a chamada que altera dados altera dados reais (inclusive no Salesforce). Confira o método e o corpo
  antes de executar.
- **Painel do Aspire (só no dev):** com o AppHost, o link "Painel do Aspire" do menu traz a URL de login do painel com
  o token gerado na subida (`/login?t=<token>`) e abre já autenticado, em nova aba e sem referrer
  (`rel="noopener noreferrer"`). O token só existe no `Development`, muda a cada subida, não vai para arquivo
  versionado e só aparece dentro do Web, depois do login; fora do Web, o painel continua pedindo o token.
- **Erros:** fora do `Development`, erro não tratado vai para a `/erro`, com o código de rastreio (`traceId`) e sem pilha
  nem mensagem interna; com o Keycloak fora do ar, o Web sobe (`/alive`) e o login cai nessa página. Na `/rest`, a Api
  que falha vira um aviso, sem detalhe da falha.
- **Logs:** a categoria `Yarp` fica em `Warning`, porque em `Information` o YARP registra o caminho repassado, com a query
  ([OBSERVABILIDADE.md](OBSERVABILIDADE.md#3-logs)). Token e cookie nunca vão para o log.
- **Fica para a Fase 5:** chaves do Data Protection compartilhadas (várias instâncias e reinício do container),
  cabeçalhos de segurança, HSTS e CSP do Web (inclusive na `/swagger`), o `AllowedHosts` e as redes do proxy do Web, e o
  limite de requisições por IP no ingress, porque o login anônimo faz o Web chamar o Keycloak.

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
| Blazor com OIDC (BFF) | [Secure a Blazor Web App with OIDC](https://learn.microsoft.com/aspnet/core/blazor/security/blazor-web-app-with-oidc?view=aspnetcore-10.0&pivots=bff-pattern), [Additional security scenarios](https://learn.microsoft.com/aspnet/core/blazor/security/additional-scenarios?view=aspnetcore-10.0) |
| YARP | [Direct forwarding](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/direct-forwarding?view=aspnetcore-10.0), [Transforms](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/transforms?view=aspnetcore-10.0) |
| Keycloak | [Server Administration Guide](https://www.keycloak.org/docs/latest/server_admin/index.html) (realms, clients, client scopes, [audience](https://www.keycloak.org/docs/latest/server_admin/index.html#audience-support)), [OIDC endpoints](https://www.keycloak.org/securing-apps/oidc-layers) |
| Salesforce: client credentials e External Client Apps | [Client Credentials Flow](https://help.salesforce.com/s/articleView?id=xcloud.remoteaccess_oauth_client_credentials_flow.htm&type=5), [External Client Apps](https://help.salesforce.com/s/articleView?id=xcloud.external_client_apps.htm&type=5) |
| Salesforce: usuário de integração | [Salesforce Integration User](https://help.salesforce.com/s/articleView?id=platform.integration_user.htm&type=5) |
