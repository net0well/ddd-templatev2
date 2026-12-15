namespace IntegrationHub.Connectors.Salesforce.Authentication;

public interface ISalesforceTokenProvider
{
    ValueTask<string> ObterAsync(CancellationToken cancellationToken);

    ValueTask DescartarAsync(CancellationToken cancellationToken);
}
