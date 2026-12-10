# ADR-0040: Front-end em Angular com BFF

- **Status:** Aceita
- **Data:** 2026-12-10

## Contexto

O [ADR-0038](0038-projeto-web-administrativo.md) fez o projeto Web em Blazor Interactive Server com MudBlazor: um
circuito SignalR por aba, com o estado da tela e os tokens no servidor. As próximas telas (usuários, auditoria,
sincronizações, lotes e exportações) vão crescer em número, e o time decidiu trocar o front-end por Angular antes delas.

Um app Angular que chama a Api direto teria o token do usuário no navegador, ao alcance de um XSS, numa aplicação que
mostra dados pessoais do CRM. O projeto Web já tinha o login no Keycloak, a sessão em cookie, a renovação do token com os
papéis e o repasse para a Api, todos revisados.

## Decisão

- **Angular com BFF:** o front-end é um app Angular, e nenhum token vai para o navegador. Um host ASP.NET Core sem telas,
  o BFF, faz o login no Keycloak, guarda a sessão em cookie, entrega o app e repassa `/api/...` para a Api com o token do
  usuário. O navegador fala só com o BFF.
- **Projetos:** o app Angular é o `IntegrationHub.Web` (workspace do Angular CLI, fora da `.slnx`), e o host C# é o
  `IntegrationHub.Bff`, com os testes em `IntegrationHub.Bff.Tests`. No AppHost, os recursos são `integrationhub-bff`,
  em `https://localhost:7110`, e `integrationhub-web`. O client do Keycloak continua `integrationhub-web`: ele representa
  o site, e trocar o nome exigiria recriar o volume do Keycloak de todos.
- **Componentes e visual:** Angular Material, com o visual já aprovado: barra superior compacta com o selo do ambiente,
  menu lateral por seções com as telas futuras desabilitadas e "em breve", cor principal verde e tema claro e escuro (segue
  o do sistema; o botão troca, e a escolha fica no `localStorage` do navegador). Os ícones vêm do pacote
  `material-icons`, servido pelo próprio app. O gráfico do tempo de resposta é um SVG próprio, com a escala calculada em
  TypeScript.
- **Selo do ambiente:** a barra do app e a página de erro mostram a sigla, "DEV" para `Development` e "PRD" para
  `Production`; outro ambiente aparece com o próprio nome. O Resumo da `/rest` continua com o rótulo completo
  ("Produção (Production)").
- **Estrutura do app:** `src/app` em `core/` (sessão, interceptors, guards, layout, menu e tema), `shared/` (apresentação
  reutilizável) e `features/<area>/`, com rotas lazy por área.
  - A página busca dados por um serviço da própria área; o componente de apresentação só tem inputs e outputs; nenhum
    componente usa `HttpClient` direto; a regra de tela fica em TypeScript puro, testada sem DOM.
  - Componentes standalone, signals para o estado, `OnPush` (o padrão do Angular 22), controle de fluxo nativo e
    `inject()`, sem NgModules nem `any`.
  - Nomes pela regra do C# (negócio em português, papel técnico em inglês: `PainelResumoComponent`, `StatusService`), com
    arquivos em kebab-case. O código sai do Angular CLI quando há gerador.
- **Gate do front-end:** `ng build` e lint sem erros nem warnings, `knip` sem código sem uso e os testes unitários
  (Vitest, o runner padrão do Angular CLI) verdes, junto do `dotnet build` e do `dotnet test`.
- **Sessão para o app:** `GET /bff/sessao`, só com sessão (sem ela, 401 sem redirecionar), devolve o login, os papéis, o
  nome do ambiente do BFF, o intervalo de atualização da `/rest`, o token antiforgery do logout e os links de
  `Observabilidade:Links`: nome e URL para quem tem `hub.admin`; só o nome para os outros, que o menu mostra desabilitados.
  O app carrega a sessão uma vez, na subida. Qualquer 401 leva o navegador ao login, com a volta à mesma página.
- **Sair:** o app envia um formulário (navegação do navegador) `POST /authentication/logout` com o token antiforgery que
  veio em `/bff/sessao`. O BFF encerra o cookie e leva o navegador ao end_session do Keycloak, com o `id_token_hint` só no
  redirecionamento, sem o id token passar pelo JavaScript. Com sessão e sem token antiforgery válido, 400 sem encerrar a
  sessão. Sem sessão no BFF, o formulário vai direto ao end_session do Keycloak, sem id token (o Keycloak pede que o
  usuário confirme).
- **Repasse:** o mesmo do ADR-0038 (YARP e `ApiForwardingTransform`); o app e a tela do Swagger põem o `X-CSRF: 1`, e a
  chamada sem ele recebe 403 sem chegar à Api.
