# Padrões de API

As decisões estão nos ADRs [0012](adr/0012-controllers-e-mediator.md), [0013](adr/0013-swagger-e-versionamento.md),
[0014](adr/0014-problemdetails-excecoes-tipadas.md) e [0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md).

## 1. Rotas e versão

| Tipo | Formato | Exemplo |
|---|---|---|
| Coleção e registro | `/api/v{versao}/<recurso-no-plural>[/{idCrm}]` | `GET /api/v1/contas/001Xx000003DGb2AAG` |
| Trabalho sobre um recurso | Sub-recurso no plural, criado com `POST` | `POST /api/v1/contas/sincronizacoes` |
| Acompanhamento do trabalho | Recurso próprio, pelo `Id` (Guid) | `GET /api/v1/sincronizacoes/{id}` |

- **Versionamento:** `Asp.Versioning`, com a versão no caminho (`[Route("api/v{version:apiVersion}/contas")]`,
  `[ApiVersion(1.0)]`) e os controllers na pasta `Controllers/v1`.
- **Leitura da versão:** só pelo caminho (`UrlSegmentApiVersionReader`), com 1.0 como padrão. A resposta traz o
  cabeçalho `api-supported-versions`. Todo controller tem `[ApiVersion]` (o teste de arquitetura confere); rota fora da API
  versionada (health checks, Swagger) é endpoint mapeado no `DependencyInjection.cs`.
- **Mudança incompatível:** cria `Controllers/v2` com `[ApiVersion(2.0)]`. A v1 continua até não ter mais clientes;
  então é marcada como obsoleta (`Deprecated = true`) e removida depois.
- **Formato:** português, minúsculas, sem acentos, hífen entre palavras. Filtros e paginação na query string.
- **Identificador:** registros do Salesforce são identificados pelo `idCrm` (18 caracteres). O `Id` interno da cópia
  local não aparece na API. Usuários são identificados pelo id do Keycloak (GUID com hífens, o `sub` do token).

### Endpoints da v1

