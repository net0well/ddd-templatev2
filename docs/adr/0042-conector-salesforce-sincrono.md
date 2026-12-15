# ADR-0042: Conector Salesforce síncrono na Api: tempos, erros, limite e auditoria

- **Status:** Aceita
- **Data:** 2026-12-14

## Contexto

A Fase 2 liga a Api ao Salesforce: consultas na hora de leads, casos, produtos e preços
([ADR-0019](0019-consultas-copia-local-ou-na-hora.md)) e a atualização imediata de contas, contatos e oportunidades
([ADR-0021](0021-atualizacoes-rest-e-bulk.md)). As duas respondem dentro da requisição HTTP de quem chama, então o
conector precisa de tempos curtos, de erros claros e de um limite que proteja a cota diária de chamadas, que é da
empresa inteira. Os tempos de 30 s por tentativa e 90 s no total, pensados para o sincronismo, deixariam quem chama
esperando demais.

O formato segue o adapter do Keycloak ([ADR-0041](0041-gestao-de-usuarios-papeis-e-auditoria.md)): opções validadas na
subida, token em memória ([ADR-0029](0029-cache-do-token-do-salesforce.md)), `DelegatingHandler`s, a resiliência padrão
da Microsoft e handlers `[NonTransactional]` ([ADR-0030](0030-salesforce-fora-da-transacao.md)).

## Decisão

### Tempos e repetições

- **10 s por tentativa e 30 s no total** em cada chamada ao Salesforce, no cliente da REST API e no cliente do token
  (`salesforce-token`). São os padrões da biblioteca, e a tentativa fica abaixo dos 20 s que o Salesforce conta como
  requisição longa.
- **Só o `GET` repete**, até 2 vezes, em erro de servidor, 429 ou tempo esgotado. O `PATCH` e o pedido de token nunca
  vão duas vezes ao Salesforce por falha; o `PATCH` só se repete depois de um 401, com um token novo.
- **Pipeline, de fora para dentro:** `SalesforceIndisponivelHandler` → `SalesforceAutenticacaoHandler` (renova o token
  no 401 e repete uma vez) → `SalesforceUsoApiHandler` (lê o `Sforce-Limit-Info` para as métricas) → resiliência
  (`AddStandardResilienceHandler`, com o disjuntor padrão da biblioteca).
- **Uma chamada por requisição:** cada rota faz exatamente uma chamada a `/services/data`, sem `COUNT()` e sem ler o
  registro antes do `PATCH`.
- **O `PATCH` espera a resposta:** depois de enviado, ele segue até o fim (até os 30 s) mesmo se quem chamou desistir, e
  o resultado vai para a auditoria.

### Erros

- **503 `comum.salesforce_indisponivel`**, com o texto "Não foi possível falar com o Salesforce. Tente de novo em alguns
  minutos.", igual em todas as rotas: erro de servidor (na API ou no pedido de token), conexão recusada, tempo
  esgotado, disjuntor aberto, 429 e o 403 `REQUEST_LIMIT_EXCEEDED` (cota diária esgotada ou requisições longas demais ao
  mesmo tempo). O `SalesforceIndisponivelHandler` traduz tudo isso e registra um `Warning`, que diz quando é o limite
  de uso da API. O código é `comum` porque o handler do conector não sabe o assunto da rota; segue o padrão do ADR-0041
  (cada sistema com o próprio código e texto).
- **422 "Recusado pelo CRM" (`comum.rejeitado_pelo_crm`)** quando o Salesforce recusa o `PATCH` com 400 (validation
  rule, campo obrigatório, campo sem permissão de edição, valor fora de uma picklist restrita). A
  `RejeitadoPeloCrmException` tem **mensagem fixa** ("O Salesforce recusou a alteração."), e os erros do Salesforce
  (`<código>: <mensagem>`, separados por `; `) vão só no `detail` da resposta: o Wolverine registra a exceção no log de
  erro, e a mensagem do Salesforce pode repetir o valor enviado.
- **404 com o código do assunto** quando o registro não existe, está na lixeira ou o id é de outro objeto (consulta com
  zero registros ou `PATCH` com 404).
- **500 `comum.erro_interno`** para o que é defeito ou configuração: 400 numa consulta, 403 que não é de cota, 401 depois
  da renovação e a credencial recusada no pedido de token. Nenhuma exceção leva o corpo da resposta, o SOQL ou o valor
  enviado; da recusa de uma consulta, só o código do erro.

### Limite das rotas que gastam cota

- **Política `salesforce`:** até 30 requisições por minuto por usuário (o `sub` do token), em janela fixa, somadas as
  10 rotas que chamam o Salesforce, com os valores em `Seguranca:RateLimit:Salesforce` (`Limite` e `Janela`). Acima
  disso, 429 `comum.limite_requisicoes` com `Retry-After`, sem chamar o Salesforce. As rotas de status, de usuários e
  de auditoria ficam só com o limite `por-usuario`.

