namespace IntegrationHub.Application.TransferObjects.Common;

// Resultado de uma atualização no CRM: registro não encontrado, recusa com os erros do CRM ou atualizado.
public sealed record ResultadoAtualizacaoRegistroDto(bool Encontrado, string? Erro)
{
    public static ResultadoAtualizacaoRegistroDto Atualizado { get; } = new(true, null);

    public static ResultadoAtualizacaoRegistroDto NaoEncontrado { get; } = new(false, null);

    // "CODIGO: mensagem; CODIGO: mensagem", como o CRM devolveu.
    public static ResultadoAtualizacaoRegistroDto Recusado(string erro) => new(true, erro);

    // O texto do erro pode repetir o valor enviado: nunca vai para log nem mensagem de erro.
    public override string ToString() => $"{nameof(ResultadoAtualizacaoRegistroDto)} {{ Encontrado = {Encontrado} }}";
}
