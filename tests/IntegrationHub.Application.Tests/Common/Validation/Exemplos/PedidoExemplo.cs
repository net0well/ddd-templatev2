namespace IntegrationHub.Application.Tests.Common.Validation.Exemplos;

public sealed record PedidoExemplo(
    string? Texto = null,
    string Nome = "Ana",
    string Email = "ana@exemplo.com",
    string IdCrm = "001Xx000003DGb2AAG",
    int Pagina = 1,
    int TamanhoPagina = 20);
