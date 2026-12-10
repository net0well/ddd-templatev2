namespace IntegrationHub.Web.Sessao;

// O que o app precisa saber da sessão, sem nenhum token.
public sealed record SessaoDto(
    string Login,
    IReadOnlyList<string> Papeis,
    string Ambiente,
    int IntervaloDeAtualizacaoSegundos,
    IReadOnlyList<LinkSessaoDto> Links);
