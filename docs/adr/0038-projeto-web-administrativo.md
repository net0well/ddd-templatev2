# ADR-0038: Projeto Web administrativo

- **Status:** Aceita
- **Data:** 2026-12-10

## Contexto

O [ADR-0035](0035-pagina-de-status-e-acesso-administrativo.md) criou o projeto Web (`IntegrationHub.Web`) para a parte
administrativa: a página `/rest`, a tela do Swagger e o painel do Hangfire, com login pelo Keycloak e o papel
`hub.admin`. Faltava decidir como o Web renderiza as telas, onde guarda e como renova o token do usuário, como a tela do
Swagger chama a Api e o que a página mostra dos conectores.

O ADR-0035 também previa um caminho de homologação (`Staging`) para o Swagger. O IntegrationHub terá só dois
ambientes, `Development` e `Production`.

## Decisão

- **Blazor Interactive Server** (SignalR), com pré-renderização e interatividade em todas as páginas; só a página de erro
  é estática (`[ExcludeFromInteractiveRouting]`), porque roda pelo `UseExceptionHandler`.
- **MudBlazor** (MIT) com visual empresarial: barra superior compacta com o selo do ambiente, menu lateral por seções,
  painéis com bordas finas e cantos de 2 px, cor principal verde, tema claro e escuro (segue o do sistema; o botão troca
  e a escolha fica nos cookies `tema` e `tema-sistema`). As telas futuras aparecem no menu desabilitadas, com "em breve"
  (Sincronizações, Lotes, Exportações, Hangfire e Usuários); cada funcionalidade habilita a sua.
- **Login:** OIDC (authorization code + PKCE S256) com o client **`integrationhub-web` confidencial**, sem Direct Access
  Grants e sem o escopo `offline_access`. O secret vem da configuração (`Autenticacao:ClientSecret`), nunca do arquivo do
  realm nem do `appsettings*.json`.
  - A sessão fica num cookie `HttpOnly`, `Secure` e `SameSite=Lax`. Access, refresh e id token ficam só no servidor:
    dentro do cookie cifrado pelo Data Protection e na memória do circuito. Nunca vão para a página, para as mensagens
    do SignalR nem para a resposta repassada.
  - Os papéis vêm do `realm_access.roles` do id token (o mapper `realm roles` do realm vai também no id token) e viram
    claims `role` (`KeycloakRolesClaims`).
  - A tela de login é a padrão do Keycloak, com o nome exibido "IntegrationHub" e o idioma pt-BR no realm.
- **Renovação do token** pelo grant `refresh_token` (`OidcTokenRefresher`), quando faltam menos de 60 s para o access
  token vencer, em dois lugares:
  - requisições HTTP: o `CookieOidcRefresher`, no `OnValidatePrincipal` do cookie, regrava o cookie com os tokens novos
    (os papéis valem a partir do próximo login); se o Keycloak recusar, a sessão local acaba;
  - circuito: o `CircuitTokenStore` (um por circuito) copia os tokens do `HttpContext` uma vez, no início, e renova em
    memória; se o Keycloak recusar, a `/rest` leva o navegador ao login.
- **`/rest`** (papel `hub.admin`): consulta o `GET /api/v1/status` com o token do usuário a cada 30 s
  (`Status:IntervaloDeAtualizacao`, de 5 s a 10 min) e no "Atualizar agora", enquanto a aba estiver aberta (até o máximo
  da sessão do Keycloak, 10 h no padrão do realm), sem pausa por inatividade.
  - Mostra o resumo (situação geral, dependências conectadas, ambiente, versão e conectores), a tabela das dependências,
    o gráfico do tempo de resposta e o histórico das últimas 60 verificações da aba, guardado só na memória do circuito
    (some ao recarregar).
  - Links de observabilidade por ambiente (`Observabilidade:Links`, abertos em nova aba); no `Development`, o painel do
    Aspire.
  - A Api que não responde em 10 s ou que responde com erro vira um aviso, sem detalhe interno; a próxima consulta tenta
    de novo.
