# ADR-0037: Testes de arquitetura próprios

- **Status:** Aceita
- **Data:** 2026-12-09

## Contexto

O [ADR-0026](0026-bibliotecas-de-teste.md) escolheu o ArchUnitNET para os testes de arquitetura. Na Fase 0, as primeiras
regras foram sobre os **projetos e arquivos**, não sobre tipos: quem referencia quem, que pacotes cada projeto usa, um
tipo por arquivo e, na Fase 1, nada solto na raiz dos projetos. O ArchUnitNET analisa tipos de assemblies compilados e
não lê `.csproj` nem a árvore de pastas, então essas regras foram escritas com xUnit e Shouldly, lendo os `.csproj`
(XML), os assemblies (reflexão) e o código-fonte (Roslyn). As regras sobre tipos que já existem (controllers versionados,
uma implementação por interface marcada com `IInject*`) couberam no mesmo estilo, com poucas linhas.

## Decisão

- **Testes de arquitetura próprios** no `IntegrationHub.ArchitectureTests`, com xUnit v3 e Shouldly:
  - `.csproj` lidos como XML (referências de projeto, pacotes e frameworks);
  - assemblies de `src/` por reflexão (tipos, atributos, herança);
  - código-fonte pelo Roslyn (`Microsoft.CodeAnalysis.CSharp`), para regras de arquivo.
- **ArchUnitNET fora por enquanto.** Volta se uma regra sobre tipos (por exemplo, o que cada handler chama) ficar difícil
  de escrever por reflexão; a versão já está na tabela de pacotes.

## Consequências

**Positivas:** um estilo só para todas as regras, inclusive as de projeto e de arquivo; nenhuma biblioteca a mais para o
time aprender.

**Negativas e riscos:** regras sobre chamadas entre tipos (por exemplo, handler com `[NonTransactional]` que não chama
`SendAsync`) dão mais trabalho por reflexão ou Roslyn do que com o ArchUnitNET.

## Alternativas consideradas

- ArchUnitNET para as regras de tipo e testes próprios para as de projeto e arquivo: dois estilos para a mesma pasta de
  testes.
- NetArchTest: mesma limitação do ArchUnitNET para `.csproj` e arquivos.
