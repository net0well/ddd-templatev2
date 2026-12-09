# ADR-0022: Organização do código e nomes Command e Request

- **Status:** Aceita; complementada pelo [ADR-0036](0036-sharedkernel-e-organizacao-de-pastas.md) (SharedKernel e nada solto na raiz dos projetos)
- **Data:** 2026-12-03

## Contexto

O time quer código simples e estruturado, sem arquivos com vários tipos, e quer saber pelo nome como cada caso de uso roda.

## Decisão

- **Simplicidade primeiro.** Nada de abstração que o problema atual não exija.
- **Um tipo por arquivo.**
- **Organização por tipo e, dentro dele, por assunto:**
  - `Commands/<Assunto>/<Acao>/` e `Queries/<Assunto>/<Acao>/`;
  - `TransferObjects/<Assunto>/` para os DTOs.
- **Nomes:**
  - `<Acao>Request`, `<Acao>Response`, `<Acao>Handler`, `<Acao>Validator` para o que o **mediator** executa na hora;
  - `<Acao>Command` + `<Acao>Handler` para o que vai para uma **fila**.
- **Handlers:** classes `sealed` com construtor e método `Handle`.
- **Configuração:** um `DependencyInjection.cs` na raiz de cada projeto. O `Program.cs` só chama `Add<...>()` e `Use<...>()`.
- **Sem projeto Contracts:** quem envia e quem consome são a mesma aplicação.
- **Comentários:** poucos, em português, só sobre o código ao lado.

## Consequências

**Positivas:** o nome diz se o caso de uso responde na hora ou vai para fila; tudo de um caso de uso numa pasta.

**Negativas e riscos:** mais arquivos; a regra precisa de verificação automática (teste de arquitetura).

## Alternativas consideradas

- `Command` para toda escrita: o nome deixaria de indicar se vai para fila.
- Projeto Contracts com os comandos: mais um projeto sem consumidor externo.
