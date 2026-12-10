# ADR-0036: SharedKernel e organização de pastas

- **Status:** Aceita
- **Data:** 2026-12-09

## Contexto

Com a base da Fase 1, os primeiros arquivos foram ficando soltos: o `Persistence` tinha o `DbContext`, a factory, as
opções e os auxiliares na raiz, junto com o `DependencyInjection.cs`; o `Domain` tinha os tipos-base (`Entity`,
`IBusinessRule`, exceções) misturados com conceitos do negócio numa pasta `Common`; o `Application/Common` tinha
exceções, paginação, validações e status lado a lado. O time quer a organização certa desde o começo, antes de os
assuntos (Contas, Sincronizações, Lotes, Exportações) chegarem.

O [ADR-0003](0003-ddd-hexagonal-dois-processos.md) define as camadas e o [ADR-0022](0022-organizacao-do-codigo.md) a
organização por tipo e por assunto, mas nenhum dos dois diz onde fica o que é compartilhado.

## Decisão

- **Projeto `IntegrationHub.SharedKernel`** com os tipos-base que vários projetos usam e que não dependem de nada:
  - `Primitives/Entity`;
  - `Rules/IBusinessRule`;
  - `Exceptions/DomainException` e `Exceptions/BusinessRuleViolationException`.
- **Regras do SharedKernel:**
  - sem pacote NuGet e sem referência a outro projeto;
  - o `Domain` referencia só ele; os demais o recebem pelo `Domain`;
  - não entra conceito do negócio (como `ObjetoCrm`, que fica em `Domain/Crm`).
- **O que é compartilhado e precisa de pacote** (Scrutor, FluentValidation, opções) fica no `Application/Common`, em
  pastas: `Exceptions/`, `Pagination/`, `Validation/`, `Options/`, `Lifetimes/` e `Status/`.
- **Nada solto na raiz:** na raiz de cada projeto de `src/` só ficam o `DependencyInjection.cs` e, nos executáveis, o
  `Program.cs` (inclusive no AppHost). Todo o resto vai para uma pasta do assunto, por exemplo `Persistence/Context/`
  (`DbContext`, factory e opções) e `Persistence/Helpers/` (`SchemaHelper` e `LikeHelper`).
- **Pastas técnicas em inglês e namespace igual à pasta.**
- **Verificação automática:** o teste de arquitetura `OrganizacaoTests` barra arquivo solto na raiz, e o build barra
  namespace diferente da pasta (IDE0130).

## Consequências

**Positivas:**
- a base do domínio fica isolada e sem dependências, fácil de achar e de reaproveitar;
- cada projeto mostra os assuntos pelas pastas, e a regra é conferida no build e nos testes;
- a organização não depende de lembrar a regra a cada arquivo novo.

**Negativas e riscos:**
- mais um projeto de código e outro de testes;
- namespaces mais longos e mais `using`.

## Alternativas consideradas

- Pastas dentro do `Domain` (`Common/Primitives`, `Common/Rules`...): sem projeto novo, mas a base do domínio continuaria
  misturada com os conceitos do negócio.
- Deixar os arquivos na raiz até o projeto crescer: reorganizar depois custa mais e espalha `using` antigos.