- **Swagger pelo Web, só no `Development`:** o Web serve a tela (`MapSwaggerUI`, uma entrada por versão de
  `Swagger:Versoes`) e repassa o JSON (`/swagger/{versao}/swagger.json`) e o "Try it out" (`/api/...`) para a Api pelo
  YARP (`MapForwarder`).
  - O `ApiForwardingTransform` tira `Cookie` e `Authorization` vindos do navegador, exige o cabeçalho `X-CSRF: 1` (posto
    pela tela do Swagger; sem ele, 403 sem chamar a Api) e põe `Authorization: Bearer` com o access token da sessão.
  - Sem sessão ou sem o papel, o repasse responde 401 ou 403 sem redirecionar; a chamada que falha na Api não é
    repetida, e a Api fora do ar dá 502.
  - Em `Production`, nem a tela nem o repasse existem.
- **Só `Development` e `Production`:** o Swagger existe só no `Development` (a tela anônima da própria Api e a tela do
  Web, com login); em `Production`, nada. Saem o JSON da Api com `hub.admin` no `Staging` e o selo de homologação do Web.
- **Conectores sem health check:** o `GET /api/v1/status` devolve `conectores`, os nomes dos assemblies
  `IntegrationHub.Connectors.<Nome>` referenciados pela Api, sem o prefixo e em ordem alfabética (hoje `["Salesforce"]`),
  sem cadastro e sem chamar o sistema externo. A `/rest` mostra a lista como texto. O Salesforce não entra nas
  dependências do `/status` nem no `/health`.
- **O Web não referencia nenhum projeto de `src/`:** fala com a Api só por HTTP, tem a sua cópia do contrato do status e
  registra os serviços no `DependencyInjection.cs`, sem as interfaces `IInject*` do `Application`. O teste de
  arquitetura confere.
- **Painel do Hangfire:** continua no Web com o papel `hub.admin`, como no ADR-0035, e entra na Fase 4, junto com o
  armazenamento e o servidor no Jobs.

## Consequências

**Positivas:**
- um login só para a `/rest` e o Swagger, sem token no JavaScript nem colado na tela;
- a `/rest` se atualiza sozinha e mostra a sessão em gráficos, sem gravar nada no banco;
- o status não gasta cota do Salesforce, e um conector novo aparece sozinho na lista;
- nenhum Swagger fora da máquina do desenvolvedor.

**Negativas e riscos:**
- um circuito (conexão SignalR e estado no servidor) por aba aberta; uma aba esquecida fica logada até o máximo da
  sessão do Keycloak e consulta as dependências a cada 30 s;
- a Microsoft não documenta um padrão para renovar o token dentro de um circuito longo; a cobertura vem dos testes e do
  teste pelo navegador;
- mais um secret para guardar e girar (o do client do Web);
- o repasse precisa da proteção contra CSRF e não vira gateway: só repassa `/api/...` e o JSON do Swagger, só no
  `Development`, e a Api continua validando o token ([ADR-0016](0016-sem-gateway.md));
- a `/rest` diz que o conector está instalado, não que o sistema externo responde;
- sem homologação, não há ambiente intermediário antes de produção;
- as chaves do Data Protection são as padrão do ASP.NET Core: com várias instâncias do Web ou com o container
  reiniciando, as sessões caem (o compartilhamento das chaves fica para o endurecimento de produção).

## Alternativas consideradas

- Blazor com SSR estático: sem SignalR nem estado no servidor, mas a `/rest` só se atualizaria recarregando a página, e os
  componentes interativos do MudBlazor não funcionam em render estático.
- Client público com Blazor WebAssembly (PKCE no navegador): dispensa o secret, mas o token fica no navegador.
- Tela do Swagger só leitura no Web: sem repasse, mas sem o "Try it out".
- Token no navegador para o Swagger chamar a Api direto (CORS): o token ficaria no JavaScript ou colado pelo usuário.
- Health check do Salesforce no `/status` e no `/health`: mostraria se o Salesforce responde, mas gastaria a cota de API
  da empresa a cada verificação (a cada 30 s por aba aberta, além das sondas da plataforma).
- `Duende.AccessTokenManagement.OpenIdConnect` para renovar o token: pronto, mas de empresa comercial, e mais
  configuração do que o caso pede.
- Manter um ambiente de homologação com o JSON do Swagger protegido: um ambiente que o projeto não terá.
