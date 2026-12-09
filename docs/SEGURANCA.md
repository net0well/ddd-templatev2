# Segurança

Sem gateway: autenticação, autorização, rate limit e CORS ficam na Api ([ADR-0015](adr/0015-keycloak-oidc.md),
[ADR-0016](adr/0016-sem-gateway.md)).

## 1. Keycloak

| Item | Valor no dev |
|---|---|
| Realm | `integrationhub`, importado de `src/IntegrationHub.AppHost/Realms/integrationhub-realm.json` |
| Clients | `integrationhub-web` (público, PKCE) · `integrationhub-api` (audience) · `integrationhub-dev` (só dev, Direct Access Grants) |
| Usuários de teste | `consulta.teste` (só `crm.leitura`) e `admin.teste` (todos os papéis), com nome, sobrenome e e-mail fictícios. A senha vem do parâmetro secreto `keycloak-senha-usuarios-teste` do AppHost (User Secrets), chega ao Keycloak pela variável `SENHA_USUARIOS_TESTE` e é usada no realm como `${SENHA_USUARIOS_TESTE}`; nenhuma senha fica no arquivo versionado |
| Audience | *Client scope* `integrationhub-api-audience` com Audience Mapper incluindo `integrationhub-api` no token |
| Client scopes do realm | `basic` (`sub`), `roles` (`realm_access.roles`), `profile` (só `preferred_username`) e o de audiência. Declarar `clientScopes` no arquivo do realm faz o Keycloak não criar os escopos padrão, por isso os usados estão no arquivo |

| Papel | Permite |
|---|---|
| `crm.leitura` | Consultar contas, contatos, oportunidades, leads, casos e produtos (inclui dados pessoais de contatos e leads) |
| `crm.atualizacao` | Atualizar registros no Salesforce (imediata e em lote) e acompanhar os lotes |
| `crm.sincronizacao` | Disparar sincronismos (incremental e completa) e acompanhar as execuções |
| `crm.exportacao` | Gerar e baixar exportações em CSV (cópia em massa de dados, inclusive pessoais) |
| `hub.admin` | Ver o status da aplicação e das dependências (`GET /api/v1/status`), o Swagger fora do dev e o painel do Hangfire no projeto Web. Não dá acesso aos dados do CRM ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md)) |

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
- **401 e 403 com código:** o `ProblemDetailsDeAutorizacao` (`IAuthorizationMiddlewareResultHandler`) responde token
  ausente ou inválido com 401 `comum.nao_autenticado` e papel faltando com 403 `comum.acesso_negado`, em ProblemDetails.
- **Rotas novas nascem protegidas:** a `FallbackPolicy` exige usuário autenticado. As únicas rotas anônimas são:
  - `/alive` e `/health`, mapeadas com `AllowAnonymous()` e sem detalhes das dependências no corpo. O `/health` abre
    conexão com o RabbitMQ, chama o Keycloak e consulta o banco a cada chamada, e fica fora do rate limit: em homologação e
    produção, o ingress libera o `/health` só para a rede interna (sondas da plataforma); o `/alive`, que não toca nas
    dependências, pode ficar público;
  - o Swagger (tela e JSON), **só no `Development`**. No `Staging` só o JSON existe, com o papel `hub.admin`; em `Production`, nada.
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
    `Seguranca:RateLimit:Salesforce` (`Limite`, `Janela`); nomes das políticas em `Api/Authorization/PoliticasDeLimite.cs`;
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

- **Onde:** `/hangfire`, no projeto Web (`IntegrationHub.Web`), que chega com a página de status
  ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md)). A Api não serve o painel.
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
- **Host:** o `appsettings.json` versionado deixa `AllowedHosts` em `*`; em homologação e produção, a configuração do
  ambiente define o domínio real da Api.
- **Conexões internas:** RabbitMQ e PostgreSQL com usuário próprio da aplicação e TLS em produção.
- **Salesforce:** sempre HTTPS, pelo domínio próprio da org (`https://<meu-dominio>.my.salesforce.com`).

## 8. Segredos

| Ambiente | Onde |
|---|---|
| Desenvolvimento | User Secrets e parâmetros do Aspire |
| Demais ambientes | Cofre de segredos da plataforma, lido como provedor de configuração |

Connection strings, `Conectores:Salesforce:ClientId` e `Conectores:Salesforce:ClientSecret` **nunca** vão para
`appsettings*.json`, para o banco ou para o log. Se o projeto Web usar um client confidencial, o secret dele segue a
mesma regra.

Os User Secrets **não são criptografados** (ficam num arquivo do perfil do usuário) e só são lidos no ambiente
`Development`: servem para o dev, nunca para servidor.

## 9. Referências

| Tema | Link oficial |
|---|---|
| JWT Bearer | [Configure JWT bearer authentication](https://learn.microsoft.com/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0), [Claims mapping](https://learn.microsoft.com/aspnet/core/security/authentication/claims?view=aspnetcore-10.0) |
| Policies e `FallbackPolicy` | [Policy-based authorization](https://learn.microsoft.com/aspnet/core/security/authorization/policies?view=aspnetcore-10.0) |
| Rate limit | [Rate limiting middleware](https://learn.microsoft.com/aspnet/core/performance/rate-limit?view=aspnetcore-10.0) |
| CORS | [Enable CORS](https://learn.microsoft.com/aspnet/core/security/cors?view=aspnetcore-10.0) |
| Proxy e load balancer | [Configure ASP.NET Core to work with proxy servers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0), [KnownNetworks obsoleto](https://learn.microsoft.com/aspnet/core/breaking-changes/10/ipnetwork-knownnetworks-obsolete?view=aspnetcore-10.0) |
| User Secrets | [Safe storage of app secrets in development](https://learn.microsoft.com/aspnet/core/security/app-secrets?view=aspnetcore-10.0) |
| Health checks | [Health checks in ASP.NET Core](https://learn.microsoft.com/aspnet/core/host-and-deploy/health-checks?view=aspnetcore-10.0) |
| Keycloak | [Server Administration Guide](https://www.keycloak.org/docs/latest/server_admin/index.html) (realms, clients, client scopes, [audience](https://www.keycloak.org/docs/latest/server_admin/index.html#audience-support)), [OIDC endpoints](https://www.keycloak.org/securing-apps/oidc-layers) |
| Salesforce: client credentials e External Client Apps | [Client Credentials Flow](https://help.salesforce.com/s/articleView?id=xcloud.remoteaccess_oauth_client_credentials_flow.htm&type=5), [External Client Apps](https://help.salesforce.com/s/articleView?id=xcloud.external_client_apps.htm&type=5) |
| Salesforce: usuário de integração | [Salesforce Integration User](https://help.salesforce.com/s/articleView?id=platform.integration_user.htm&type=5) |
