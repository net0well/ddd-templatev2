# ADR-0031: Exportação assíncrona pela fila, com o arquivo guardado no PostgreSQL

- **Status:** Aceita; o papel das exportações passou ao `hub.analista` pelo [ADR-0041](0041-gestao-de-usuarios-papeis-e-auditoria.md), que trocou os papéis por assunto por `hub.analista` e `hub.admin`
- **Data:** 2026-12-03

## Contexto

Os usuários precisam baixar contas, contatos e oportunidades em CSV. Uma exportação pode ter dezenas de milhares de
linhas e levar mais tempo que uma requisição HTTP deve durar. O arquivo contém dados pessoais.

## Decisão

- **Pedido assíncrono:** `POST /api/v1/<objeto>/exportacoes?<filtros>` cria uma `Exportacao` (`Solicitada`, com os
  filtros em JSON) e envia `GerarExportacaoCommand` para a fila `gerar-exportacao`, no mesmo commit. Resposta 202 +
  `Location`.
- **Fonte:** só a **cópia local**; a exportação não gasta cota do Salesforce.
- **Geração:** `GerarExportacaoHandler` (`[NonTransactional]`) lê a cópia em fluxo, escreve o CSV pelo port
  `IGeradorCsv` (CsvHelper, no `Infrastructure`) e grava o resultado com `FinalizarExportacaoRequest`.
- **Arquivo no PostgreSQL:** coluna `bytea` da própria `exportacoes`, sem infraestrutura nova. Limite de 200 mil
  linhas; acima disso, `Falhou` pedindo filtros.
- **Acesso:** papel `crm.exportacao`; só quem pediu baixa (`GET /api/v1/exportacoes/{id}/arquivo`); outro usuário
  recebe 404.
- **Validade:** 24 horas. O `ExpirarExportacoesJob` (Hangfire, de hora em hora) apaga os arquivos vencidos com uma
  instrução em massa e marca `Expirada`.

## Consequências

**Positivas:**
- a API responde na hora, mesmo para exportações grandes;
- mostra no template o padrão de trabalho pesado em segundo plano;
- dado pessoal exportado tem dono, prazo e registro.

**Negativas e riscos:**
- arquivo grande no banco ocupa espaço e memória no download; por isso o limite de linhas e a validade curta;
- uma exportação que vai para a DLQ fica `Solicitada` até o usuário pedir de novo.

## Alternativas consideradas

- **Streaming síncrono** (`GET .../exportar` devolvendo o CSV direto): mais simples, mas presa ao tempo da requisição.
- **Armazenamento de objetos** (MinIO no dev, S3 ou Azure Blob em produção): escala melhor, mas acrescenta um
  componente e um port. É a evolução natural se as exportações crescerem.
- **Exportar direto do Salesforce** (Bulk API 2.0 Query): traria objetos sem cópia local, mas gasta cota.
