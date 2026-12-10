namespace IntegrationHub.Web.Options;

public static class UrlHttp
{
    public static bool EhAbsoluta(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
