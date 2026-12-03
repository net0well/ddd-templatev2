# Padrões de API

As decisões estão nos ADRs [0012](adr/0012-controllers-e-mediator.md), [0013](adr/0013-swagger-e-versionamento.md) e
[0014](adr/0014-problemdetails-excecoes-tipadas.md).

## 1. Rotas e versão

| Tipo | Formato | Exemplo |
|---|---|---|
| Coleção e registro | `/api/v{versao}/<recurso-no-plural>[/{idCrm}]` | `GET /api/v1/contas/001Xx000003DGb2AAG` |
| Trabalho sobre um recurso | Sub-recurso no plural, criado com `POST` | `POST /api/v1/contas/sincronizacoes` |
| Acompanhamento do trabalho | Recurso próprio, pelo `Id` (Guid) | `GET /api/v1/sincronizacoes/{id}` |

- **Versionamento:** `Asp.Versioning`, com a versão no caminho (`[Route("api/v{version:apiVersion}/contas")]`,
  `[ApiVersion(1.0)]`) e os controllers na pasta `Controllers/v1`.
- **Mudança incompatível:** cria `Controllers/v2` com `[ApiVersion(2.0)]`. A v1 continua até não ter mais clientes;
  então é marcada como obsoleta (`Deprecated = true`) e removida depois.
- **Formato:** português, minúsculas, sem acentos, hífen entre palavras. Filtros e paginação na query string.
- **Identificador:** registros do Salesforce são identificados pelo `idCrm` (18 caracteres). O `Id` interno da cópia
  local não aparece na API.

### Endpoints da v1

**Contas, contatos e oportunidades** (cópia local):

| Endpoint | Policy | Sucesso |
|---|---|---|
| `GET /api/v1/contas?nome=&setor=&incluirExcluidos=&pagina=&tamanhoPagina=` | `crm.leitura` | 200 `PagedResponse<ContaDto>` |
| `GET /api/v1/contas/{idCrm}` | `crm.leitura` | 200 `ContaDto` |
| `PATCH /api/v1/contas/{idCrm}` (corpo `CamposContaDto`) | `crm.atualizacao` | 204 (atualizado na hora no Salesforce) |
| `POST /api/v1/contas/sincronizacoes?completa=` | `crm.sincronizacao` | 202 + `Location` da execução |
| `POST /api/v1/contas/atualizacoes-em-lote` (até 2.000, sObject Collections) | `crm.atualizacao` | 202 + `Location` do lote |
| `POST /api/v1/contas/atualizacoes-em-massa` (até 10.000, Bulk API 2.0) | `crm.atualizacao` | 202 + `Location` do lote |
| `POST /api/v1/contas/exportacoes?nome=&setor=&incluirExcluidos=` | `crm.exportacao` | 202 + `Location` da exportação |
| `GET /api/v1/contatos?contaIdCrm=&nome=&incluirExcluidos=&...` | `crm.leitura` | 200 `PagedResponse<ContatoDto>` |
| `GET /api/v1/contatos/{idCrm}` | `crm.leitura` | 200 `ContatoDto` |
| `PATCH /api/v1/contatos/{idCrm}` | `crm.atualizacao` | 204 |
| `POST /api/v1/contatos/sincronizacoes?completa=` | `crm.sincronizacao` | 202 + `Location` |
| `POST /api/v1/contatos/atualizacoes-em-lote` | `crm.atualizacao` | 202 + `Location` |
| `POST /api/v1/contatos/atualizacoes-em-massa` | `crm.atualizacao` | 202 + `Location` |
| `POST /api/v1/contatos/exportacoes?...` | `crm.exportacao` | 202 + `Location` |
| `GET /api/v1/oportunidades?contaIdCrm=&etapa=&fechada=&incluirExcluidos=&...` | `crm.leitura` | 200 `PagedResponse<OportunidadeDto>` |
| `GET /api/v1/oportunidades/{idCrm}` | `crm.leitura` | 200 `OportunidadeDto` |
| `PATCH /api/v1/oportunidades/{idCrm}` | `crm.atualizacao` | 204 |
| `POST /api/v1/oportunidades/sincronizacoes?completa=` | `crm.sincronizacao` | 202 + `Location` |
| `POST /api/v1/oportunidades/atualizacoes-em-lote` | `crm.atualizacao` | 202 + `Location` |
| `POST /api/v1/oportunidades/atualizacoes-em-massa` | `crm.atualizacao` | 202 + `Location` |
| `POST /api/v1/oportunidades/exportacoes?...` | `crm.exportacao` | 202 + `Location` |

