# ADR-0035: Página de status e acesso administrativo

- **Status:** Aceita; o Swagger por ambiente foi substituído pelo [ADR-0038](0038-projeto-web-administrativo.md) (sem `Staging`: a tela anônima da Api só no `Development`; a tela do projeto Web, com `hub.admin`, em `Development` e `Production`; em `Production`, a Api serve só o JSON, com `hub.admin`), que também complementa o projeto Web (Interactive Server, client confidencial, repasse do Swagger, painel do Hangfire na Fase 4) e troca o Salesforce nas dependências do status pela lista de conectores, sem health check; o projeto Web deixou de ser Blazor: o front-end é o app Angular `IntegrationHub.Web`, e o host com o login, a sessão e o repasse é o `IntegrationHub.Bff`, pelo [ADR-0040](0040-front-end-angular-com-bff.md); a `/rest` e o `GET /api/v1/status` passaram ao `hub.analista`, e o `hub.admin` virou composto, pelo [ADR-0041](0041-gestao-de-usuarios-papeis-e-auditoria.md)
- **Data:** 2026-12-09

## Contexto

O time quer uma página que mostre o estado da Api: nome e ambiente da aplicação, versão e data da versão, situação do
banco e das demais dependências, com um link para o Swagger. A página, o Swagger e o painel do Hangfire mostram detalhes
internos e só podem abrir para quem administra o hub.

Até aqui, o [ADR-0013](0013-swagger-e-versionamento.md) deixava o Swagger aberto em desenvolvimento e homologação, o
[ADR-0008](0008-hangfire-para-trabalho-por-horario.md) protegia o painel do Hangfire com autenticação Basic na Api, e o
[ADR-0015](0015-keycloak-oidc.md) só tinha os papéis `crm.*`, que dão acesso aos dados.

## Decisão

- **Papel `hub.admin`** no realm `integrationhub`, separado dos papéis `crm.*`:
  - dá acesso ao status, ao Swagger e ao painel do Hangfire;
  - não dá acesso aos dados do CRM.
- **`GET /api/v1/status`** na Api, com a policy `HubAdmin`:
  - devolve aplicação, ambiente, versão informacional (com o commit), data e hora UTC do build;
  - lista as dependências (PostgreSQL, RabbitMQ e Keycloak), cada uma com `situacao` (`Conectado` ou `Erro`) e tempo de
    resposta;
  - dependência com falha vira `Erro` sem mensagem de exceção nem connection string, e o endpoint continua respondendo 200;
  - a lista cresce a cada fase (o Salesforce entra com o conector).
- **Health checks anônimos:** `/alive` (o processo está de pé) e `/health` (as dependências respondem) devolvem só
  `Healthy` ou `Unhealthy`, sem detalhes.
- **Swagger por ambiente:**
  - `Development`: tela `/swagger` e JSON sem login, para o desenvolvimento local;
  - `Staging`: só o JSON, para quem tem o papel `hub.admin`; a tela sai da Api e passa para o projeto Web;
  - `Production`: nada.
- **Projeto Web** (`IntegrationHub.Web`, Blazor, terceiro processo), numa funcionalidade própria depois da base da
  Fase 1:
  - página `/rest` com os dados do `/api/v1/status` e o link do Swagger (fora de produção);
  - login OIDC pelo Keycloak, com o papel `hub.admin`;
  - a tela do Swagger passa a ser servida pelo Web, que chama o JSON da Api com o token do usuário;
  - hospeda o painel do Hangfire, ligado ao armazenamento do Hangfire, sem servidor de jobs e com usuário de banco
    restrito ao schema `hangfire`. A autenticação Basic do painel na Api deixa de existir.

## Consequências

**Positivas:**
- um login só (Keycloak) para tudo que é administrativo, sem senha Basic na configuração;
- a Api continua só com JSON e a interface fica num projeto que pode crescer com novas telas;
- o status mostra a versão publicada e a saúde das dependências sem acesso ao servidor.

**Negativas e riscos:**
- terceiro processo e terceiro deploy;
- o Web acessa o banco (schema `hangfire`) e repassa o token do usuário para a Api;
- até o Web existir, a tela do Swagger só abre no `Development`.

## Alternativas consideradas

- Página dentro da Api (Razor ou Blazor): menos um processo, mas mistura interface com a Api.
- Usar um papel `crm.*` para a página: quem lê dados passaria a ver detalhes internos do hub.
- Swagger em produção com login: documentação navegável, mas expõe a superfície da Api sem necessidade.
- Manter a autenticação Basic do Hangfire: mais uma senha para guardar e girar, fora do Keycloak.
