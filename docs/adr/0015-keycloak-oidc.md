# ADR-0015: Keycloak como provedor de identidade

- **Status:** Aceita; complementada pelo [ADR-0035](0035-pagina-de-status-e-acesso-administrativo.md) (papel `hub.admin`); os papéis por assunto foram substituídos por `hub.analista` e `hub.admin` (composto) pelo [ADR-0041](0041-gestao-de-usuarios-papeis-e-auditoria.md)
- **Data:** 2026-12-03

## Contexto

A API precisa validar tokens de um provedor que rode localmente e on-premises, sem custo de licença.

## Decisão

- **Keycloak**, com o realm `integrationhub` versionado e importado pelo AppHost.
- **Papéis por assunto:** `crm.leitura`, `crm.atualizacao`, `crm.sincronizacao` e `crm.exportacao`.
- **Validação** com o `JwtBearer` padrão, com `Authority` e `Audience` na configuração; o
  `KeycloakRolesClaimsTransformation` converte os papéis.
- **Sem biblioteca específica do Keycloak** no código.

## Consequências

**Positivas:** gratuito; trocar de provedor é mudar a configuração e a transformação de claims.

**Negativas e riscos:** mais um componente para operar; o Audience Mapper precisa estar configurado.

## Alternativas consideradas

- Microsoft Entra ID: possível pela configuração.
- Duende IdentityServer: licença comercial.
