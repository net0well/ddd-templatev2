# ADR-0018: Um projeto de conector por sistema externo; na v1, só o Salesforce

- **Status:** Aceita; complementada pelo [ADR-0041](0041-gestao-de-usuarios-papeis-e-auditoria.md) (o adapter do Keycloak, provedor de identidade, fica no projeto `IntegrationHub.Identity`, fora dos conectores)
- **Data:** 2026-12-03

## Contexto

Cada sistema externo tem API, autenticação, limites e instabilidades próprios, que não podem se espalhar pela aplicação.
Na v1, o único sistema externo é o **Salesforce**, que tem API gratuita para desenvolvimento (org Developer Edition) e
cobre consulta, leitura incremental e atualização em massa.

## Decisão

- **Só o Salesforce na v1.** O hexágono fica pronto para receber outro sistema.
- **Ports** em `Application/Ports`, por assunto (`ICrmContaPort`, `ICrmLeadPort`, `ICrmAtualizacaoEmLotePort`):
  - o que vira entidade sai como record do domínio (`DadosConta`);
  - o que só é exibido sai como DTO do hub (`LeadDto`).
- **Um projeto por sistema** (`IntegrationHub.Connectors.Salesforce`), dependendo só do `Application`, com:
  - adapters marcados com `IInjectScoped`;
  - `HttpClient` tipado com autenticação e Polly;
  - `ExternalModels/` e `Mappers/`.
- **A chamada é direta (HTTPS);** quando há fila, ela fica antes da chamada, dentro do hub.
- **O conector não acessa o banco.**
- **Outro sistema** é outro projeto de conector, registrado na Api e no Jobs.

## Consequências

**Positivas:**
- o Salesforce isolado com as próprias dependências (HybridCache, CsvHelper);
- um único sistema externo mantém o template pequeno e testável com uma org gratuita.

**Negativas e riscos:** os nomes dos ports (`ICrm*`) assumem um CRM; um sistema de outro tipo terá ports próprios.

## Alternativas consideradas

- Pastas no `Infrastructure`: mistura as dependências de todos os sistemas.