### Auditoria

- **Atualização imediata:** cada `PATCH` que passa da validação e da autorização grava um registro com a ação
  `Atualizar`, o objeto (`Conta`, `Contato` ou `Oportunidade`), o idCrm no `alvoId` e os nomes dos campos enviados,
  sem os valores, com `Sucesso` (204) ou `Falha` (404, 422, 503 e 500). Todo `PATCH` válido vai ao Salesforce e grava
  o registro, mesmo com os valores que o registro já tem.
- **Consultas:** as consultas de leads, casos, produtos e preços também gravam um registro, com a ação `Consultar`, o
  objeto (`Lead`, `Caso`, `Produto` ou `PrecoProduto`) e o idCrm quando a rota tem `{idCrm}`, com `Sucesso` (200,
  inclusive lista vazia) ou `Falha` (404, 503 e 500), sem filtros, SOQL, paginação e sem os valores lidos.
- **O que não grava:** o 400 da validação, o 401, o 403 e o 429, que recusam antes do handler.

### Processos e limites aceitos

- **Jobs sem o conector até a Fase 3:** só a Api registra o conector e recebe as credenciais do Salesforce (o AppHost as
  passa só para ela). O Jobs volta a registrar o conector quando o primeiro job o usar.
- **Picklists sem restrição:** `Industry` (setor) e `StageName` (etapa) são campos padrão que o Salesforce não deixa
  restringir à lista de valores. O hub não confere a lista: um valor fora dela é gravado, e só a picklist restrita volta
  como 422.

## Consequências

**Positivas:**
- quem chama recebe resposta em até 30 s (no pior caso, com a renovação depois do 401, duas janelas mais o pedido do
  token) e sabe pelo código se deve tentar de novo (503 e 429) ou corrigir o pedido (400, 404 e 422);
- um cliente com defeito em laço gasta no máximo 30 chamadas por minuto da cota;
- a trilha de auditoria responde quem alterou e quem consultou cada registro do Salesforce pelo hub;
- nenhum valor enviado ao Salesforce, SOQL ou corpo de resposta vai para o log;
- o segredo do Salesforce fica só no processo que o usa.

**Negativas e riscos:**
- com o tempo esgotado no `PATCH`, a resposta é 503 e a auditoria grava `Falha`, mas o Salesforce pode ter aplicado a
  alteração; repetir o mesmo `PATCH` é seguro;
- se a gravação do `Sucesso` falhar depois do 204 do Salesforce, a resposta é 500 sem registro, com a alteração feita;
- a consulta passa a depender do banco para gravar o registro, e a auditoria recebe até 30 registros por minuto por
  usuário; a retenção fica para a Fase 5;
- o 400 da validação também conta no limite `salesforce`, porque o limitador roda antes do handler;
- os contadores do limite ficam na memória de cada réplica da Api;
- numa org sem a picklist restrita, um setor ou uma etapa fora da lista é gravado;
- a Fase 3 precisa registrar o conector no Jobs (ou no `Workers` e no `Scheduler`), com as credenciais, e manter as
  políticas de erro do Wolverine longe dos `Request`, para o `PATCH` não ser repetido.

## Alternativas consideradas

- **Os tempos do sincronismo (30 s por tentativa, 90 s no total):** seguros para um job, longos demais para uma
  requisição síncrona.
- **Repetir também o `PATCH` e o pedido de token:** o Salesforce não diz se aplicou a alteração que demorou, e a
  repetição alongaria a espera de quem chama.
- **503 com o código do assunto da rota** (`leads.salesforce_indisponivel`): o handler do conector não conhece a rota;
  exigiria traduzir a exceção em cada handler.
- **Código próprio para a cota esgotada ou 429 repassado a quem chama:** a ação de quem chama é a mesma (tentar mais
  tarde); o motivo fica no log e na métrica de uso da API.
- **Mensagem do Salesforce na exceção da recusa:** mais fácil de ler no log, mas levaria o valor enviado ao log de erro
  do Wolverine.
- **Auditar só as atualizações:** a trilha não diria quem leu os dados pessoais de leads e casos.
- **Conferir as picklists pela descrição do objeto** (guardada em cache): uma chamada a mais por período e uma cópia da
  lista que pode ficar velha.
- **Registrar o conector no Jobs desde já:** a validação na subida exigiria as credenciais num processo que não fala
  com o Salesforce.

## Referências

- [Limites de API do Salesforce](https://developer.salesforce.com/docs/atlas.en-us.salesforce_app_limits_cheatsheet.meta/salesforce_app_limits_cheatsheet/salesforce_app_limits_platform_api.htm)
- [Resiliência HTTP no .NET](https://learn.microsoft.com/dotnet/core/resilience/http-resilience)
- [Rate limiting no ASP.NET Core](https://learn.microsoft.com/aspnet/core/performance/rate-limit?view=aspnetcore-10.0)