- **Arquivos do app só com sessão:** o `index.html` e os arquivos do build exigem sessão; sem ela, o navegador vai ao
  login. Toda rota do app recebe o mesmo `index.html`: o guard do app mostra "Acesso negado" a quem não tem o papel, e o
  repasse barra os dados com 403. O `index.html` sai com `Cache-Control: no-cache`, e os arquivos com hash no nome, com
  cache de um ano só no navegador (`private`, `immutable`), para um cache compartilhado não entregá-los sem sessão. O
  app e a página de erro saem com `frame-ancestors 'self'`. Só o `/alive`, o login, o logout, os retornos do OIDC e a
  página de erro respondem sem sessão.
- **Página de erro:** HTML do próprio BFF em `/erro`, com o CSS e os ícones embutidos, porque ela aparece quando o app
  nem carrega (o login com o Keycloak fora do ar, por exemplo).
- **Publicação:** o `dotnet publish` do Bff roda `npm ci` e `npm run build` e põe o build do Angular no `wwwroot`
  publicado. O `dotnet build` e o `dotnet test` não precisam de Node.
- **Desenvolvimento:** o AppHost sobe o app com `AddViteApp` (o `ng serve`, com recarga ao salvar) só ao rodar
  localmente, e o BFF repassa a ele, sem o cookie da sessão, tudo o que nenhum endpoint do servidor atende. O navegador
  continua em `https://localhost:7110`. A chave `Spa:UrlDesenvolvimento` só é aceita no `Development`.
- **Continuam do ADR-0038, agora no Bff:**
  - login OIDC (authorization code + PKCE S256) com o client confidencial, sem `offline_access`; sessão num cookie
    `HttpOnly`, `Secure` e `SameSite=Lax`; papéis do `realm_access.roles` do id token;
  - renovação do token pelo `CookieOidcRefresher`, faltando menos de 60 s para o access token vencer, com o id token
    renovado validado e os papéis dele valendo a partir da renovação; a recusa do Keycloak encerra a sessão;
  - `/rest` com o `GET /api/v1/status` a cada 30 s (de 5 s a 10 min) e no "Atualizar agora", com o histórico das últimas
    60 verificações, agora na memória da aba;
  - Swagger pelo Bff em `Development` e em `Production`, só para `hub.admin`, com o "Try it out" completo; só os
    ambientes `Development` e `Production`; `conectores` sem health check;
  - links de observabilidade, com o painel do Aspire já autenticado no dev (`/login?t=`);
  - o Bff não referencia nenhum projeto de `src/`, e o painel do Hangfire (`/hangfire`, papel `hub.admin`) entra nele na
    Fase 4.

## Consequências

**Positivas:**
- o token continua só no servidor, e o login, a renovação, o repasse e o `X-CSRF` já revisados foram reaproveitados;
- sem circuito por aba: nenhuma conexão nem estado de tela no servidor, e o token tem um lugar só para renovar, o cookie;
- o front-end segue o padrão do Angular, com as regras de tela testadas sem DOM e a estrutura pronta para as próximas
  áreas.

**Negativas e riscos:**
- Node e npm entram no desenvolvimento, na publicação e no gate; o CI precisa dos comandos do Angular além dos do
  `dotnet`;
- dois mundos de teste (xUnit e Vitest) e dois de dependências (NuGet e npm), cada um com as suas atualizações;
- a casca do app é a mesma para todo usuário com sessão: a barreira de segurança é o dado, que o repasse protege; o guard
  do app só escolhe a tela;
- sem resposta do Keycloak na renovação, a chamada repassada responde 500 sem chamar a Api, e a `/rest` mostra a Api
  indisponível naquela verificação; a sessão continua, e a chamada seguinte tenta renovar de novo;
- a tela do Swagger continua a página pronta da biblioteca, fora do app;
- duas abas com a mesma sessão renovam com o mesmo refresh token: se o Keycloak ligar a rotação ("Revoke Refresh
  Token"), a segunda recebe `invalid_grant`, e a sessão cai.

## Alternativas consideradas

- Manter o Blazor: nada a refazer, mas um circuito por aba e a renovação do token dentro dele, sem um padrão documentado
  pela Microsoft.
- Angular com o token no navegador (client público com PKCE e chamadas direto à Api): dispensa o BFF, mas deixa o token
  exposto a XSS numa aplicação com dados pessoais.
- Sair por `fetch` (`POST` que devolve `200` com a URL do end_session): o app ficaria numa chamada só, mas o
  `id_token_hint` da URL passaria pelo JavaScript.
- Ícones pelo pacote `material-symbols` (Material Symbols): mais ícones, mas uma fonte de cerca de 4 MB; o
  `material-icons` traz os ícones do visual aprovado numa fonte de 155 kB.
- Uma biblioteca de gráficos: pronta, mas mais uma dependência para um gráfico de linha simples; o SVG próprio reproduz o
  visual aprovado, com a escala testada.
