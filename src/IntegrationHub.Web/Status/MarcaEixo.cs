namespace IntegrationHub.Web.Status;

// Texto do eixo do histórico na posição (0 = verificação mais antiga guardada) da célula que ele marca.
public sealed record MarcaEixo(int Posicao, string Texto);
