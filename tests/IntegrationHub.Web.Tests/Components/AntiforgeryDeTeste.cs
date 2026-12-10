using Microsoft.AspNetCore.Components.Forms;

namespace IntegrationHub.Web.Tests.Components;

// Token que o Web poria no formulário; o componente só precisa que exista um.
public sealed class AntiforgeryDeTeste : AntiforgeryStateProvider
{
    public const string Campo = "__RequestVerificationToken";
    public const string Token = "token-de-antiforgery-de-teste";

    public override AntiforgeryRequestToken? GetAntiforgeryToken() => new(Token, Campo);
}
