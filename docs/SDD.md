# Desenvolvimento orientado a especificação (SDD)

Toda funcionalidade nasce de uma **spec** aprovada, com critérios de aceite testáveis, vira uma lista de **tarefas**
pequenas que seguem as receitas do [GUIA-DE-IMPLEMENTACAO.md](GUIA-DE-IMPLEMENTACAO.md), e só então código. Cada
critério tem um teste que prova o comportamento, e a entrega só termina quando essas provas passam no último commit.
Bug segue o caminho curto: **avaliar → corrigir → testar**.

```
ideia ─► Specify (spec) ─► Design (se houver decisão de arquitetura) ─► Tasks (tarefas e provas) ─► Execute ─► verificação ─► PR
            aprovação                                                       aprovação
```

## 1. Ferramenta

O projeto usa o **TLC Spec-Driven** (Tech Leads Club). As funcionalidades 001 e 002 (fundação e spike do Wolverine)
foram feitas com o GitHub Spec Kit e ficam só como histórico.

| | TLC Spec-Driven |
|---|---|
| Etapas | **Specify** e **Execute** sempre; **Design** e **Tasks** quando o tamanho pede |
| Onde fica | `.specs/STATE.md` (decisões do projeto) e `.specs/features/<nome>/` (`spec.md`, `context.md`, `design.md`, `tasks.md`, `proofs.md`, `verification.md`) |
| Aprovações | Duas por funcionalidade: a spec e as tarefas |
| Validações | Scripts da ferramenta conferem a spec, as tarefas, a mensagem de cada commit e as provas no fim |

**Tamanho da funcionalidade:**

| Tamanho | Spec | Design | Tarefas |
|---|---|---|---|
| Pequena (até 3 arquivos) | Uma linha | Não | Implícitas |
| Média (menos de 10 tarefas) | Curta | No próprio plano | Implícitas |
| Grande (vários componentes) | Completa, com IDs de requisito | Arquitetura e componentes | Lista completa com dependências |
| Complexa (dúvida ou domínio novo) | Completa, com as dúvidas discutidas antes | Pesquisa e arquitetura | Lista por fases |

**Regras:**
- specs, tarefas e provas ficam em `.specs/` e **não são versionados**. O que vale para o projeto vai para `docs/`
  (arquitetura, domínio, convenções) e para os ADRs, no PR da funcionalidade;
- toda dúvida de negócio, escopo ou desvio é perguntada **antes** de a spec ir para aprovação; uma suposição nunca
  substitui uma resposta;
- desviar de um ADR exige um ADR novo antes da implementação.

## 2. O que ler em cada etapa

