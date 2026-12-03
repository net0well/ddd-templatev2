# ADR-0023: Injeção por interfaces de ciclo de vida (Scrutor)

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Registrar cada repositório, query service e adapter à mão no `DependencyInjection.cs` é repetitivo e fácil de esquecer.

## Decisão

- **Interfaces marcadoras** em `Application/Common/Lifetimes`: `IInjectScoped`, `IInjectTransient` e `IInjectSingleton`.
- **A classe declara o próprio ciclo de vida** implementando uma delas
  (`ContaRepository : IContaRepository, IInjectScoped`).
- **Registro:** uma extensão `AddServicosMarcados(assembly)` usa o **Scrutor** (7.x, MIT) para registrar pelas interfaces
  implementadas. Cada `DependencyInjection.cs` chama a extensão para o próprio assembly.
- **Não são marcados:** `DbContext`, `HttpClient` tipado, `DelegatingHandler`, options, handlers e jobs.
- **Registro pelo tipo, nunca por lambda:** o Wolverine descobre que um handler usa o banco pelas dependências
  registradas; um repositório registrado por lambda esconde o `DbContext` e deixa o handler sem transação.
- **Uma implementação por interface,** garantida por teste de arquitetura.

## Consequências

**Positivas:** classe nova registrada sem tocar no `DependencyInjection.cs`; ciclo de vida visível na própria classe.

**Negativas e riscos:** o registro fica implícito; duas implementações da mesma interface seriam um erro silencioso,
mitigado pelo teste.

## Alternativas consideradas

- Registro manual: explícito, mas repetitivo.
- Varredura própria com reflection: código nosso para manter.
