namespace IntegrationHub.Web.Authentication;

public sealed record TokensRenovados(string AccessToken, string? RefreshToken, string? IdToken, DateTimeOffset ExpiraEm);
