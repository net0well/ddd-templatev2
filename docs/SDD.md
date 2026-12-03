# Desenvolvimento orientado a especificação (SDD)

Toda funcionalidade nasce de uma **spec** aprovada, vira um **plano** que segue as receitas do
[GUIA-DE-IMPLEMENTACAO.md](GUIA-DE-IMPLEMENTACAO.md), depois uma lista de **tarefas** pequenas, e só então código.
Bug segue o caminho curto: **avaliar → corrigir → testar**.

```
ideia ─► spec (o quê e por quê) ─► esclarecer dúvidas ─► plano (como, seguindo as receitas) ─► tarefas ─► implementação ─► revisão
```

## 1. Ferramenta

O projeto usa o **GitHub Spec Kit**, porque as Fases 0 a 4 do roadmap são funcionalidades novas.

| | GitHub Spec Kit |
|---|---|
| Instalação | `uv tool install specify-cli` e `specify init` |
| Onde fica | `.specify/memory/constitution.md` e `specs/NNN-nome/` (`spec.md`, `plan.md`, `research.md`, `data-model.md`, `contracts/`, `tasks.md`) |
| Etapas | `constitution`, `specify`, `clarify`, `plan`, `tasks`, `analyze`, `implement` |

**Regras:**
- specs, planos e tarefas ficam na pasta da ferramenta e **não são versionados**. O que vale para o projeto vai para
  `docs/` (arquitetura, domínio, convenções) e para os ADRs, no PR da funcionalidade;