| Etapa | Ler antes |
|---|---|
| Specify | [README](../README.md), [GLOSSARIO.md](GLOSSARIO.md), [DOMINIO.md](DOMINIO.md), [PADROES-API.md](PADROES-API.md) |
| Design e Tasks | Tudo da spec + [ARQUITETURA.md](ARQUITETURA.md), [CONVENCOES-CODIGO.md](CONVENCOES-CODIGO.md), [GUIA-DE-IMPLEMENTACAO.md](GUIA-DE-IMPLEMENTACAO.md) e o documento do tema ([CONECTORES.md](CONECTORES.md), [FILAS.md](FILAS.md), [JOBS.md](JOBS.md)) |
| Execute | As tarefas + o arquivo equivalente de Conta no código + as [armadilhas](GUIA-DE-IMPLEMENTACAO.md#11-armadilhas-conhecidas) do tema |
| Revisão | [Checklist de revisão](GUIA-DE-IMPLEMENTACAO.md#12-checklist-de-revisão) |

## 3. Etapas

### Specify

- Descreve **o quê** e **por quê**, sem código, com os termos do glossário.
- Cada critério de aceite segue um padrão **EARS** (`WHEN ... THEN ... SHALL`, `IF ... THEN`, `WHILE`), com valores
  concretos (status, código de erro, limite) e um ID rastreável (`SINC-01`).
- Responde a todas as perguntas da seção 4. O que não tem resposta é perguntado antes da aprovação.
- Fora do escopo fica escrito, para a funcionalidade não crescer no meio do caminho.

### Design

- Só quando há decisão de arquitetura ou padrão novo. Segue a receita do
  [guia](GUIA-DE-IMPLEMENTACAO.md#1-mapa-que-receita-usar): arquivos na ordem da receita, com o que muda em cada um.
- Diz o custo de API do Salesforce (chamadas por operação e por dia) e como cada operação pode ser repetida sem efeito
  duplicado.

### Tasks

- Uma tarefa por entrega (um arquivo, um componente, um endpoint), na ordem da receita, com dependências explícitas.
- Cada tarefa traz os testes dela, o portão (build e testes) e a mensagem do commit.
- Cada critério da spec ganha uma **prova**: o comando de teste do projeto e a linha que o teste imprime quando passa.
- Tarefa de banco: gerar a migration e revisar o SQL; **nunca** aplicar fora do banco local.

### Execute

- Uma tarefa por vez: testes derivados da spec, implementação mínima, portão verde e **um commit semântico por tarefa**,
  dizendo só o que foi feito.
- Segue os [princípios do README](../README.md#princípios-inegociáveis) e as convenções; copia o padrão de Conta.
- Comentários só o essencial, em português, sem citar spec, tarefas ou ADRs.
- A cada tarefa: `dotnet build` sem warnings e `dotnet test` verde. Endpoint novo ou alterado também é chamado de
  verdade, no navegador, com a aplicação rodando no Aspire.
- Se a realidade (documentação oficial ou comportamento observado) contradisser a spec, a spec e os docs são corrigidos
  e a mudança é informada antes de seguir.
- **Verificação no fim:** as provas rodam no último commit e alguém que não escreveu o código confere se cada teste
  falharia se o critério fosse falso. Cada achado é corrigido com um commit.
- **Segurança no fim:** revisão das boas práticas de segurança sobre o que mudou, junto com
  [SEGURANCA.md](SEGURANCA.md); achados críticos e altos são corrigidos antes do PR.

### Bug

1. **Avaliar:** reproduzir, achar a causa e escrever o teste que falha.
2. **Corrigir:** a menor mudança que resolve a causa.
3. **Testar:** o teste novo passa e os outros continuam verdes; se a causa era uma armadilha nova, ela entra no
   [guia](GUIA-DE-IMPLEMENTACAO.md#11-armadilhas-conhecidas).

## 4. Perguntas que a spec responde

```markdown
## Quem usa
Papéis do Keycloak (hub.analista, que só lê e exporta, ou hub.admin, que altera e administra) ou job agendado.

## Comportamento
Passo a passo do ponto de vista de quem usa, incluindo o caminho feliz e os desvios (critérios EARS).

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

## Fora do escopo
O que fica de fora de propósito.
```

## 5. Exemplo resumido

**Spec:** "Exportar oportunidades ganhas do mês" (resumo):
- **Quem usa:** papel `hub.analista`.
- **Critério:** `EXP-01: WHEN um usuário com hub.analista pede POST /api/v1/oportunidades/exportacoes?ganha=true&fechadaDe=2026-11-01&fechadaAte=2026-11-30 THEN a API SHALL responder 202`; `EXP-02: IF fechadaDe > fechadaAte THEN a API SHALL responder 400`.
- **Salesforce:** nenhuma chamada (lê a cópia local).
- **Dados locais:** filtros novos no `FiltroOportunidadesDto`; índice em `data_fechamento`.
- **Repetição:** pedir duas vezes gera duas exportações independentes.
- **Dados pessoais:** nenhum dado de contato no arquivo.

**Design:** não precisa; usa as receitas [4](GUIA-DE-IMPLEMENTACAO.md#4-novo-filtro-numa-cópia-local) (filtros e
índice) e [10](GUIA-DE-IMPLEMENTACAO.md#10-exportação-de-outro-objeto) (só os filtros mudam).

**Tarefas:**
1. Filtros no DTO e no validator, com testes (prova de EXP-02).
2. Condições no `OportunidadeQueries.Filtrar`, índice e migration, com teste de integração (prova de EXP-01).
3. Documentação ([PADROES-API.md](PADROES-API.md)) e checklist de revisão.

## 6. Rotina

1. Branch a partir da `main` atualizada (`feat/<nome-curto>` ou `fix/<nome-curto>`).
2. Spec, com as dúvidas respondidas, e **aprovação**.
3. Tarefas com as provas e **aprovação**.
4. Execução tarefa a tarefa, com um commit por tarefa, sem parar, exceto se o build ou os testes falharem, se o plano
   precisar mudar, se surgir desvio de ADR ou uma dúvida de negócio.
5. Verificação das provas, revisão de segurança e [checklist](GUIA-DE-IMPLEMENTACAO.md#12-checklist-de-revisão).
6. PR para a `main`.

## 7. Referências

- [TLC Spec-Driven](https://agent-skills.techleads.club/skills/tlc-spec-driven/) (Tech Leads Club)
- [EARS](https://alistairmavin.com/ears/) (Easy Approach to Requirements Syntax)
- [GitHub Spec Kit](https://github.com/github/spec-kit), usado nas funcionalidades 001 e 002
