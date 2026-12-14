namespace IntegrationHub.Identity.Authentication;

public interface IKeycloakTokenProvider
{
    ValueTask<string> ObterAsync(CancellationToken cancellationToken);

    ValueTask DescartarAsync(CancellationToken cancellationToken);
}