**Leads, casos e produtos** (consulta na hora no Salesforce):

| Endpoint | Policy | Sucesso |
|---|---|---|
| `GET /api/v1/leads?nome=&status=&pagina=&tamanhoPagina=` | `crm.leitura` | 200 `PagedResponse<LeadDto>` |
| `GET /api/v1/leads/{idCrm}` | `crm.leitura` | 200 `LeadDto` |
| `GET /api/v1/casos?contaIdCrm=&status=&pagina=&tamanhoPagina=` | `crm.leitura` | 200 `PagedResponse<CasoDto>` |
| `GET /api/v1/casos/{idCrm}` | `crm.leitura` | 200 `CasoDto` |
| `GET /api/v1/produtos?nome=&ativo=&pagina=&tamanhoPagina=` | `crm.leitura` | 200 `PagedResponse<ProdutoDto>` |
| `GET /api/v1/produtos/{idCrm}` | `crm.leitura` | 200 `ProdutoDto` |
| `GET /api/v1/produtos/{idCrm}/precos` | `crm.leitura` | 200 `IReadOnlyList<PrecoProdutoDto>` |

**Acompanhamento:**

| Endpoint | Policy | Sucesso |
|---|---|---|
| `GET /api/v1/sincronizacoes?objeto=&status=&pagina=&tamanhoPagina=` | `crm.sincronizacao` | 200 `PagedResponse<ExecucaoSincronizacaoDto>` (mais recentes primeiro) |
| `GET /api/v1/sincronizacoes/{id}` | `crm.sincronizacao` | 200 `ExecucaoSincronizacaoDto` |
| `GET /api/v1/atualizacoes-em-lote?objeto=&status=&pagina=&tamanhoPagina=` | `crm.atualizacao` | 200 `PagedResponse<AtualizacaoEmLoteDto>` |
| `GET /api/v1/atualizacoes-em-lote/{id}` | `crm.atualizacao` | 200 `AtualizacaoEmLoteDto` |
| `GET /api/v1/atualizacoes-em-lote/{id}/falhas?pagina=&tamanhoPagina=` | `crm.atualizacao` | 200 `PagedResponse<FalhaAtualizacaoDto>` |
| `GET /api/v1/exportacoes?pagina=&tamanhoPagina=` (só as do usuário) | `crm.exportacao` | 200 `PagedResponse<ExportacaoDto>` |
| `GET /api/v1/exportacoes/{id}` | `crm.exportacao` | 200 `ExportacaoDto` |
| `GET /api/v1/exportacoes/{id}/arquivo` | `crm.exportacao` | 200 `text/csv` com `Content-Disposition: attachment` |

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
- **Agrupamento:** endpoints agrupados por controller (Contas, Contatos, Oportunidades, Leads, Casos, Produtos,
  Sincronizações, Atualizações em lote).
