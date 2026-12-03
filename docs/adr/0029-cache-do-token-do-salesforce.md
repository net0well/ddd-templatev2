# ADR-0029: Cache do token do Salesforce com HybridCache

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

O hub autentica no Salesforce com OAuth client credentials (External Client App). Pedir um token a cada chamada
desperdiçaria chamadas e tempo de resposta. A resposta do token **não traz `expires_in`** nem refresh token. O token
vale pelo tempo de sessão definido na política do app, no perfil do usuário ou nas configurações da org, nessa ordem
(padrão de 2 h), e a validade é renovada a cada uso.

## Decisão

- **`SalesforceTokenProvider`** (singleton) guarda o token no **HybridCache**, em memória, pelo tempo de
  `Conectores:Salesforce:DuracaoDoToken` (padrão 50 min, menor que a sessão da org).
- **`SalesforceAutenticacaoHandler`** (`DelegatingHandler`) coloca o Bearer em toda chamada. Num **401**, descarta o
  token do cache, pede outro e repete a chamada **uma vez**. Um segundo 401 é erro.
- **Cache por processo**, sem cache distribuído: a entrada usa `HybridCacheEntryFlags.DisableDistributedCache`, porque o
  HybridCache passaria a usar sozinho um `IDistributedCache` registrado no futuro. O token nunca sai da memória.
- **Métrica** de tokens pedidos, para perceber se o cache deixou de funcionar.

## Consequências

**Positivas:**
- um pedido de token a cada ~50 min por processo;
- chamadas simultâneas com o cache vazio fazem um pedido só (proteção do HybridCache);
- sessão encerrada antes do previsto é coberta pelo 401.

**Negativas e riscos:**
- a validade é uma configuração, não um dado do Salesforce: se a org reduzir o tempo de sessão, o 401 cobre, mas com
  uma chamada perdida até ajustar a configuração;
- cada réplica tem o seu token.

## Alternativas consideradas

- `IMemoryCache`: sem proteção contra pedidos simultâneos.
- Cache distribuído (Redis): um token compartilhado, mas o token sairia do processo e seria mais uma peça.
- Ler a validade pela introspecção do token: uma chamada a mais, sem ganho real.
- JWT Bearer flow (certificado): permitiria tokens sob demanda, mas exige gerenciar certificado; o client credentials é
  mais simples para começar.

## Referências

- [OAuth 2.0 Client Credentials Flow](https://help.salesforce.com/s/articleView?id=xcloud.remoteaccess_oauth_client_credentials_flow.htm&type=5)
- [Manage Session Policies](https://help.salesforce.com/s/articleView?id=xcloud.connected_app_manage_session_policies.htm&type=5)
- [HybridCache](https://learn.microsoft.com/aspnet/core/performance/caching/hybrid?view=aspnetcore-10.0)