- a constituição do Spec Kit **aponta** para os [princípios do README](../README.md#princípios-inegociáveis), para as
  [convenções](CONVENCOES-CODIGO.md) e para este fluxo, sem copiar o conteúdo, para não haver duas versões das regras;
- se o projeto passar a ter mais mudanças contínuas do que funcionalidades novas, o
  [OpenSpec](https://github.com/Fission-AI/OpenSpec) é a alternativa; a estrutura da spec (seção 4) continua a mesma.

## 2. O que ler em cada etapa

| Etapa | Ler antes |
|---|---|
| Spec | [README](../README.md), [GLOSSARIO.md](GLOSSARIO.md), [DOMINIO.md](DOMINIO.md), [PADROES-API.md](PADROES-API.md) |
| Plano | Tudo da spec + [ARQUITETURA.md](ARQUITETURA.md), [CONVENCOES-CODIGO.md](CONVENCOES-CODIGO.md), [GUIA-DE-IMPLEMENTACAO.md](GUIA-DE-IMPLEMENTACAO.md) e o documento do tema ([CONECTORES.md](CONECTORES.md), [FILAS.md](FILAS.md), [JOBS.md](JOBS.md)) |
| Tarefas e implementação | O plano + o arquivo equivalente de Conta no código + as [armadilhas](GUIA-DE-IMPLEMENTACAO.md#11-armadilhas-conhecidas) do tema |
| Revisão | [Checklist de revisão](GUIA-DE-IMPLEMENTACAO.md#12-checklist-de-revisão) |

## 3. Etapas

### Spec

- Descreve **o quê** e **por quê**, sem código.
- Usa os termos do glossário.
- Responde a todas as perguntas da seção 4. Uma pergunta sem resposta vira item de "Dúvidas" e é esclarecida antes do
  plano.

### Plano

- Diz **como**, seguindo a receita do [guia](GUIA-DE-IMPLEMENTACAO.md#1-mapa-que-receita-usar): lista de arquivos na
  ordem da receita, com o que muda em cada um.
- Aponta qualquer desvio das convenções ou de um ADR. **Desvio exige ADR novo** antes da implementação.
- Diz o custo de API do Salesforce (chamadas por operação e por dia) e o efeito na cota.
- Diz como cada operação pode ser repetida sem efeito duplicado.

### Tarefas

- Uma tarefa por passo da receita (ou por grupo pequeno de passos da mesma camada), na ordem da receita.
- Cada tarefa traz os testes dela e termina compilando.
- Tarefa de banco: gerar a migration e revisar o SQL; **nunca** aplicar fora do banco local.
- Última tarefa: documentação (DOMINIO, PADROES-API, FILAS, JOBS, SEGURANCA, glossário) e checklist de revisão.

### Implementação

- Segue os [princípios do README](../README.md#princípios-inegociáveis) e as convenções; copia o padrão de Conta.
- Comentários só o essencial, em português, sem citar spec, plano, tarefas ou ADRs.
- Commits semânticos pequenos, um assunto por commit, dizendo só o que foi feito.
- A cada tarefa: `dotnet build` sem warnings e `dotnet test` verde.
- Se a documentação oficial de uma biblioteca contradisser o plano, para e atualiza o plano (e o ADR, se for o caso).

### Bug

1. **Avaliar:** reproduzir, achar a causa e escrever o teste que falha.
2. **Corrigir:** a menor mudança que resolve a causa.
3. **Testar:** o teste novo passa e os outros continuam verdes; se a causa era uma armadilha nova, ela entra no
   [guia](GUIA-DE-IMPLEMENTACAO.md#11-armadilhas-conhecidas).

## 4. Modelo de spec

```markdown
# <Nome da funcionalidade>

## Objetivo
O problema de negócio e o resultado esperado, em 2 a 4 frases.

## Quem usa
Papéis do Keycloak (crm.leitura, crm.atualizacao, crm.sincronizacao, crm.exportacao) ou job agendado.

## Comportamento
Passo a passo do ponto de vista de quem usa, incluindo o caminho feliz e os desvios.

## Endpoints
| Método e rota | Papel | Entrada | Sucesso | Erros (status e `codigo`) |

## Salesforce
- Objetos e campos (nome da API) lidos e alterados.
- Forma de chamada: consulta na hora, leitura incremental, atualização imediata, Collections ou Bulk.
- Custo de API: chamadas por operação e estimativa por dia.
- Permissões novas para o usuário de integração.

## Dados locais
Tabelas, colunas (tipo e tamanho), índices e o que é gravado em cada passo.

## Filas e jobs
Commands, filas, jobs e intervalos. Para cada fila: o que fica no banco se a mensagem for para a DLQ e quem resolve.

## Regras de negócio
| Regra | Código | Quando é violada |

## Repetição e concorrência
O que acontece se o pedido, a mensagem ou o job rodarem duas vezes, ou ao mesmo tempo.

## Dados pessoais
Que dados pessoais passam ou ficam guardados, por quanto tempo e quem acessa.

## Observabilidade
Métricas, logs (sem dados pessoais) e alertas novos.

## Testes
Casos de domínio, aplicação, conector e integração.

## Fora do escopo
O que fica de fora de propósito.

## Dúvidas
Perguntas em aberto (precisam de resposta antes do plano).
```

## 5. Exemplo resumido

**Spec:** "Exportar oportunidades ganhas do mês" (resumo):
- **Quem usa:** papel `crm.exportacao`.
- **Endpoint:** `POST /api/v1/oportunidades/exportacoes?ganha=true&fechadaDe=2026-11-01&fechadaAte=2026-11-30` → 202;
  erros 400 (datas inválidas) e 403.
- **Salesforce:** nenhuma chamada (lê a cópia local).
- **Dados locais:** filtros novos no `FiltroOportunidadesDto`; índice em `data_fechamento`.
- **Repetição:** pedir duas vezes gera duas exportações independentes.
- **Dados pessoais:** nenhum dado de contato no arquivo.

**Plano:** receitas [4](GUIA-DE-IMPLEMENTACAO.md#4-novo-filtro-numa-cópia-local) (filtros e índice) e
[10](GUIA-DE-IMPLEMENTACAO.md#10-exportação-de-outro-objeto) (já existe para oportunidades; só os filtros mudam).

**Tarefas:**
1. Filtros no DTO e no validator, com testes.
2. Condições no `OportunidadeQueries.Filtrar`, índice e migration, com teste de integração.
3. Documentação ([PADROES-API.md](PADROES-API.md)) e checklist de revisão.

## 6. Rotina

**Uma vez só, depois do `specify init`:** criar a constituição apontando para as regras que já existem, sem copiá-las
(os princípios do README, as convenções e este fluxo), e incluir que todo plano segue as receitas do
[guia](GUIA-DE-IMPLEMENTACAO.md), que desviar de um ADR exige um ADR novo e que migrations nunca são aplicadas fora do
banco local.

**Dia a dia:**
1. Branch a partir da `main` atualizada (`feat/<nome-curto>` ou `fix/<nome-curto>`).
2. Spec, esclarecimentos, plano, tarefas e análise, com aprovação ao fim de cada etapa.
3. Implementação em blocos pequenos de tarefas: build sem warnings, testes verdes e commits semânticos a cada bloco.
4. Revisão pelo [checklist](GUIA-DE-IMPLEMENTACAO.md#12-checklist-de-revisão) e PR para a `main`.

## 7. Referências

- [GitHub Spec Kit](https://github.com/github/spec-kit) e [comandos](https://github.github.io/spec-kit/reference/agentic-sdd.html)
- [OpenSpec](https://github.com/Fission-AI/OpenSpec) e [conceitos](https://github.com/Fission-AI/OpenSpec/blob/main/docs/concepts.md)
