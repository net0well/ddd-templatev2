using System.Security.Claims;

namespace IntegrationHub.Bff.Authentication;

// Os tokens e a identidade do id token validado, com os papéis, só vêm quando a situação é Renovada. Recusada: a sessão
// acabou. Indisponível: o Keycloak falhou e a renovação é tentada de novo depois.
public sealed record ResultadoRenovacao(SituacaoRenovacao Situacao, OidcTokens? Tokens, ClaimsIdentity? Identidade = null);