- **Descrição:** `[EndpointSummary]` em cada action, dizendo de onde vem o dado ("da cópia local" ou "direto do
  Salesforce"). Sem XML doc.
- **Erros documentados:** sucessos por `ProducesResponseType` em cada action; erros comuns (400, 401, 403, 404, 409, 422,
  429, 500, 503) como `ProblemDetails`, declarados uma vez no `ApiControllerBase`.
- **Fora do Swagger:** painel do Hangfire.
- **Disponível** em desenvolvimento e homologação.

A configuração por versão fica em `Api/Swagger/ConfigurarSwaggerPorVersao.cs`, que lê as versões do
`IApiVersionDescriptionProvider` e cria um documento para cada uma.

## 3. Paginação

Todas as listagens usam o mesmo formato, **sem total**:

| Parâmetro | Padrão | Limite |
|---|---|---|
| `pagina` | 1 | ≥ 1 |
| `tamanhoPagina` | 20 | 1 a 100 |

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

**400: entrada inválida**

```json
{
  "title": "Dados inválidos",
  "status": 400,
  "codigo": "comum.validacao",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
  "errors": {
    "registros[3].idCrm": [ "Informe um ID do Salesforce com 18 caracteres." ]
  }
}
```

**404: não encontrado**

```json
{
  "title": "Recurso não encontrado",
  "status": 404,
  "detail": "Conta 001Xx000003DGb2AAG não encontrada.",
  "codigo": "contas.conta_nao_encontrada",
  "traceId": "00-..."
}
```

**409: sincronização já em andamento**

```json
{
  "title": "Conflito",
  "status": 409,
  "detail": "Já existe uma sincronização em andamento deste objeto.",
  "codigo": "sincronizacoes.sincronizacao_em_andamento",
  "traceId": "00-..."
}
```

**422: Salesforce recusou a alteração** (atualização imediata)

```json
{
  "title": "Recusado pelo CRM",
  "status": 422,
  "detail": "FIELD_CUSTOM_VALIDATION_EXCEPTION: O telefone deve ter DDD.",
  "codigo": "comum.rejeitado_pelo_crm",
  "traceId": "00-..."
}
```

**503: Salesforce indisponível**

```json
{
  "title": "Sistema externo indisponível",
  "status": 503,
  "detail": "Não foi possível consultar o CRM no momento.",
  "codigo": "comum.sistema_externo_indisponivel",
  "traceId": "00-..."
}
```

| Status | `codigo` | Origem |
|---|---|---|
| 400 | `comum.validacao` | `ValidationException` (FluentValidation) |
| 401 | `comum.nao_autenticado` | Sem token ou token inválido |
| 403 | `comum.acesso_negado` | Usuário sem o papel da policy |
| 404 | `<assunto>.<x>_nao_encontrado(a)` ou `comum.nao_encontrado` | `NotFoundException` ou rota inexistente |
| 409 | Código do conflito, ou `comum.concorrencia` | `ConflictException`, `DbUpdateConcurrencyException` |
| 422 | Código da regra | `BusinessRuleViolationException` |
| 422 | `comum.rejeitado_pelo_crm` | `RejeitadoPeloCrmException` (o Salesforce recusou a atualização imediata) |
| 429 | `comum.limite_requisicoes` | Rate limiter (com `Retry-After`). O ASP.NET Core responde 503 por padrão; o hub configura `RejectionStatusCode = 429` |
| 500 | `comum.erro_interno` | Qualquer outra exceção; sem detalhes fora do dev |
| 503 | `comum.sistema_externo_indisponivel` | `HttpRequestException` ou `ExecutionRejectedException` do Polly ao chamar o Salesforce |

- **Conversão única:** feita só pelo `ProblemDetailsExceptionHandler` (`IExceptionHandler`).
- **Para o front:** ele decide pelo **status** e pelo **`codigo`**, nunca pelo texto. O `traceId` leva ao log e ao trace
  completo no Grafana.
- **Erro do Salesforce não vaza:** a mensagem original do Salesforce nunca vai no `detail` de um 500 ou 503. Só a recusa
  de uma alteração (422 `comum.rejeitado_pelo_crm`) e as falhas por registro de um lote mostram o erro do Salesforce,
  porque são o resultado que o cliente precisa ver.
- **`UseExceptionHandler` precisa do `AddProblemDetails`:** sem ele, o middleware sem parâmetros não sobe.

## 6. JSON

- Propriedades em camelCase, derivadas dos nomes em português.
- Enums como texto (`"status": "ConcluidaComFalhas"`).
- Datas com hora em ISO 8601 com offset, em UTC; datas sem hora (`dataFechamento`) em `yyyy-MM-dd`.
- Valores monetários como número decimal.
- Campos opcionais vazios saem como `null`.

## 7. Validação

- **Onde:** FluentValidation, com um `<Acao>Validator` na pasta do caso de uso, executado pelo middleware do Wolverine.
- **Idioma:** mensagens em pt-BR.
- **Escopo:** o validator checa formato (tamanho, `idCrm`, limite de página e de lote); regra que depende de estado fica
  no domínio.
- **Regras repetidas** (`IdCrm()`, `PaginaDentroDoLimiteDoCrm(...)`) ficam em `Application/Common/Validacoes.cs`.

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
