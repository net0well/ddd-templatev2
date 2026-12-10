# ADR-0008: Hangfire só para trabalho por horário

- **Status:** Aceita; o painel com autenticação Basic na Api foi substituído pelo [ADR-0035](0035-pagina-de-status-e-acesso-administrativo.md) (painel no projeto Web, com o papel `hub.admin`; entra na Fase 4, pelo [ADR-0038](0038-projeto-web-administrativo.md))
- **Data:** 2026-12-03

## Contexto

Parte do trabalho depende do relógio, não de um acontecimento:
- sincronizar contas, contatos e oportunidades a cada 15 minutos;
- acompanhar os lotes enviados ao Bulk API do Salesforce até terminarem;
- apagar os arquivos de exportação vencidos.

Também é útil ter um painel com o histórico das execuções.

## Decisão

- **Hangfire 1.8** (LGPL v3, uso comercial gratuito) com **Hangfire.PostgreSql**, no schema `hangfire` do banco da aplicação.
- **Servidor no processo `Jobs`:** os jobs recorrentes são registrados na subida com `IRecurringJobManager.AddOrUpdate`,
  no fuso `America/Sao_Paulo`.
- **Painel na Api** (`/hangfire`), com **autenticação Basic**: usuário e senha na configuração, e a senha fora do repositório.
- **Só trabalho por horário.** Tudo que é imediato vai pelas filas do RabbitMQ.
- **Jobs finos:** só chamam o mediator. Usam `[DisableConcurrentExecution]` e `[AutomaticRetry(Attempts = 0)]`.

## Consequências

**Positivas:**
- agendamento confiável entre réplicas;
- histórico e falhas visíveis no painel;
- regra testável no handler.

**Negativas e riscos:**
- duas ferramentas de segundo plano (Hangfire e Wolverine), com papéis separados por regra;
- o painel com autenticação Basic exige HTTPS e, em produção, restrição de rede.

## Alternativas consideradas

- Agendamento recorrente do Wolverine: dispensaria o Hangfire, mas sem painel e com menos controle das execuções.
- Quartz.NET: mais configuração e sem painel pronto.
- Hangfire também para trabalho imediato: dois jeitos de fazer a mesma coisa.
