# ADR-0021: Atualização imediata pela REST e lotes em endpoints separados (sObject Collections e Bulk API 2.0)

- **Status:** Aceita; o trecho de job `Aborted` foi substituído pelo [ADR-0034](0034-nao-processados-de-job-bulk-abortado.md)
- **Data:** 2026-12-03

## Contexto

A API precisa alterar contas, contatos e oportunidades no Salesforce, às vezes um registro, às vezes milhares. Pela
documentação oficial:

- toda chamada HTTP (REST, sObject Collections ou Bulk) conta no limite diário de API da org;
- o Bulk API 2.0 gasta de 5 a 10 chamadas por lote (criar, enviar, fechar, consultar e baixar resultados), mais um bloco
  do limite diário de 15.000; o resultado demora minutos;
- o sObject Collections altera até 200 registros numa chamada, de forma síncrona, com resultado por registro;
- o Salesforce recomenda: *"Any data operation that includes more than 2,000 records is a good candidate for Bulk API
  2.0"*; abaixo disso, chamadas REST agrupadas (Composite ou sObject Collections).

## Decisão

- **Atualização imediata** de um registro: `PATCH /api/v1/<objeto>/{idCrm}`, que chama o REST
  `PATCH /sobjects/<Objeto>/{id}` na hora. Resposta 204, 404, 422 (recusa do Salesforce) ou 503.
- **Atualização em lote, com um endpoint por via.** Quem chama escolhe a via pelo endpoint; os dois são assíncronos
  pela fila `enviar-atualizacao-em-lote`:
  - **`POST /api/v1/<objeto>/atualizacoes-em-lote`:** sObject Collections, até `MaximoDeRegistrosCollections` (2.000)
    registros, em grupos de 200, `allOrNone: false`; o lote termina no próprio handler, em segundos;
  - **`POST /api/v1/<objeto>/atualizacoes-em-massa`:** Bulk API 2.0 (`update`, CSV), até `MaximoDeRegistrosBulk`
    (10.000) registros, acompanhado por job do Hangfire a cada minuto.
- **Acompanhamento único:** as duas vias criam uma `AtualizacaoEmLote` com a `Via` gravada e são acompanhadas pelo mesmo
  `GET /api/v1/atualizacoes-em-lote/{id}`. O Swagger orienta: até 2.000 registros, Collections; acima disso, Bulk.
- **Um DTO de campos por objeto** (`Campos<Objeto>Dto`), usado nos três caminhos; campo `null` não muda. Texto vazio e
  `#N/A` são recusados, para nenhum caminho apagar um campo sem querer.
- **Registro do lote** numa `AtualizacaoEmLote` (`Via`, `Status`, falhas por registro). O conteúdo (JSON ou CSV) é gerado
  no pedido e apagado depois do envio.
- **Repetição segura do Bulk:** o `JobIdCrm` é gravado logo depois de criar o job. Uma nova tentativa consulta o job: se
  ele já foi fechado, só passa a acompanhá-lo; se ficou aberto, aborta e cria outro. Em job `Failed` ou `Aborted`, os
  registros não processados são baixados e registrados como falha (em `Aborted`, calculados pelo hub: ver
  [ADR-0034](0034-nao-processados-de-job-bulk-abortado.md)).

## Consequências

**Positivas:**
- mostra os três caminhos no template, cada um com o seu endpoint, limite e resposta documentados no Swagger;
- quem chama decide entre resultado em segundos (Collections) e volume com poucas chamadas (Bulk);
- lote pequeno custa 1 chamada a cada 200 registros; lote grande custa poucas chamadas, qualquer que seja o tamanho;
- o mesmo job do Bulk nunca é aplicado duas vezes.

**Negativas e riscos:**
- dois endpoints de lote por objeto para manter e testar;
- quem chama precisa escolher bem: um lote pequeno pelo Bulk gasta mais chamadas e demora minutos;
- reenviar um lote Collections interrompido reaplica os grupos já enviados (mesmos valores, mesmo resultado final, mas
  triggers e fluxos do Salesforce rodam de novo);
- limpar campo, `insert` e `upsert` ficam para depois.

## Alternativas consideradas

- **Um endpoint só, com a via escolhida pela quantidade:** quem chama não precisa conhecer as vias, mas não controla o
  tempo de resposta nem o custo, e o contrato muda de comportamento conforme o tamanho do lote.
- **Parâmetro no mesmo endpoint** (`via=collections|bulk`): mesma escolha, mas escondida num parâmetro, com limites e
  respostas diferentes no mesmo endpoint.
- **Sempre Bulk:** um caminho só, mas lote pequeno fica caro e lento, contra a recomendação do Salesforce.
- **REST um registro por chamada para lotes:** 1 chamada por registro, inviável para volume.
