namespace IntegrationHub.Bff.Sessao;

// O que o app precisa saber da sessão, sem nenhum token do Keycloak. O token antiforgery vai no formulário de logout.
public sealed record SessaoDto(
    string Login,
    IReadOnlyList<string> Papeis,
    string Ambiente,
    int IntervaloDeAtualizacaoSegundos,
    string TokenAntiforgery,
    IReadOnlyList<LinkSessaoDto> Links);
