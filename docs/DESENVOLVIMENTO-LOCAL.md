# Desenvolvimento local

Tudo sobe com o Aspire 17 ([ADR-0032](adr/0032-aspire-17-ambiente-local.md)).

## 1. Pré-requisitos

| Ferramenta | Versão |
|---|---|
| .NET SDK | 10.0 (versão exata no `global.json`) |
| CLI do Aspire | 17.x: `dotnet tool install --global Aspire.Cli` (ou `winget install Microsoft.Aspire`); conferir com `aspire --version` |
| Node.js | 24 (LTS), com o npm que vem junto (11.x), no `PATH`; conferir com `node --version` e `npm --version`. Necessário para o app Angular (`src/IntegrationHub.Web`) e para a publicação do Bff |
| Docker Desktop ou Podman | Recente, em execução |
| Ferramenta do EF Core | `dotnet tool install --global dotnet-ef --version 10.0.16`, a mesma versão do EF Core no `Directory.Packages.props` (`Microsoft.EntityFrameworkCore`); ao atualizar o EF Core, `dotnet tool update --global dotnet-ef --version <versão>` |
| IDE | Visual Studio 2026, Rider ou VS Code com C# Dev Kit (e, para o app Angular, um editor com o Angular Language Service) |
| Salesforce (opcional) | Uma org **Developer Edition** gratuita, para testar contra o Salesforce de verdade ([seção 4](#4-salesforce-no-desenvolvimento)) |

## 2. Rodar

**Na primeira vez**, grave as duas senhas e os dois secrets de client nos User Secrets do AppHost (sem eles, os
parâmetros aparecem como `ValueMissing` no painel e o banco, o Keycloak, a Api e o Bff não sobem):

```powershell
dotnet user-secrets set "Parameters:postgres-senha" "<senha>" --project src/IntegrationHub.AppHost
dotnet user-secrets set "Parameters:keycloak-senha-usuarios-teste" "<senha>" --project src/IntegrationHub.AppHost
dotnet user-secrets set "Parameters:keycloak-segredo-client-web" "<valor longo e aleatório>" --project src/IntegrationHub.AppHost
dotnet user-secrets set "Parameters:keycloak-segredo-client-gestao-usuarios" "<outro valor longo e aleatório>" --project src/IntegrationHub.AppHost
```

- **Secret do client `integrationhub-web`:** qualquer valor longo e aleatório. O AppHost passa o mesmo valor ao Keycloak,
  que cria o client com ele na importação do realm, e ao Bff (`Autenticacao__ClientSecret`).
- **Secret do client `integrationhub-gestao-usuarios`:** outro valor longo e aleatório, da conta de serviço com que a Api
  gerencia os usuários no Keycloak. O AppHost passa o mesmo valor ao Keycloak e à Api
  (`Identidade__Keycloak__ClientSecret`).
- **Trocar a senha dos usuários de teste ou um secret depois:** o Keycloak só importa o realm quando o volume é criado.
  Com o AppHost parado, apague o volume do Keycloak ([seção 9](#9-problemas-comuns)) e suba de novo.
- **O realm mudou** (por exemplo, ao atualizar a branch com os papéis `hub.analista` e `hub.admin`, o client
  `integrationhub-gestao-usuarios` e o e-mail como login): pelo mesmo motivo, com o AppHost parado, apague o volume do
  Keycloak (`integrationhub.apphost-<hash>-keycloak-data`) e suba de novo. Sem isso, o Keycloak continua com o realm
  antigo, e o login pelo e-mail, os papéis novos e a gestão de usuários falham.

**Para subir:**

```powershell
dotnet run --project src/IntegrationHub.AppHost
```

- **O que sobe:** PostgreSQL (com pgAdmin), RabbitMQ, Keycloak e o WireMock (que faz o papel do Salesforce); depois, a
  Api, o Jobs e o app Angular (`integrationhub-web`, o `ng serve`); por último, o Bff (`integrationhub-bff`), que espera
  o Keycloak, a Api e o app.
- **Primeira subida:** antes do `ng serve`, o Aspire roda o `npm install` do app, que baixa as dependências do npm e leva
  alguns minutos; nas subidas seguintes, ele só confere o `node_modules`.
- **Como roda:** o `dotnet run` usa o CLI do Aspire para subir o painel e o orquestrador. Dentro da pasta do AppHost,
  `aspire run` faz o mesmo, e `aspire stop` encerra.
- **Api e banco:** a Api só sobe com o PostgreSQL no ar: na subida, o Wolverine cria o schema `wolverine` e registra o
  processo nele. O AppHost espera o banco (`WaitFor`); sem ele, a Api não sobe. Se o banco cair depois, a Api segue no
  ar, e o `/health` e a `/rest` mostram o erro.
- **Migrations:** na primeira vez, e depois de atualizar a branch, aplique as migrations ([seção 6](#6-migrations)).

| O quê | Endereço |
|---|---|
| Api | `http://localhost:5000` |
| Swagger | `http://localhost:5000/swagger` (tela e JSON sem login, só no `Development`) |
| Health checks | `http://localhost:5000/alive` e `http://localhost:5000/health` (anônimos) |
| Status da aplicação | `http://localhost:5000/api/v1/status` (token com o papel `hub.analista`, que os dois usuários de teste têm) |
| App (Bff) | `https://localhost:7110` (vai para a `/rest`, com login pelo Keycloak; papel `hub.analista`) |
| Usuários (app) | `https://localhost:7110/usuarios` (papel `hub.admin`) |
| Auditoria (app) | `https://localhost:7110/auditoria` (papel `hub.admin`) |
| Swagger do Bff | `https://localhost:7110/swagger` (login com o papel `hub.admin`; o "Try it out" chama a Api com o token do usuário, sem "Authorize") |
| Painel do Hangfire | Fase 4, no Bff (`/hangfire`, papel `hub.admin`) |
| Keycloak | `https://localhost:8080` (HTTPS com o certificado de desenvolvimento, que o CLI do Aspire configura) |
| RabbitMQ (painel de gestão) | Link no dashboard do Aspire |
| Grafana (se ligado) | `http://localhost:3000` |
| Dashboard do Aspire | Endereço exibido no terminal, com o token de login; o "Painel do Aspire" do menu do app já entra no painel, sem pedir o token |

**Entrar no app:** abra `https://localhost:7110`; o Bff leva ao login do Keycloak (em português, com o nome
"IntegrationHub"). Os usuários de teste entram com o **e-mail** (o realm usa o e-mail como login) e a senha gravada em
`Parameters:keycloak-senha-usuarios-teste`:

| Login | Papel | No app |
|---|---|---|
| `admin.teste@integrationhub.local` | `hub.admin` (que inclui o `hub.analista`) | Chega à `/rest` e vê no menu Usuários, Auditoria, o Swagger e os links de observabilidade habilitados |
| `consulta.teste@integrationhub.local` | `hub.analista` | Chega à `/rest`; Usuários, Auditoria, o Swagger e os links aparecem desabilitados, e abrir a `/usuarios` mostra o "Acesso negado" com o papel `hub.admin` |

Os dois existem só no realm do dev. O "Sair" encerra a sessão do Bff e a do Keycloak e volta para o login. Um usuário
criado pela tela de usuários também entra com o e-mail, com a senha temporária que a tela mostra uma única vez.

**App Angular:** o código fica em `src/IntegrationHub.Web`
([CONVENCOES-CODIGO.md](CONVENCOES-CODIGO.md#14-front-end-angular)). Com o AppHost rodando, o `ng serve` recompila a cada
arquivo salvo, e o navegador recarrega sozinho, sempre em `https://localhost:7110`: o Bff repassa ao `ng serve` o que
nenhum endpoint dele atende. Os comandos rodam da raiz do repositório:

```powershell
npm --prefix src/IntegrationHub.Web ci                            # instala o que está no package-lock.json (AppHost parado)
npm --prefix src/IntegrationHub.Web test -- --watch=false         # testes unitários (Vitest)
npm --prefix src/IntegrationHub.Web run lint -- --max-warnings 0  # lint, sem warnings
npm --prefix src/IntegrationHub.Web run knip                      # código, exports e dependências sem uso
npm --prefix src/IntegrationHub.Web run build                     # build de produção em dist/integrationhub-web/browser
npm --prefix src/IntegrationHub.Web run ng -- generate component features/<area>/componentes/<nome>
```

O `dotnet build` e o `dotnet test` não precisam de Node; o `dotnet publish` do Bff roda o `npm ci` e o build do app.

## 3. AppHost

`src/IntegrationHub.AppHost/Program.cs`, um projeto `Microsoft.NET.Sdk` comum com os pacotes do Aspire
([ADR-0032](adr/0032-aspire-17-ambiente-local.md)):

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var senhaPostgres = builder.AddParameter("postgres-senha", secret: true);
var senhaUsuariosTeste = builder.AddParameter("keycloak-senha-usuarios-teste", secret: true);
var segredoClientWeb = builder.AddParameter("keycloak-segredo-client-web", secret: true);
var segredoClientGestaoUsuarios = builder.AddParameter("keycloak-segredo-client-gestao-usuarios", secret: true);

var postgres = builder.AddPostgres("postgres", password: senhaPostgres)
    .WithImageTag("18.6")
    .WithHostPort(5432)
    .WithDataVolume()
    .WithPgAdmin(pgAdmin => pgAdmin.WithImageTag("9.19.0"));
var banco = postgres.AddDatabase("integrationhub-db", "integrationhub");

var rabbitMq = builder.AddRabbitMQ("rabbitmq")
    .WithManagementPlugin()
    .WithImageTag("4.4-management")
    .WithDataVolume();

// O realm usa ${SENHA_USUARIOS_TESTE} como senha dos usuários de teste, ${SEGREDO_CLIENT_WEB} como secret do client
// integrationhub-web e ${SEGREDO_CLIENT_GESTAO_USUARIOS} como secret do client integrationhub-gestao-usuarios.
var keycloak = builder.AddKeycloak("keycloak", 8080)
    .WithImageTag("26.8")
    .WithDataVolume()
    .WithRealmImport("./Realms")
    .WithEnvironment("SENHA_USUARIOS_TESTE", senhaUsuariosTeste)
    .WithEnvironment("SEGREDO_CLIENT_WEB", segredoClientWeb)
    .WithEnvironment("SEGREDO_CLIENT_GESTAO_USUARIOS", segredoClientGestaoUsuarios);

var api = builder.AddDotnetProject("integrationhub-api", "../IntegrationHub.Api/IntegrationHub.Api.csproj")
    .WithReference(banco).WaitFor(banco)
    .WithReference(rabbitMq).WaitFor(rabbitMq)
    .WithReference(keycloak).WaitFor(keycloak)
    // O endpoint principal do Keycloak se chama http, mas sobe em HTTPS com o certificado de desenvolvimento.
    .WithEnvironment("Autenticacao__Authority", ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/integrationhub"))
    .WithEnvironment("Autenticacao__Audience", "integrationhub-api")
    // A gestão de usuários pede o token e chama a Admin API pelo mesmo endereço: a audiência da Admin API depende dele.
    .WithEnvironment("Identidade__Keycloak__UrlBase", keycloak.GetEndpoint("http"))
    .WithEnvironment("Identidade__Keycloak__ClientSecret", segredoClientGestaoUsuarios)
    .WithExternalHttpEndpoints();

// A porta https fixa (7110) vem do launchSettings do BFF: é a que o realm aceita na volta do login e da saída.
var bff = builder.AddDotnetProject("integrationhub-bff", "../IntegrationHub.Bff/IntegrationHub.Bff.csproj")
    .WaitFor(keycloak)
    .WaitFor(api)
    .WithEnvironment("Autenticacao__Authority", ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/integrationhub"))
    .WithEnvironment("Autenticacao__ClientId", "integrationhub-web")
    .WithEnvironment("Autenticacao__ClientSecret", segredoClientWeb)
    .WithEnvironment("Api__UrlBase", api.GetEndpoint("http"))
    .WithExternalHttpEndpoints();

// O link "Painel do Aspire" do app já entra no painel: é a URL de login com o token que o Aspire gerou nesta subida. Ele
// só chega ao app pelo BFF, depois do login; fora dele, o painel continua pedindo o token.
var urlPainel = builder.Configuration["ASPNETCORE_URLS"]?.Split(';')
    .FirstOrDefault(url => url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
if (urlPainel is not null && builder.Configuration["AppHost:BrowserToken"] is { Length: > 0 } tokenPainel)
    bff.WithEnvironment("Observabilidade__Links__0__Nome", "Painel do Aspire")
        .WithEnvironment("Observabilidade__Links__0__Url", $"{urlPainel.TrimEnd('/')}/login?t={Uri.EscapeDataString(tokenPainel)}");

// O app Angular em modo de desenvolvimento (ng serve, que usa o Vite por dentro, com recarga ao salvar). O Aspire escolhe
// a porta e o BFF repassa para ele o que não atende; o navegador continua no endereço do BFF. Na publicação o build do
// Angular vai dentro do BFF, então o recurso só existe ao rodar localmente.
if (builder.ExecutionContext.IsRunMode)
{
    var web = builder.AddViteApp("integrationhub-web", "../IntegrationHub.Web", "start")
        .WithHttpHealthCheck("/");

    bff.WaitFor(web)
        .WithEnvironment("Spa__UrlDesenvolvimento", web.GetEndpoint("http"));
}

var jobs = builder.AddDotnetProject("integrationhub-jobs", "../IntegrationHub.Jobs/IntegrationHub.Jobs.csproj")
    .WithReference(banco).WaitFor(banco)
    .WithReference(rabbitMq).WaitFor(rabbitMq);

if (builder.Configuration.GetValue("Salesforce:UsarWireMock", defaultValue: true))
{
    var wiremock = builder.AddContainer("wiremock", "wiremock/wiremock", "3.13.2")
        .WithBindMount("./WireMock", "/home/wiremock")
        .WithHttpEndpoint(targetPort: 8080, name: "http");

    foreach (var projeto in new[] { api, jobs })
        projeto.WaitFor(wiremock)
            .WithEnvironment("Conectores__Salesforce__UrlDoDominio", wiremock.GetEndpoint("http"))
            .WithEnvironment("Conectores__Salesforce__ClientId", "wiremock")
            .WithEnvironment("Conectores__Salesforce__ClientSecret", "wiremock");
}

builder.Build().Run();
```

**Observações:**
- **Porta da Api:** a 5000 vem do `launchSettings.json` da Api.
- **PostgreSQL:** porta e senha fixas, para a connection string servir nos comandos do `dotnet ef`. A senha fica nos User
  Secrets do AppHost ([seção 2](#2-rodar)).
- **Usuários de teste do Keycloak:** a senha vem do parâmetro `keycloak-senha-usuarios-teste` e chega ao realm pela
  variável `SENHA_USUARIOS_TESTE`; nenhuma senha fica no arquivo do realm, que é versionado.
- **Autenticação da Api:** o AppHost passa `Autenticacao__Authority` (a URL do realm `integrationhub`, em HTTPS) e
  `Autenticacao__Audience` (`integrationhub-api`); a Api não tem essas chaves nos `appsettings`.
- **Gestão de usuários na Api:** o AppHost passa `Identidade__Keycloak__UrlBase` (o endereço do Keycloak: a Api pede o
  token e chama a Admin API por ele, e a audiência da Admin API depende dele) e `Identidade__Keycloak__ClientSecret` (o
  parâmetro `keycloak-segredo-client-gestao-usuarios`, que o Keycloak recebe como `SEGREDO_CLIENT_GESTAO_USUARIOS`).
  `Realm` e `ClientId` ficam no `appsettings.json` da Api. Sem `UrlBase` ou `ClientSecret`, a Api não sobe: as opções
  são validadas na subida.
- **Bff:** o AppHost passa `Autenticacao__Authority`, `Autenticacao__ClientId` (`integrationhub-web`),
  `Autenticacao__ClientSecret` (o parâmetro `keycloak-segredo-client-web`) e `Api__UrlBase` (o endpoint da Api). A porta
  `https://localhost:7110` vem do `launchSettings.json` do Bff e é fixa: o realm só aceita esse endereço na volta do
  login e da saída.
- **App Angular:** o `AddViteApp` (o `ng serve` usa o Vite por dentro) só existe ao rodar localmente (`IsRunMode`). O
  Aspire escolhe a porta, roda o `npm install` antes da primeira subida e confere o app pelo health check em `/`; o Bff
  espera o app e recebe o endereço dele em `Spa__UrlDesenvolvimento`, que só é aceito no `Development`. Na publicação o
  recurso não existe: o build do Angular vai dentro do Bff.
- **Painel do Aspire já autenticado:** o AppHost também passa ao Bff `Observabilidade__Links__0__Nome` e
  `Observabilidade__Links__0__Url`, com a URL de login do painel e o token desta subida: o primeiro endereço `https` do
  `ASPNETCORE_URLS` do AppHost (o `launchSettings.json` dele) e o `AppHost:BrowserToken`, que o Aspire gera a cada
  subida quando não há um configurado. O link do menu já entra no painel. O `appsettings.Development.json` do Bff
  continua com o link sem token, para quem roda o Bff sem o AppHost; nenhum token vai para arquivo versionado.
- **Tags das imagens:** fixas no código; a lista está em [ESTRUTURA-SOLUCAO.md](ESTRUTURA-SOLUCAO.md#5-aspire).

- **Grafana local (opcional):** para usar os painéis do Grafana no dev, acrescente o container `grafana/otel-lgtm`
  (portas 3000, 4317 e 4318) e aponte `OTEL_EXPORTER_OTLP_ENDPOINT` da Api, do Jobs e do Bff para ele
  ([OBSERVABILIDADE.md](OBSERVABILIDADE.md#8-ambientes)).

## 4. Salesforce no desenvolvimento

Há dois jeitos, escolhidos pela chave `Salesforce:UsarWireMock` do AppHost:

| Modo | Quando usar | Custo |
|---|---|---|
| **WireMock** (padrão) | Dia a dia, testes de integração, sem internet | Nenhum: respostas gravadas, sem cota |
| **Org Developer Edition** | Validar SOQL, permissões, Bulk API e limites de verdade | Gratuito, com 15 mil chamadas à API por 24 h |

### WireMock

As respostas simuladas ficam em `src/IntegrationHub.AppHost/WireMock/mappings/`, um arquivo por chamada, gravadas da
org de desenvolvimento (dados fictícios, sem token, Consumer Key, Consumer Secret ou domínio reais):

| Arquivo | Simula |
|---|---|
| `salesforce-token.json` | `POST /services/oauth2/token`, com token falso e `instance_url` igual ao endereço do WireMock |
| `salesforce-query-account.json`, `-contact`, `-opportunity`, `-lead` | `GET /services/data/*/query` e `/queryAll` com `FROM <Objeto>` no SOQL |
| `salesforce-sobjects-204.json` | `PATCH /sobjects/<Objeto>/{id}` com sucesso (qualquer Id) |
| `salesforce-sobjects-404.json` | O mesmo `PATCH` para o Id `003gL00001ZZZZZQA5`, que nunca existiu: 404 `INVALID_CROSS_REFERENCE_KEY`. Outro Id qualquer cai no 204 |
| `salesforce-sobjects-400.json` | O mesmo `PATCH` com `AccountNumber` no corpo: 400 `INVALID_FIELD_FOR_INSERT_UPDATE` |
| `salesforce-collections.json` | `PATCH /composite/sobjects` com 3 registros e falha só no segundo |
| `salesforce-bulk-criar`, `-enviar`, `-fechar`, `-abortar`, `-consultar` | Ciclo do job em `/jobs/ingest` (fechar e abortar casados pelo `state` do corpo) |
| `salesforce-bulk-failedresults.json`, `-unprocessedrecords.json` | CSV de falhas de um job concluído e de não processados de um job `Failed` |

- **Casar a consulta pelo SOQL:** `urlPathPattern` (não `url`) com `queryParameters.q` e `matches` com o nome do
  objeto fechado, por exemplo `"queryParameters": { "q": { "matches": ".*FROM Account(\\s.*)?" } }`. Com `contains`,
  `FROM AccountContactRelation` cairia no mapeamento de `Account`. Objeto sem mapeamento responde 404, e consulta com
  subconsulta recebe os registros do objeto de fora, sem os filhos.
- **Respostas com dados do pedido:** *response templating* só no mapeamento que precisa
  (`"transformers": ["response-template"]` e `{{request.baseUrl}}` no token), sem ligar o modo global do container.
- **Ordem de escolha:** os mapeamentos mais específicos (Id que não existe, corpo com `AccountNumber`) têm `priority`
  menor que o de sucesso, que pega o resto.
- **Reaproveitamento:** as mesmas respostas servem aos testes de conector e de integração ([TESTES.md](TESTES.md)).

### Org Developer Edition

1. **Criar a org:** cadastro gratuito em `developer.salesforce.com/signup`. O endereço da org aparece em
   *Setup → My Domain* ("Current My Domain URL", algo como `https://<nome>.develop.my.salesforce.com`); é ele que vai
   em `UrlDoDominio`. Se a org vier sem registros de exemplo, crie algumas contas, contatos, oportunidades e leads
   fictícios. Com as listas de país e estado ligadas (o padrão), o endereço é gravado por `BillingCountryCode` e
   `BillingStateCode` (`BR`, `PR`); o nome do país em `BillingCountry` é recusado.
2. **Usuário de integração:** em *Setup → Users*, crie um usuário com a licença *Salesforce Integration* e o perfil
   *Minimum Access - API Only Integrations*. A Developer Edition traz **uma** licença Salesforce Integration e uma
   licença de conjunto de permissões *Salesforce API Integration*.
   - O perfil já traz `API Enabled`.
   - Atribua ao usuário a licença de conjunto de permissões *Salesforce API Integration* e crie o *Permission Set* com
     essa licença, com as permissões de [SEGURANCA.md](SEGURANCA.md#4-acesso-ao-salesforce). Essa licença não aceita
     `API Enabled` no conjunto, e nem precisa.
   - Campos obrigatórios (`Name`, `StageName`, `CloseDate`, `Company`, `Status`) não têm permissão por campo: valem as do
     objeto. O endereço é liberado pelo campo composto `Account.BillingAddress`, não por cidade, estado e país.
3. **External Client App:** em *Setup → External Client App Manager → New External Client App*:
   - habilite OAuth com o escopo `api` e marque **Habilitar fluxo de credenciais do cliente**;
   - depois de criar, na aba *Políticas*, marque o fluxo de novo e informe o usuário de integração em
     **Executar como (nome de usuário)**;
   - em *Configurações → Configurações do OAuth → Chave e segredo do consumidor* (pede um código enviado por e-mail),
     copie o *Consumer Key* e o *Consumer Secret*.
4. **Segredos** (na Api e no Jobs, que já têm `UserSecretsId`):

```powershell
foreach ($projeto in "src/IntegrationHub.Api", "src/IntegrationHub.Jobs") {
  dotnet user-secrets set "Conectores:Salesforce:UrlDoDominio" "<Current My Domain URL>/" --project $projeto
  dotnet user-secrets set "Conectores:Salesforce:ClientId" "<consumer key>" --project $projeto
  dotnet user-secrets set "Conectores:Salesforce:ClientSecret" "<consumer secret>" --project $projeto
}
dotnet user-secrets set "Salesforce:UsarWireMock" "false" --project src/IntegrationHub.AppHost
```

**Cuidados com a org de desenvolvimento:**
- **Cota de 15 mil chamadas por 24 h:** um sincronismo agendado a cada 15 min com três objetos gasta perto de 300
  chamadas por dia; os testes automáticos usam sempre o WireMock.
- **Inatividade:** org Developer Edition sem login por **45 dias** é excluída. Entre na org de vez em quando.
- **Concorrência:** a Developer Edition aceita só 5 requisições longas (20 s ou mais) ao mesmo tempo.
- **Dados:** é uma org só para desenvolvimento. Nunca coloque dados reais de clientes nela.

## 5. Token para testar no Swagger

```powershell
curl -X POST https://localhost:8080/realms/integrationhub/protocol/openid-connect/token `
  -d "client_id=integrationhub-dev" -d "grant_type=password" `
  -d "username=admin.teste@integrationhub.local" -d "password=<keycloak-senha-usuarios-teste>"
```

- **Senha:** a que você gravou em `Parameters:keycloak-senha-usuarios-teste` ([seção 2](#2-rodar)). O
  `admin.teste@integrationhub.local` tem o `hub.admin`, que inclui o `hub.analista`; o
  `consulta.teste@integrationhub.local` usa a mesma senha e só tem o `hub.analista` (bom para conferir o 403 em usuários
  e auditoria).
- **Conferir a base:** `GET /api/v1/status` com o token de qualquer um dos dois responde 200 com PostgreSQL, RabbitMQ e
  Keycloak `Conectado`.
- **No Swagger:** clique em "Authorize" e cole o `access_token`.

## 6. Migrations

**A aplicação nunca aplica migration na subida.** Só por comando `dotnet ef`, com o projeto `Persistence`
([ADR-0027](adr/0027-migrations-por-comando.md)).

**Migrations de hoje:** `CriarTabelaRegistrosAuditoria`, que cria a tabela `integrationhub.registros_auditoria` da
auditoria, e `AlargarNomesRegistrosAuditoria`, que alarga os nomes e o e-mail dela ao máximo do Keycloak. Sem a tabela
no banco local, a Api sobe, mas cada ação na tela de usuários responde 500 ao gravar a auditoria (a mudança no Keycloak
já aconteceu), e a tela de auditoria mostra erro.

**Criar:**

```powershell
dotnet ef migrations add <NomeDaMigration> `
  --project src/IntegrationHub.Persistence `
  --startup-project src/IntegrationHub.Api `
  --context IntegrationHubDbContext `
  --output-dir Migrations
```

**Aplicar no banco local:**

```powershell
dotnet ef database update `
  --project src/IntegrationHub.Persistence `
  --startup-project src/IntegrationHub.Api `
  --context IntegrationHubDbContext `
  --connection "Host=localhost;Port=5432;Database=integrationhub;Username=postgres;Password=<senha do AppHost>"
```

**Gerar o script para outros ambientes:**

```powershell
dotnet ef migrations script --idempotent `
  --project src/IntegrationHub.Persistence `
  --startup-project src/IntegrationHub.Api `
  --context IntegrationHubDbContext `
  --output artifacts/migrations/integrationhub.sql
```

| Ambiente | Quem aplica |
|---|---|
| Desenvolvimento | O desenvolvedor, com `dotnet ef database update` |
| Testes de integração | A fixture do teste, no container descartável |
| Demais ambientes | O pipeline, com o script idempotente revisado e aprovado |

- **Versão da ferramenta:** o `dotnet-ef` na mesma versão do EF Core do projeto (10.0.16 hoje,
  [seção 1](#1-pré-requisitos)).
- **Código gerado:** a migration, o `.Designer.cs` e o `IntegrationHubDbContextModelSnapshot.cs` saem do comando e não são
  editados à mão. Revise o SQL com `dotnet ef migrations script` antes do commit.

**Tabelas das bibliotecas:** o schema `wolverine` é criado pelo Wolverine na subida da Api, e o `hangfire`, pelo
Hangfire, quando ele entrar; as filas do RabbitMQ, pelo Wolverine, quando as filas entrarem. Nada disso é migration do
EF Core.

## 7. Segredos locais

A Api não tem segredo próprio no dev: a connection string, o RabbitMQ, a autoridade do Keycloak e o secret da conta de
serviço da gestão de usuários (parâmetro `keycloak-segredo-client-gestao-usuarios`) chegam pelo AppHost, e as senhas do
PostgreSQL e dos usuários de teste são parâmetros do AppHost ([seção 2](#2-rodar)). Os User Secrets da Api só recebem o
`Bootstrap:*` para testar o primeiro administrador ([seção 8](#primeiro-administrador)). O Bff também não: o secret do
client `integrationhub-web` é o parâmetro `keycloak-segredo-client-web` do AppHost. O app Angular não tem segredo.

As credenciais do Salesforce só são necessárias no modo org Developer Edition ([seção 4](#org-developer-edition)). A
Api e o Jobs chamam o Salesforce, então os dois precisam delas.

## 8. Testar os fluxos

### Gestão de usuários

Pelo app, com o `admin.teste@integrationhub.local`: em "Usuários", crie um usuário com o perfil Analista e copie a senha
temporária (ela aparece uma única vez); numa janela anônima, entre com o e-mail dele e essa senha, e o Keycloak pede a
senha nova. De volta ao administrador, troque o perfil, desative, reative, redefina a senha e exclua; cada ação aparece
em "Auditoria", com o resultado. Tentar desativar o próprio `admin.teste@integrationhub.local` mostra a recusa.

Pela Api, com o token de um `hub.admin` ([seção 5](#5-token-para-testar-no-swagger)) em `$token`:

```powershell
# Lista os usuários cujo nome ou e-mail contém "teste"
curl "http://localhost:5000/api/v1/usuarios?busca=teste" -H "Authorization: Bearer $token"

# Cria um usuário com o perfil Analista; a resposta traz a senha temporária, uma única vez
curl -i -X POST http://localhost:5000/api/v1/usuarios `
  -H "Authorization: Bearer $token" -H "Content-Type: application/json" `
  -d '{"nome":"Ana","sobrenome":"Teste","email":"ana.teste@integrationhub.local","perfil":"Analista"}'

# Auditoria dos últimos 7 dias
curl http://localhost:5000/api/v1/auditoria -H "Authorization: Bearer $token"
```

Com o token do `consulta.teste@integrationhub.local`, as mesmas chamadas respondem 403.

### Primeiro administrador

Na subida, se nenhum usuário ativo do realm tiver o `hub.admin` direto, a Api cria o administrador da configuração. No
dev, o `admin.teste@integrationhub.local` já é administrador, então nada acontece. Para testar:

1. Grave nos User Secrets da Api o `Bootstrap:EmailAdministrador` e a `Bootstrap:SenhaTemporaria`:

   ```powershell
   dotnet user-secrets set "Bootstrap:EmailAdministrador" "primeiro.admin@integrationhub.local" --project src/IntegrationHub.Api
   dotnet user-secrets set "Bootstrap:SenhaTemporaria" "<senha temporária>" --project src/IntegrationHub.Api
   ```

2. Com o AppHost no ar, tire o `hub.admin` do `admin.teste@integrationhub.local` no console de administração do Keycloak
   (`https://localhost:8080`, realm `integrationhub`); a tela de usuários do app não deixa, porque ele é o último
   administrador ativo.
3. Reinicie o recurso `integrationhub-api` no painel do Aspire. Na subida, a Api cria o usuário ativo, com o perfil
   Administrador e a senha temporária; se o e-mail já existir, devolve o perfil Administrador e reativa, sem trocar a
   senha. O log mostra "Administrador inicial criado (id ...)", e a auditoria, a ação com o autor "Sistema (subida)".
4. Entre com o e-mail e a senha temporária: o Keycloak pede a senha nova e, como o usuário nasce sem nome, também o
   nome e o sobrenome ("Atualizar Informações da Conta") antes de chegar ao app.
5. Ao terminar, devolva o `hub.admin` ao `admin.teste@integrationhub.local` e apague as chaves
   (`dotnet user-secrets remove "Bootstrap:EmailAdministrador" --project src/IntegrationHub.Api`, e o mesmo para a
   `Bootstrap:SenhaTemporaria`).

- **Configuração vazia:** sem administrador ativo e com uma das chaves vazia, a Api só registra um `Warning` com o nome
  da chave, nunca o valor, e sobe.
- **Keycloak fora na subida:** a Api tenta de novo quatro vezes, com espera crescente; esgotadas, registra um `Warning`
  e segue no ar. A subida seguinte tenta de novo.

### Integrações (Fases 2 a 4)

Quando as rotas das integrações existirem, com o token da [seção 5](#5-token-para-testar-no-swagger) em `$token`:

```powershell
# Dispara o sincronismo das contas e mostra o Location da execução
curl -i -X POST http://localhost:5000/api/v1/contas/sincronizacoes -H "Authorization: Bearer $token"

# Acompanha a execução
curl http://localhost:5000/api/v1/sincronizacoes/<id> -H "Authorization: Bearer $token"

# Consulta a cópia local
curl "http://localhost:5000/api/v1/contas?nome=Acme" -H "Authorization: Bearer $token"

# Envia um lote de atualização de contatos pelo sObject Collections (até 2.000)
curl -i -X POST http://localhost:5000/api/v1/contatos/atualizacoes-em-lote `
  -H "Authorization: Bearer $token" -H "Content-Type: application/json" `
  -d '[{"idCrm":"003Xx00000AbCdEFGH","campos":{"cargo":"Gerente de Compras"}}]'

# Envia o mesmo lote pelo Bulk API 2.0 (até 10.000), acompanhado a cada minuto
curl -i -X POST http://localhost:5000/api/v1/contatos/atualizacoes-em-massa `
  -H "Authorization: Bearer $token" -H "Content-Type: application/json" `
  -d '[{"idCrm":"003Xx00000AbCdEFGH","campos":{"cargo":"Gerente de Compras"}}]'

# Atualiza um contato na hora
curl -i -X PATCH http://localhost:5000/api/v1/contatos/003Xx00000AbCdEFGH `
  -H "Authorization: Bearer $token" -H "Content-Type: application/json" -d '{"cargo":"Diretora"}'

# Sincronização completa das contas
curl -i -X POST "http://localhost:5000/api/v1/contas/sincronizacoes?completa=true" -H "Authorization: Bearer $token"

# Exporta as contas e baixa o arquivo quando estiver Concluida
curl -i -X POST "http://localhost:5000/api/v1/contas/exportacoes?setor=Manufacturing" -H "Authorization: Bearer $token"
curl -o contas.csv http://localhost:5000/api/v1/exportacoes/<id>/arquivo -H "Authorization: Bearer $token"
```

- **Sincronismo agendado e acompanhamento dos lotes:** rodam sozinhos no Jobs. Para não esperar, use "Trigger now" no
  painel do Hangfire.
- **Filas:** o painel do RabbitMQ mostra as cinco filas e as filas `-erros`.

## 9. Problemas comuns

| Sintoma | Causa provável |
|---|---|
| 401 com token válido | Falta o Audience Mapper ou o `Authority` difere do `iss` do token |
| `invalid_client` ou `invalid_grant` ao pedir o token do Salesforce | Consumer Key ou Secret errados, ou o fluxo Client Credentials sem o usuário de integração configurado |
| 401 do Salesforce mesmo depois de renovar o token | Usuário de integração sem `API Enabled`, ou app sem o escopo `api` |
| `REQUEST_LIMIT_EXCEEDED` | Cota diária da org esgotada; volte ao WireMock até a janela de 24 h liberar |
| 409 ao sincronizar | Já há uma execução em andamento do objeto; acompanhe pelo `Location` anterior |
| Execução parada em `EmAndamento` | O Jobs não está rodando, ou a mensagem foi para a DLQ; depois de 30 min a próxima execução a encerra |
| Lote parado em `Recebida` ou `EnviadaAoCrm` | O Jobs não está rodando (ele consome a fila e executa o job de acompanhamento) |
| 503 nas consultas de leads, casos ou produtos | WireMock sem a resposta configurada, ou org fora do ar |
| Erro de tabela inexistente | Migrations não aplicadas |
| Job recorrente não aparece | O Jobs registra os recorrentes na subida; confira se ele iniciou |
| Mudança no realm do Keycloak não aparece (por exemplo, o login pelo e-mail recusado, ou o "Acesso negado" na `/rest` porque o papel `hub.analista` não existe) | O Keycloak pula a importação quando o realm já existe. Com o AppHost parado, apague o volume do Keycloak (`docker volume ls` mostra o nome, `integrationhub.apphost-<hash>-keycloak-data`; `docker volume rm <nome>`) e suba de novo |
| 500 ao abrir Usuários, com "O Keycloak recusou a credencial da gestão de usuários" no log da Api | Volume do Keycloak criado antes do client `integrationhub-gestao-usuarios`, ou com outro valor de `keycloak-segredo-client-gestao-usuarios`. Apague o volume do Keycloak (linha acima) e suba de novo |
| 503 na tela de usuários ("Não foi possível falar com o Keycloak") | Keycloak fora do ar, reiniciando ou lento: confira o recurso `keycloak` no painel do Aspire |
| A Api não sobe, com erro de validação de `Identidade:Keycloak` no log | Falta o parâmetro `keycloak-segredo-client-gestao-usuarios` nos User Secrets do AppHost ([seção 2](#2-rodar)) |
| A Api não sobe, com erro de conexão com o PostgreSQL | A Api depende do banco na subida (o Wolverine cria o schema `wolverine`): confira o recurso `postgres` no painel do Aspire |
| 500 numa ação de usuário, com a tabela `registros_auditoria` inexistente no log | Migration `CriarTabelaRegistrosAuditoria` não aplicada no banco local ([seção 6](#6-migrations)); a mudança no Keycloak já aconteceu |
| `dotnet ef` avisa que as ferramentas são mais antigas que o runtime, ou falha ao gerar a migration | `dotnet-ef` numa versão diferente do EF Core do projeto: `dotnet tool update --global dotnet-ef --version 10.0.16` |
| Login termina em erro do Keycloak (`invalid_client`, `unauthorized_client` ou "Invalid redirect uri") | Volume do Keycloak criado antes do client confidencial `integrationhub-web`, ou com outro valor de `keycloak-segredo-client-web`; ou o Bff fora da porta 7110. Apague o volume do Keycloak (linha acima) e suba pelo AppHost |
| Login cai numa exceção ao ler a configuração do Keycloak | Keycloak fora do ar ou reiniciando: confira o recurso `keycloak` no painel do Aspire. Fora do `Development`, a mesma falha mostra a página de erro com o código de rastreio |
| Parâmetros `ValueMissing` no painel, mesmo com os User Secrets gravados | O AppHost subiu fora do ambiente `Development` (falta o `Properties/launchSettings.json` dele), e os User Secrets só são lidos em `Development` |
| RabbitMQ `Unhealthy`, com `user 'guest' - invalid credentials` no log | O volume foi criado com outra senha gerada (por exemplo, numa subida fora de `Development`, que não grava a senha). Apague o volume do RabbitMQ no dev; a senha gerada fica guardada (`aspire secret list`) |
| `http://localhost:8080` corta a conexão | O Keycloak sobe em HTTPS: use `https://localhost:8080` |
| Fuso `America/Sao_Paulo` não encontrado | Imagem sem ICU ou com `InvariantGlobalization` ligado |
| Campo novo vazio nos registros antigos | Falta rodar a sincronização completa (`?completa=true`) |
| Recurso `integrationhub-web` com erro no painel do Aspire, e o Bff esperando por ele | Node.js 24 ou npm fora do `PATH`, ou o `npm install` falhou; o log do recurso no painel mostra o erro |
| `npm warn allow-scripts` no `npm ci` ou na primeira subida do AppHost (esbuild, lmdb, msgpackr-extract) | É o npm 11 avisando que bloqueou os scripts de instalação desses pacotes até serem aprovados. O app não depende deles: build, testes e lint funcionam assim. Não precisa aprovar |
| Pastas que não deviam existir depois de atualizar a branch da renomeação (o Web em C# virou o Bff, e o app Angular virou o `IntegrationHub.Web`) | O Git não apaga arquivos ignorados (`node_modules`, `dist`, `bin`, `obj`). Com o AppHost parado, apague `src/IntegrationHub.Web.Client`, as pastas `bin` e `obj` que sobraram em `src/IntegrationHub.Web` e a pasta `tests/IntegrationHub.Web.Tests` |
| `dotnet build` falha com arquivo em uso | O AppHost rodando trava as DLLs: pare o AppHost antes do build |

## 10. Referências

| Tema | Link oficial |
|---|---|
| Node.js | [Versões e LTS](https://nodejs.org/en/about/previous-releases) |
| Aspire | [What is Aspire?](https://aspire.dev/get-started/what-is-aspire/), [AppHost](https://aspire.dev/get-started/app-host/), [parâmetros e segredos](https://aspire.dev/fundamentals/external-parameters/), [volumes](https://aspire.dev/fundamentals/persist-data-volumes/), [CLI](https://aspire.dev/get-started/install-cli/), [novidades do 17](https://aspire.dev/whats-new/aspire-17/) |
| Integrações do Aspire | [PostgreSQL](https://aspire.dev/integrations/databases/postgres/postgres-host/) (fixe a tag da imagem antes do `WithDataVolume`), [RabbitMQ](https://aspire.dev/integrations/messaging/rabbitmq/rabbitmq-host/), [Keycloak](https://aspire.dev/integrations/security/keycloak/) (ainda em preview), [JavaScript](https://aspire.dev/integrations/frameworks/javascript/) (`AddViteApp`) |
| Keycloak | [Importing and Exporting Realms](https://www.keycloak.org/server/importExport) |
| WireMock | [Docker](https://wiremock.org/docs/standalone/docker/), [Request matching](https://wiremock.org/docs/request-matching/), [Response templating](https://wiremock.org/docs/response-templating/) |
| EF Core | [Ferramentas da CLI](https://learn.microsoft.com/ef/core/cli/dotnet), [Applying migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying) |
| User Secrets | [Safe storage of app secrets in development](https://learn.microsoft.com/aspnet/core/security/app-secrets?view=aspnetcore-10.0) |
| Salesforce | [Developer Edition](https://developer.salesforce.com/signup), [expiração da Developer Edition](https://help.salesforce.com/s/articleView?id=xcloud.admin_de_org_expiration.htm&type=5), [Trailhead: API Basics](https://trailhead.salesforce.com/content/learn/modules/api_basics) |
