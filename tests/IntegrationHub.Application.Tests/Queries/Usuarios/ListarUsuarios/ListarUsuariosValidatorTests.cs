using IntegrationHub.Application.Queries.Usuarios.ListarUsuarios;

namespace IntegrationHub.Application.Tests.Queries.Usuarios.ListarUsuarios;

public sealed class ListarUsuariosValidatorTests
{
    private readonly ListarUsuariosValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoEstiverNosLimites()
    {
        ListarUsuariosRequest[] aceitos =
        [
            new(null),
            new(string.Empty),
            new(new string('a', 100), Pagina: 1, TamanhoPagina: 1),
            new("ana", Pagina: int.MaxValue, TamanhoPagina: 100),
        ];

        aceitos.Select(request => _validator.Validate(request)).ShouldAllBe(resultado => resultado.IsValid);
    }

    [Fact]
    public void DeveRecusarABusca_QuandoPassarDe100Caracteres()
    {
        var resultado = _validator.Validate(new ListarUsuariosRequest(new string('a', 101)));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarUsuariosRequest.Busca));
    }

    [Fact]
    public void DeveRecusarAPagina_QuandoForMenorQueUm()
    {
        var zero = _validator.Validate(new ListarUsuariosRequest(null, Pagina: 0));
        var negativa = _validator.Validate(new ListarUsuariosRequest(null, Pagina: -1));

        zero.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarUsuariosRequest.Pagina));
        negativa.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarUsuariosRequest.Pagina));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void DeveRecusarOTamanho_QuandoSairDe1A100(int tamanhoPagina)
    {
        var resultado = _validator.Validate(new ListarUsuariosRequest(null, TamanhoPagina: tamanhoPagina));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarUsuariosRequest.TamanhoPagina));
    }
}
