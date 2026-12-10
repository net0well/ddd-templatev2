namespace IntegrationHub.Web.Authentication;

public sealed record OidcTokens(string AccessToken, string? RefreshToken, string? IdToken, DateTimeOffset ExpiraEm);