Cada rota declara a policy de um dos dois papéis, `hub.analista` ou `hub.admin`; o `hub.admin` inclui o `hub.analista`
([SEGURANCA.md](SEGURANCA.md#1-keycloak)). Hoje existem as rotas de administração, de usuários e de auditoria; as de
contas a exportações chegam nas Fases 2 a 4, com os papéis já definidos.

**Contas, contatos e oportunidades** (cópia local, Fases 3 e 4; atualização imediata na Fase 2):

| Endpoint | Policy | Sucesso |
|---|---|---|
| `GET /api/v1/contas?nome=&setor=&incluirExcluidos=&pagina=&tamanhoPagina=` | `hub.analista` | 200 `PagedResponse<ContaDto>` |
| `GET /api/v1/contas/{idCrm}` | `hub.analista` | 200 `ContaDto` |
| `PATCH /api/v1/contas/{idCrm}` (corpo `CamposContaDto`) | `hub.admin` | 204 (atualizado na hora no Salesforce) |
| `POST /api/v1/contas/sincronizacoes?completa=` | `hub.admin` | 202 + `Location` da execução |
| `POST /api/v1/contas/atualizacoes-em-lote` (até 2.000, sObject Collections) | `hub.admin` | 202 + `Location` do lote |
| `POST /api/v1/contas/atualizacoes-em-massa` (até 10.000, Bulk API 2.0) | `hub.admin` | 202 + `Location` do lote |
| `POST /api/v1/contas/exportacoes?nome=&setor=&incluirExcluidos=` | `hub.analista` | 202 + `Location` da exportação |
| `GET /api/v1/contatos?contaIdCrm=&nome=&incluirExcluidos=&...` | `hub.analista` | 200 `PagedResponse<ContatoDto>` |
| `GET /api/v1/contatos/{idCrm}` | `hub.analista` | 200 `ContatoDto` |
| `PATCH /api/v1/contatos/{idCrm}` | `hub.admin` | 204 |
| `POST /api/v1/contatos/sincronizacoes?completa=` | `hub.admin` | 202 + `Location` |
| `POST /api/v1/contatos/atualizacoes-em-lote` | `hub.admin` | 202 + `Location` |
| `POST /api/v1/contatos/atualizacoes-em-massa` | `hub.admin` | 202 + `Location` |
| `POST /api/v1/contatos/exportacoes?...` | `hub.analista` | 202 + `Location` |
| `GET /api/v1/oportunidades?contaIdCrm=&etapa=&fechada=&incluirExcluidos=&...` | `hub.analista` | 200 `PagedResponse<OportunidadeDto>` |
| `GET /api/v1/oportunidades/{idCrm}` | `hub.analista` | 200 `OportunidadeDto` |
| `PATCH /api/v1/oportunidades/{idCrm}` | `hub.admin` | 204 |
| `POST /api/v1/oportunidades/sincronizacoes?completa=` | `hub.admin` | 202 + `Location` |
| `POST /api/v1/oportunidades/atualizacoes-em-lote` | `hub.admin` | 202 + `Location` |
| `POST /api/v1/oportunidades/atualizacoes-em-massa` | `hub.admin` | 202 + `Location` |
| `POST /api/v1/oportunidades/exportacoes?...` | `hub.analista` | 202 + `Location` |

**Leads, casos e produtos** (consulta na hora no Salesforce, Fase 2):

| Endpoint | Policy | Sucesso |
|---|---|---|
| `GET /api/v1/leads?nome=&status=&pagina=&tamanhoPagina=` | `hub.analista` | 200 `PagedResponse<LeadDto>` |
| `GET /api/v1/leads/{idCrm}` | `hub.analista` | 200 `LeadDto` |
| `GET /api/v1/casos?contaIdCrm=&status=&pagina=&tamanhoPagina=` | `hub.analista` | 200 `PagedResponse<CasoDto>` |
| `GET /api/v1/casos/{idCrm}` | `hub.analista` | 200 `CasoDto` |
| `GET /api/v1/produtos?nome=&ativo=&pagina=&tamanhoPagina=` | `hub.analista` | 200 `PagedResponse<ProdutoDto>` |
| `GET /api/v1/produtos/{idCrm}` | `hub.analista` | 200 `ProdutoDto` |
| `GET /api/v1/produtos/{idCrm}/precos` | `hub.analista` | 200 `IReadOnlyList<PrecoProdutoDto>` |

**Acompanhamento** (Fases 3 e 4):

| Endpoint | Policy | Sucesso |
|---|---|---|
| `GET /api/v1/sincronizacoes?objeto=&status=&pagina=&tamanhoPagina=` | `hub.analista` | 200 `PagedResponse<ExecucaoSincronizacaoDto>` (mais recentes primeiro) |
| `GET /api/v1/sincronizacoes/{id}` | `hub.analista` | 200 `ExecucaoSincronizacaoDto` |
| `GET /api/v1/atualizacoes-em-lote?objeto=&status=&pagina=&tamanhoPagina=` | `hub.analista` | 200 `PagedResponse<AtualizacaoEmLoteDto>` |
| `GET /api/v1/atualizacoes-em-lote/{id}` | `hub.analista` | 200 `AtualizacaoEmLoteDto` |
| `GET /api/v1/atualizacoes-em-lote/{id}/falhas?pagina=&tamanhoPagina=` | `hub.analista` | 200 `PagedResponse<FalhaAtualizacaoDto>` |
| `GET /api/v1/exportacoes?pagina=&tamanhoPagina=` (só as do usuário) | `hub.analista` | 200 `PagedResponse<ExportacaoDto>` |
| `GET /api/v1/exportacoes/{id}` | `hub.analista` | 200 `ExportacaoDto` |
| `GET /api/v1/exportacoes/{id}/arquivo` | `hub.analista` | 200 `text/csv` com `Content-Disposition: attachment` |

**Usuários e auditoria** ([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)), com os usuários no Keycloak:

| Endpoint | Policy | Sucesso | Erros próprios |
|---|---|---|---|
| `GET /api/v1/usuarios?busca=&pagina=&tamanhoPagina=` | `hub.admin` | 200 `PagedResponse<UsuarioResumoDto>` (20 por página) | 400, 503 |
| `GET /api/v1/usuarios/{id}` | `hub.admin` | 200 `UsuarioDto`, com `administradorKeycloak` | 400 (GUID sem os hífens), 404, 503 |
| `POST /api/v1/usuarios` (corpo `NovoUsuarioDto`) | `hub.admin` | 201 + `Location: /api/v1/usuarios/{id}` + `UsuarioCriadoDto`, com a senha temporária | 400, 409, 503 |
| `PUT /api/v1/usuarios/{id}` (corpo `DadosUsuarioDto`: nome, sobrenome e e-mail) | `hub.admin` | 204 | 400, 404, 409, 422, 503 |
| `PUT /api/v1/usuarios/{id}/perfil` (corpo `NovoPerfilDto`) | `hub.admin` | 204; encerra as sessões | 400, 404, 422, 503 |
| `POST /api/v1/usuarios/{id}/desativacoes` | `hub.admin` | 204; encerra as sessões | 400, 404, 422, 503 |
| `POST /api/v1/usuarios/{id}/reativacoes` | `hub.admin` | 204 | 400, 404, 422, 503 |
| `POST /api/v1/usuarios/{id}/senhas-temporarias` | `hub.admin` | 200 `SenhaTemporariaDto`; encerra as sessões | 400, 404, 422, 503 |
| `DELETE /api/v1/usuarios/{id}` | `hub.admin` | 204 | 400, 404, 422, 503 |
| `GET /api/v1/auditoria?de=&ate=&acao=&autor=&pagina=&tamanhoPagina=` | `hub.admin` | 200 `PagedResponse<RegistroAuditoriaDto>` (50 por página, mais recentes primeiro) | 400 |

- **Erros comuns** a todas: 401 sem token, 403 sem o `hub.admin` (sem chamar o Keycloak), 429 e 500 (a credencial da
  conta de serviço recusada pelo Keycloak é erro de configuração). Os códigos estão na [seção 5](#5-erros-problemdetails-rfc-9457).
- **Id na rota:** as rotas com `{id}` aceitam só GUID (`{id:guid}`). Outro valor responde 404 `comum.nao_encontrado`
  sem chegar ao handler e sem log de erro; um GUID sem os hífens passa pela rota e a validação responde 400.
- **Administrador do Keycloak:** quem tem algum papel do client `realm-management` não é alterado pelo hub. Editar,
  trocar o perfil, desativar, reativar, redefinir a senha e excluir respondem 422 `usuarios.administrador_keycloak`, e o
  `GET /api/v1/usuarios/{id}` traz `administradorKeycloak: true`.
- **Sem cache:** os dois controllers respondem com `Cache-Control: no-store,no-cache` e `Pragma: no-cache` (dados
  pessoais e a senha temporária). Não gastam cota do Salesforce: vale só o limite `por-usuario`.
- **Perfil** (`perfil` no JSON): `Administrador`, `Analista` ou `SemPerfil`; criar e trocar aceitam só `Analista` e
  `Administrador`.
- **Busca:** trecho do nome, do sobrenome ou do e-mail, sem diferenciar maiúsculas, feita pelo Keycloak; até 100
  caracteres. A lista ordena pelo nome completo (pt-BR, sem diferenciar maiúsculas) e desempata pelo e-mail e pelo id.
- **Corpo:** nome e sobrenome obrigatórios, até 100 caracteres, sem os sinais que o Keycloak recusa em nome; e-mail
  obrigatório, válido, até 254. O controller apara os espaços das pontas.
- **Ação sem mudança** (desativar quem já está desativado, reativar quem está ativo, o mesmo perfil, a mesma edição):
  204, sem alterar nada no Keycloak e sem registro na auditoria.
- **Auditoria:** `de` (inclusive) e `ate` (exclusive) em ISO 8601 com offset; sem `de` e `ate`, os últimos 7 dias até
  agora; `de` tem de ser anterior a `ate`. `acao` é uma das ações (`Criar`, `Editar`, `TrocarPerfil`, `Desativar`,
  `Reativar`, `RedefinirSenha`, `Excluir`), e `autor` filtra pelo começo do nome de quem fez (até 100 caracteres).

**Administração** ([ADR-0035](adr/0035-pagina-de-status-e-acesso-administrativo.md)):

| Endpoint | Policy | Sucesso |
|---|---|---|
| `GET /api/v1/status` | `hub.analista` | 200 `StatusDto` |
| `GET /alive` | Anônimo, fora do rate limit | 200 `Healthy` (o processo responde; não checa dependências) |
| `GET /health` | Anônimo, fora do rate limit | 200 `Healthy` ou 503 `Unhealthy` (PostgreSQL, RabbitMQ e Keycloak), só o texto |

```json
{
  "aplicacao": "IntegrationHub",
  "ambiente": "Development",
  "versao": "1.0.0+8ca3f95b952954e0f86092fe6dbc323c9dbf327c",
  "dataDaVersao": "2026-12-09T21:18:51.0589274+00:00",
  "dependencias": [
    { "nome": "PostgreSQL", "situacao": "Conectado", "tempoDeRespostaEmMs": 3 },
    { "nome": "RabbitMQ", "situacao": "Erro", "tempoDeRespostaEmMs": 3001 },
    { "nome": "Keycloak", "situacao": "Conectado", "tempoDeRespostaEmMs": 11 }
  ],
  "conectores": [ "Salesforce" ]
}
```

- **Status:** `versao` é a versão informacional do assembly da Api, com o commit; `dataDaVersao` é a data e hora UTC do
  build. Dependência com falha vira `Erro` e o endpoint continua respondendo 200, sem mensagem de exceção nem connection
  string.
- **Conectores:** `conectores` lista os conectores ligados à Api: os assemblies `IntegrationHub.Connectors.<Nome>` que
  ela referencia, sem o prefixo e em ordem alfabética. Conector novo entra sozinho, sem cadastro. Os conectores **não têm
  health check**: o Salesforce não entra em `dependencias` nem no `/health`, para não gastar cota de API a cada
  verificação ([ADR-0038](adr/0038-projeto-web-administrativo.md)).
- **Health checks:** os mesmos do status, com 3 s de limite no RabbitMQ e no Keycloak; o corpo nunca traz nome de
  dependência nem erro.

- **Atualização imediata, em lote ou em massa:** um registro vai pelo `PATCH` (resposta na hora). Para vários, quem
  chama escolhe o endpoint: `atualizacoes-em-lote` (sObject Collections, até 2.000, resultado em segundos) ou
  `atualizacoes-em-massa` (Bulk API 2.0, até 10.000, resultado em minutos). Os dois devolvem o `Location` do mesmo
  acompanhamento, `/atualizacoes-em-lote/{id}` ([DOMINIO.md](DOMINIO.md#4-atualizações)).
- **Sincronização completa** (`?completa=true`): lê o objeto inteiro e marca como excluído o que não existe mais no
  Salesforce. Use depois de acrescentar um campo ou de um período longo sem sincronismo.

## 2. Swagger

- **Pacotes:** Swashbuckle.AspNetCore (11.x) e `Asp.Versioning.Mvc.ApiExplorer`.
- **Um documento por versão** (`/swagger/v1/swagger.json`), com seletor de versão na tela `/swagger`.
- **Login:** botão "Authorize" com o esquema Bearer (JWT do Keycloak).
- **Agrupamento:** endpoints agrupados por controller: hoje Status, Usuarios e Auditoria; nas próximas fases, Contas,
  Contatos, Oportunidades, Leads, Casos, Produtos, Sincronizações, Atualizações em lote e Exportações.
- **Descrição:** `[EndpointSummary]` em cada action, dizendo de onde vem o dado ("da cópia local" ou "direto do
  Salesforce"). Sem XML doc.
- **Erros documentados:** sucessos por `ProducesResponseType` em cada action; erros comuns (400, 401, 403, 404, 409, 422,
  429, 500, 503) como `ProblemDetails`, declarados uma vez no `ApiControllerBase`.
- **Fora do Swagger:** health checks e o painel do Hangfire (que fica no Bff).
- **Por ambiente** ([ADR-0040](adr/0040-front-end-angular-com-bff.md)): o Swagger existe **em `Development` e em
  `Production`**; a tela anônima da Api fica só no `Development`.

  | Ambiente | Api: tela `/swagger` | Api: JSON `/swagger/v1/swagger.json` | Bff: tela `/swagger` |
  |---|---|---|---|
  | `Development` | Sem login | Sem login | Login pelo Keycloak e papel `hub.admin`; o JSON e o "Try it out" chegam à Api pelo repasse do Bff, com o token do usuário |
  | `Production` | Não existe | Token com o papel `hub.admin` (policy `HubAdmin`) | Igual ao `Development`, com o "Try it out" completo: a chamada chega à Api de produção de verdade |

  Com a `FallbackPolicy`, rota que não existe responde 401 sem token e 404 com token; por isso a tela `/swagger` da Api
  em `Production` dá 401 para quem não mandou token.
- **Mapeamento na Api:** no `Development`, `MapSwagger` e `MapSwaggerUI` como endpoints, com `AllowAnonymous()`; fora
  dele, só o `MapSwagger`, com `RequireAuthorization(Politicas.HubAdmin)`.
- **Tela no Bff** (`IntegrationHub.Bff`): `MapSwaggerUI` com uma entrada por versão da chave `Swagger:Versoes` do Bff (hoje `["v1"]`; versão
  nova da Api entra também nessa chave) e um interceptor que põe o cabeçalho `X-CSRF: 1` em toda chamada. O JSON
  (`/swagger/{versao}/swagger.json`) e as chamadas (`/api/...`) passam pelo repasse do Bff, que troca o cookie pelo
  `Bearer` do usuário; dispensa o "Authorize" ([SEGURANCA.md](SEGURANCA.md#9-projeto-bff)). A tela é a página pronta da
  biblioteca, fora do app Angular, e abre pelo menu do app com recarga completa.

A configuração por versão fica em `Api/Swagger/ConfigureSwaggerOptions.cs`, que lê as versões do
`IApiVersionDescriptionProvider` e cria um documento para cada uma.

## 3. Paginação

Todas as listagens usam o mesmo formato, **sem total**:

| Parâmetro | Padrão | Limite |
|---|---|---|
| `pagina` | 1 | ≥ 1 |
| `tamanhoPagina` | 20 (50 na auditoria) | 1 a 100 |

```json
{
  "itens": [ ... ],
  "pagina": 1,
  "tamanhoPagina": 20,
  "temProximaPagina": true
}
```

- **Como funciona:** a consulta busca `tamanhoPagina + 1` registros; o registro a mais só indica que existe próxima
  página e não é devolvido.
- **Por que sem total:** no Salesforce, o total custaria uma segunda chamada (`COUNT()`) a cada página. Para ter um
  formato só, as listagens da cópia local também não trazem total.
- **Limite das consultas na hora** (leads, casos, produtos): o Salesforce não pula mais de 2.000 registros. Pedir uma
  página além disso devolve 400 com a mensagem "Use filtros para ir além dos 2.000 primeiros registros.".
- **Ordem estável:** toda listagem ordena por um campo e desempata pelo `idCrm` (ou `id`), para a mesma página trazer
  sempre os mesmos registros.

## 4. Respostas de sucesso

O **DTO vai puro**, sem envelope.

**201: usuário criado** (`POST /api/v1/usuarios`)

```json
{ "nome": "Ana", "sobrenome": "Teste", "email": "ana.teste@exemplo.com", "perfil": "Analista" }
```

```
HTTP/1.1 201 Created
Location: /api/v1/usuarios/0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77
Cache-Control: no-store,no-cache
```

```json
{ "id": "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77", "senhaTemporaria": "k7#Rm2Qx9?Tp4Hwz", "perfilAtribuido": true }
```

- O `Location` é relativo: o navegador não fica sabendo o esquema, o host e a porta internos da Api, e o repasse do Bff
  não precisa reescrevê-lo.

- A senha temporária aparece só nesta resposta (e na do `POST .../senhas-temporarias`): o Keycloak pede a troca no
  primeiro login, e o hub não a guarda.
- `perfilAtribuido: false`: o usuário foi criado, mas o perfil não pôde ser atribuído; o administrador o atribui no
  detalhe do usuário.

**200: um usuário** (`GET /api/v1/usuarios/0b9c2f4e-...`)

```json
{
  "id": "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77",
  "nome": "Ana",
  "sobrenome": "Teste",
  "email": "ana.teste@exemplo.com",
  "perfil": "Analista",
  "ativo": true,
  "criadoEm": "2026-12-11T13:02:11.512+00:00",
  "trocaSenhaPendente": true,
  "administradorKeycloak": false
}
```

- `administradorKeycloak`: o usuário tem algum papel do client `realm-management` e só muda pelo console do Keycloak; o
  app mostra o detalhe sem ações.

**200: auditoria** (`GET /api/v1/auditoria?acao=TrocarPerfil`)

```json
{
  "itens": [
    {
      "id": "0193b0e1-4f2a-7c3d-8e9f-1a2b3c4d5e6f",
      "quando": "2026-12-11T14:20:05.118+00:00",
      "acao": "TrocarPerfil",
      "objeto": "Usuario",
      "autorNome": "Admin Teste",
      "alvoNome": "Ana Teste",
      "alvoEmail": "ana.teste@exemplo.com",
      "resultado": "Sucesso",
      "camposAlterados": [],
      "perfil": "Administrador",
      "traceId": "4bf92f3577b34da6a3ce929d0e0e4736"
    }
  ],
  "pagina": 1,
  "tamanhoPagina": 50,
  "temProximaPagina": false
}
```

**200: um registro da cópia local** (`GET /api/v1/contas/001Xx000003DGb2AAG`)

```json
{
  "idCrm": "001Xx000003DGb2AAG",
  "nome": "Acme Ltda",
  "numeroConta": "CC-1029",
  "tipo": "Customer - Direct",
  "setor": "Manufacturing",
  "telefone": "+55 11 4000-0000",
  "site": "https://acme.com.br",
  "cidade": "Curitiba",
  "estado": "PR",
  "pais": "Brasil",
  "modificadoNoCrmEm": "2026-12-03T13:10:42+00:00",
  "excluidoNoCrm": false,
  "sincronizadoEm": "2026-12-03T13:15:03.118+00:00"
}
```

**200: listagem consultada na hora** (`GET /api/v1/leads?status=Open%20-%20Not%20Contacted&tamanhoPagina=2`)

```json
{
  "itens": [
    {
      "idCrm": "00QXx00000A1b2CDEF",
      "nome": "Ana Souza",
      "empresa": "Madeireira Sul",
      "email": "ana@madeireirasul.com.br",
      "telefone": "+55 41 3000-0000",
      "status": "Open - Not Contacted",
      "origem": "Web",
      "criadoEm": "2026-11-28T17:02:11+00:00"
    }
  ],
  "pagina": 1,
  "tamanhoPagina": 2,
  "temProximaPagina": false
}
```

**202: trabalho aceito para a fila** (`POST /api/v1/contas/sincronizacoes`)

```
HTTP/1.1 202 Accepted
Location: /api/v1/sincronizacoes/0193a5c2-7b4e-7c1a-9f3e-2d8b6a1c4e5f
```

Não tem corpo. O cliente acompanha pelo `Location`.

**200: acompanhamento de uma sincronização** (`GET /api/v1/sincronizacoes/0193a5c2-...`)

```json
{
  "id": "0193a5c2-7b4e-7c1a-9f3e-2d8b6a1c4e5f",
  "objeto": "Conta",
  "gatilho": "Manual",
  "status": "Concluida",
  "lidos": 2140,
  "inseridos": 12,
  "atualizados": 31,
  "ignorados": 2096,
  "excluidos": 1,
  "erro": null,
  "iniciadaEm": "2026-12-03T13:15:00.204+00:00",
  "finalizadaEm": "2026-12-03T13:15:09.871+00:00"
}
```

**Atualização imediata** (`PATCH /api/v1/contatos/003Xx00000AbCdEFGH`)

```json
{ "email": "maria@exemplo.com", "cargo": "Gerente de Compras" }
```

```
HTTP/1.1 204 No Content
```

**Atualização em lote** (`POST /api/v1/contatos/atualizacoes-em-lote`)

```json
[
  { "idCrm": "003Xx00000AbCdEFGH", "campos": { "email": "maria@exemplo.com", "cargo": "Gerente de Compras" } },
  { "idCrm": "003Xx00000AbCdXYZW", "campos": { "telefone": "+55 11 4000-0000" } }
]
```

```
HTTP/1.1 202 Accepted
Location: /api/v1/atualizacoes-em-lote/0193a5d0-1c2e-7f00-8b1a-55c0e2a9d311
```

- Campo ausente ou `null` não é alterado.
- `POST /api/v1/contatos/atualizacoes-em-massa` recebe o mesmo corpo; mudam só a via (Bulk API 2.0) e o limite.

**200: acompanhamento de um lote** (`GET /api/v1/atualizacoes-em-lote/0193a5d0-...`)

```json
{
  "id": "0193a5d0-1c2e-7f00-8b1a-55c0e2a9d311",
  "objeto": "Contato",
  "via": "Collections",
  "status": "ConcluidaComFalhas",
  "totalRegistros": 2,
  "jobIdCrm": null,
  "registrosProcessados": 2,
  "registrosComFalha": 1,
  "erro": null,
  "recebidaEm": "2026-12-03T14:00:01.512+00:00",
  "finalizadaEm": "2026-12-03T14:02:00.093+00:00"
}
```

```json
{
  "itens": [
    { "idCrm": "003Xx00000AbCdXYZW", "erro": "ENTITY_IS_DELETED:entity is deleted:--" }
  ],
  "pagina": 1,
  "tamanhoPagina": 20,
  "temProximaPagina": false
}
```

## 5. Erros: ProblemDetails (RFC 9457)

**400: entrada inválida** (`GET /api/v1/usuarios/abc`)

```json
{
  "title": "Dados inválidos",
  "status": 400,
  "codigo": "comum.validacao",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
  "errors": {
    "id": [ "Informe um id de usuário válido." ]
  }
}
```

**404: não encontrado**

```json
{
  "title": "Recurso não encontrado",
  "status": 404,
  "detail": "Usuário não encontrado.",
  "codigo": "usuarios.usuario_nao_encontrado",
  "traceId": "00-..."
}
```

**409: e-mail já usado por outro usuário**

```json
{
  "title": "Conflito",
  "status": 409,
  "detail": "Já existe um usuário com este e-mail.",
  "codigo": "usuarios.email_em_uso",
  "traceId": "00-..."
}
```

**422: regra de negócio** (desativar o único administrador ativo)

```json
{
  "title": "Regra de negócio violada",
  "status": 422,
  "detail": "Não é possível: o hub ficaria sem administrador ativo.",
  "codigo": "usuarios.sem_administrador_ativo",
  "traceId": "00-..."
}
```

**503: Keycloak indisponível**

```json
{
  "title": "Sistema externo indisponível",
  "status": 503,
  "detail": "Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.",
  "codigo": "usuarios.keycloak_indisponivel",
  "traceId": "00-..."
}
```

| Status | `title` | `codigo` | Origem |
|---|---|---|---|
| 400 | Dados inválidos | `comum.validacao` | `ValidationException` (FluentValidation) ou corpo que não pôde ser lido |
| 401 | Não autenticado | `comum.nao_autenticado` | Sem token ou token inválido |
| 403 | Acesso negado | `comum.acesso_negado` | Usuário sem o papel da policy |
| 404 | Recurso não encontrado | `<assunto>.<x>_nao_encontrado(a)` ou `comum.nao_encontrado` | `NotFoundException` ou rota inexistente |
| 409 | Conflito | Código do conflito, ou `comum.concorrencia` | `ConflictException`, `DbUpdateConcurrencyException` (com `detail` fixo, sem a mensagem do EF Core) |
| 422 | Regra de negócio violada | Código da regra | `BusinessRuleViolationException` |
| 429 | Limite de requisições excedido | `comum.limite_requisicoes` | Rate limiter (com `Retry-After`). O ASP.NET Core responde 503 por padrão; o hub configura `RejectionStatusCode = 429` |
| 500 | Erro interno | `comum.erro_interno` | Qualquer outra exceção; o `detail` traz a mensagem só no `Development` |
| 503 | Sistema externo indisponível | Código do sistema, `<assunto>.<sistema>_indisponivel` | `ServiceUnavailableException`, lançada pelo `DelegatingHandler` do sistema quando ele responde com erro de servidor, recusa a conexão ou demora; o `detail` traz o texto do sistema |
| Outro 4xx | Requisição inválida | `comum.requisicao_invalida` | Erro gerado pelo próprio ASP.NET Core sem exceção da aplicação (por exemplo 405 e 415) |

- **Conversão única:** exceções pelo `ProblemDetailsExceptionHandler` (`IExceptionHandler`); 401 e 403 pelo
  `AutorizacaoProblemDetails`; 429 pelo `OnRejected` do rate limiter; os demais erros do ASP.NET Core (rota
  inexistente, corpo inválido) ganham título, `codigo` e `traceId` no `CustomizeProblemDetails`.
- **Corpo que não pôde ser lido** (JSON inválido ou tipo errado): 400 `comum.validacao`, com a mensagem fixa "Valor ausente
  ou em formato inválido." em cada campo, nunca a mensagem do System.Text.Json (que cita tipos .NET).
- **Todo erro tem `traceId`** (o `Activity.Current.Id`, no formato W3C).
- **Log:** o 500 é registrado como `Error` e o 503 como `Warning`; os demais não vão para o log.
- **Códigos da gestão de usuários:**

  | Status | `codigo` | `detail` |
  |---|---|---|
  | 400 | `comum.validacao` | Mensagens por campo em `errors`; se o Keycloak recusar um valor que passou da validação, `errors: {"": ["O Keycloak recusou os dados do usuário."]}` |
  | 404 | `usuarios.usuario_nao_encontrado` | "Usuário não encontrado." |
  | 404 | `comum.nao_encontrado` | Id da rota que não é GUID (a rota não existe) |
  | 409 | `usuarios.email_em_uso` | "Já existe um usuário com este e-mail." |
  | 422 | `usuarios.proprio_acesso` | "Não é possível alterar o próprio acesso." |
  | 422 | `usuarios.sem_administrador_ativo` | "Não é possível: o hub ficaria sem administrador ativo." |
  | 422 | `usuarios.administrador_keycloak` | "Não é possível alterar um administrador do Keycloak pelo hub." |
  | 503 | `usuarios.keycloak_indisponivel` | "Não foi possível falar com o Keycloak. Tente de novo em alguns minutos." |

- **503 com o código do sistema:** cada sistema externo tem o próprio código e texto, traduzidos num `DelegatingHandler`
  do projeto dele (no Keycloak, o `KeycloakIndisponivelHandler`). O conector do Salesforce faz o mesmo na Fase 2. Um 503
  gerado pelo próprio ASP.NET Core, sem exceção da aplicação, sai com `comum.sistema_externo_indisponivel`.
- **Para o front:** ele decide pelo **status** e pelo **`codigo`**, nunca pelo texto. O `traceId` leva ao log e ao trace
  completo no Grafana.
- **Erro de sistema externo não vaza:** a mensagem e o corpo originais do Keycloak ou do Salesforce nunca vão no
  `detail` de um 500 ou 503. No Salesforce, a recusa de uma alteração (Fase 2) e as falhas por registro de um lote
  (Fase 4) mostram o erro dele, porque são o resultado que o cliente precisa ver.
- **`UseExceptionHandler` precisa do `AddProblemDetails`:** sem ele, o middleware sem parâmetros não sobe.

## 6. JSON

- Propriedades em camelCase, derivadas dos nomes em português.
- Enums como texto (`"status": "ConcluidaComFalhas"`).
- Datas com hora em ISO 8601 com offset, em UTC; datas sem hora (`dataFechamento`) em `yyyy-MM-dd`.
- Valores monetários como número decimal.
- Campos opcionais vazios saem como `null` (`JsonIgnoreCondition.Never`).
- Configurado uma vez no `AddJsonOptions` dos controllers (camelCase e `JsonStringEnumConverter`).

## 7. Validação

- **Onde:** FluentValidation, com um `<Acao>Validator` na pasta do caso de uso, executado pelo middleware do Wolverine.
- **Idioma:** mensagens em pt-BR.
- **Escopo:** o validator checa formato (tamanho, id, limite de página e de lote); regra que depende de estado fica no
  domínio.
- **Regras repetidas** (`NomeUsuario()`, `EmailUsuario()`, `IdUsuario()`) ficam em
  `Application/Common/Validation/RuleBuilderExtensions.cs`; as do Salesforce (ID de 18 caracteres, limite de página das
  consultas na hora) entram lá na Fase 2.

## 8. Referências

| Tema | Link oficial |
|---|---|
| Web APIs com controllers | [Create web APIs with ASP.NET Core](https://learn.microsoft.com/aspnet/core/web-api/?view=aspnetcore-10.0) |
| `ProducesResponseType` e `[EndpointSummary]` | [Include OpenAPI metadata](https://learn.microsoft.com/aspnet/core/fundamentals/openapi/include-metadata?view=aspnetcore-10.0) |
| Versionamento por URL | [URL Path Versioning](https://dotnet.github.io/aspnet-api-versioning/aspnet-core/how-to/version-by-url.html), [API Explorer options](https://dotnet.github.io/aspnet-api-versioning/aspnet-core/docs/options.html), [Swashbuckle integration](https://dotnet.github.io/aspnet-api-versioning/aspnet-core/docs/swashbuckle.html) |
| Swashbuckle | [Swashbuckle.AspNetCore](https://github.com/domaindrivendev/Swashbuckle.AspNetCore) (a versão 11 usa o Microsoft.OpenApi 3.x) |
| Erros e ProblemDetails | [Handle errors in ASP.NET Core APIs](https://learn.microsoft.com/aspnet/core/fundamentals/error-handling-api?view=aspnetcore-10.0), [IExceptionHandler](https://learn.microsoft.com/aspnet/core/fundamentals/error-handling?view=aspnetcore-10.0), [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) |
| Rate limit | [Rate limiting middleware](https://learn.microsoft.com/aspnet/core/performance/rate-limit?view=aspnetcore-10.0) |
| Validação | [FluentValidation: built-in validators](https://docs.fluentvalidation.net/en/latest/built-in-validators.html), [Wolverine: FluentValidation middleware](https://wolverinefx.net/guide/handlers/fluent-validation.html) |
