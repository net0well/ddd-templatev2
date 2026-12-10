# ADR-0013: Swagger e versionamento de API

- **Status:** Aceita; a disponibilidade do Swagger foi substituída pelo [ADR-0035](0035-pagina-de-status-e-acesso-administrativo.md) e depois pelo [ADR-0038](0038-projeto-web-administrativo.md) (a tela anônima da Api só no `Development`; a tela do projeto Web, com login e o papel `hub.admin`, em `Development` e `Production`; em `Production`, a Api serve só o JSON, com `hub.admin`)
- **Data:** 2026-12-03

## Contexto

O time quer Swagger bem estruturado e com versões, para que a API possa evoluir sem quebrar clientes.

## Decisão

- **Versionamento:** `Asp.Versioning.Mvc` + `ApiExplorer` (10.x, MIT), com a versão no caminho
  (`api/v{version:apiVersion}/...`), `[ApiVersion(1.0)]` nos controllers e pastas `Controllers/v1`, `v2`...
- **Swagger:** **Swashbuckle.AspNetCore** (11.x, MIT), com:
  - um documento por versão e seletor na tela `/swagger`;
  - botão "Authorize" para o JWT;
  - agrupamento por controller e descrição por `[EndpointSummary]`, sem XML doc;
  - erros comuns documentados como `ProblemDetails`;
  - painel do Hangfire fora do documento.
- **Disponível** em desenvolvimento e homologação.
- **Versão antiga:** fica até não ter mais clientes; então é marcada como obsoleta e removida depois.

## Consequências

**Positivas:** documentação navegável por versão; teste direto pela tela com token.

**Negativas e riscos:** dois pacotes a mais; confirmar no scaffold que o Swashbuckle lê o `[EndpointSummary]` (se não
ler, usar o pacote de anotações dele).

## Alternativas consideradas

- OpenAPI nativo do .NET + Scalar: moderno, mas o time prefere a interface do Swagger.
- Versão por header ou query string: menos visível que no caminho.
