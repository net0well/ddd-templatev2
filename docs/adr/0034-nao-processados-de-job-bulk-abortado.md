# ADR-0034: Não processados de job Bulk abortado

- **Status:** Aceita
- **Data:** 2026-12-09

## Contexto

O [ADR-0021](0021-atualizacoes-rest-e-bulk.md) diz que, em job `Failed` ou `Aborted`, o hub baixa os registros não
processados (`GET /jobs/ingest/{id}/unprocessedrecords/`) e os registra como falha. O spike da Fase 0, na API v68.0,
mostrou que isso só funciona em parte:

| Situação do job | `unprocessedrecords` |
|---|---|
| `Failed` (por exemplo, coluna que não existe no CSV) | 200, com as linhas enviadas |
| `Aborted` com o CSV enviado e ainda `Open` | 500 `UNKNOWN_EXCEPTION` |
| `Aborted` depois do `UploadComplete` | 500 `UNKNOWN_EXCEPTION` |
| `Aborted` sem CSV | 500 `UNKNOWN_EXCEPTION` |

O erro se repete em qualquer momento (testado por 1 minuto, de 5 em 5 segundos) e com ou sem `Accept: text/csv`. Em job
abortado depois do `UploadComplete`, o `successfulResults` e o `failedResults` respondem 200.

O hub só aborta, ele mesmo, job que ficou `Open` numa tentativa interrompida, e logo cria outro com os mesmos registros.
Um job `Aborted` no acompanhamento vem de fora: alguém abortou na tela do Salesforce, talvez com parte dos registros já
aplicada. Além disso, o conteúdo do lote (CSV com e-mail e telefone) é apagado logo depois do envio, então o hub não
sabe mais quais registros enviou.

## Decisão

- **Job `Failed`:** continua como no ADR-0021: o hub baixa o `unprocessedrecords` e registra cada linha como
  `NAO_PROCESSADO`.
- **Job `Aborted`:** o hub **calcula** os não processados. Baixa o `successfulResults` e o `failedResults` e marca como
  `NAO_PROCESSADO` os registros enviados que não estão em nenhum dos dois. O lote vira `Falhou`.
- **Ids enviados:** a `AtualizacaoEmLote` guarda a lista de `IdCrm` enviados, sem nenhum outro campo, até ser
  finalizada. O conteúdo continua apagado depois do envio, como no ADR-0021.

Este ADR substitui, no ADR-0021, só a frase sobre os não processados de job `Aborted`.

## Consequências

**Positivas:**
- nenhum registro de um job abortado some sem aparecer como aplicado, falho ou não processado;
- os Ids enviados não são dados pessoais, então guardá-los até a finalização não muda o tratamento de privacidade.

**Negativas e riscos:**
- uma chamada a mais (`successfulResults`), só em job abortado;
- até 10.000 Ids guardados por lote Bulk enquanto ele não termina;
- se o Salesforce corrigir o 500 do `unprocessedrecords`, o cálculo continua correto, só deixa de ser necessário.

## Alternativas consideradas

- **Só um erro geral:** o lote vira `Falhou` com "job abortado no Salesforce" e as falhas do `failedResults`, sem dizer
  quais registros ficaram sem processar.
- **Tudo que não está no `failedResults` vira não processado:** sem baixar o `successfulResults`, mas marcaria como não
  processado o que foi aplicado antes do abort.
- **Só a contagem:** sem guardar Ids, uma falha geral com o número de não processados (total menos processados).

## Referências

- [Get Job Unprocessed Record Results](https://developer.salesforce.com/docs/platform/api-asynch/guide/get-job-unprocessed-results.html)
- [Get Job Successful Record Results](https://developer.salesforce.com/docs/platform/api-asynch/guide/get-job-successful-results.html)
- [Get Job Failed Record Results](https://developer.salesforce.com/docs/platform/api-asynch/guide/get-job-failed-results.html)
- [Job States](https://developer.salesforce.com/docs/platform/api-asynch/guide/bulk-api-2-job-states.html)
