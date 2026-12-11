namespace IntegrationHub.Application.Tests.Common.Validation.Exemplos;

public sealed record PedidoExemplo(
    string IdCrm = "001Xx000003DGb2AAG", string? Texto = null, int Pagina = 1, int TamanhoPagina = 20, string Nome = "Ana");
