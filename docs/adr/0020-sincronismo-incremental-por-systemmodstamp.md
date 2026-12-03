# ADR-0020: Sincronismo incremental por `SystemModstamp`

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Contas, contatos e oportunidades precisam de uma cópia local atualizada: buscar no Salesforce, gravar ou atualizar a
tabela local, marcar quando foi sincronizado e, na próxima vez, trazer só o que mudou. O processo precisa:
- economizar chamadas à API;
- perceber exclusões;
- sobreviver a quedas no meio;
- poder ser disparado por endpoint e por horário.

## Decisão

- **Disparo:** `POST /api/v1/<objeto>/sincronizacoes` (manual) ou `SincronizarCrmJob` a cada 15 min (agendado). Os
  dois criam uma **`ExecucaoSincronizacao`** e enviam `Sincronizar<Objetos>Command` para a fila do objeto, no mesmo
  commit.
- **Sincronização completa** (`?completa=true`, só manual): lê o objeto inteiro, regrava os registros iguais e, ao
  concluir, marca como excluídos os registros locais que não vieram do Salesforce. Serve para preencher um campo novo e
  para as exclusões que a incremental não vê.
- **Uma execução por objeto:** com uma em andamento, o manual recebe 409 e o agendado pula. Execução sem progresso há
  mais de 30 min é encerrada como `Falhou` pela seguinte.
- **Leitura incremental:**
  - **marca d'água** = maior `SystemModstamp` já gravado na cópia, menos 5 min de margem;
  - `queryAll` (inclui excluídos) em ordem de `SystemModstamp, Id`, 2.000 por página;
  - **paginação por chave:** cada página começa depois do `(SystemModstamp, Id)` do último registro lido.
- **Gravação página a página,** cada uma na sua transação:
  - registro novo → insere;
  - mais novo → atualiza;
  - igual ou mais antigo → ignora;
  - `IsDeleted` → marca `ExcluidoNoCrm`;
  - `SincronizadoEm` em cada registro gravado;
  - totais somados na execução; um passo final (`Concluir<...>Request`, transação própria) faz a marcação da completa
    e conclui a execução.
- **Cópia local sem chave estrangeira** entre os objetos; a ligação é pela coluna `ContaIdCrm`.

## Consequências

**Positivas:**
- custo baixo: sem mudanças, uma chamada por objeto por ciclo;
- a marca d'água vem do próprio dado e não depende do nosso relógio;
- queda no meio retoma de onde parou;
- repetir a leitura não estraga nada.

**Negativas e riscos:**
- na incremental, exclusões só são vistas enquanto o registro está na lixeira do Salesforce (até 15 dias); *hard
  delete* não aparece. A sincronização completa cobre os dois casos, ao custo de ler o objeto inteiro;
- campos de fórmula que dependem de outro objeto podem mudar sem alterar o `SystemModstamp` e não são sincronizados;
- a carga inicial de um objeto grande custa uma chamada a cada 2.000 registros;
- a cópia fica até um ciclo atrasada.

## Alternativas consideradas

- Copiar tudo a cada ciclo: simples, mas caro em cota e lento.
- `LastModifiedDate`: não muda em alterações feitas pelo sistema; `SystemModstamp` muda sempre e é indexado.
- Change Data Capture (Pub/Sub API): quase tempo real, mas exige gRPC, controle de réplica e licença conforme o volume;
  fica como evolução.
- `getUpdated`/`getDeleted` da API REST: janela máxima de 30 dias e duas chamadas por ciclo.
- Bulk API 2.0 Query: melhor para volumes muito grandes; o port permite trocar depois.

## Referências

- [System Fields (SystemModstamp)](https://developer.salesforce.com/docs/atlas.en-us.object_reference.meta/object_reference/system_fields.htm)
- [QueryAll](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/resources_queryall.htm)
- [Date Formats and Date Literals (SOQL)](https://developer.salesforce.com/docs/atlas.en-us.soql_sosl.meta/soql_sosl/sforce_api_calls_soql_select_dateformats.htm)
- [Recycle Bin](https://help.salesforce.com/s/articleView?id=xcloud.home_delete.htm&type=5)
