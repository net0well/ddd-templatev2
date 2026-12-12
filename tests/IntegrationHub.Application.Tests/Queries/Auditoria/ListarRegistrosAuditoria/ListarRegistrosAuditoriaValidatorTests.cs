using IntegrationHub.Application.Queries.Auditoria.ListarRegistrosAuditoria;

namespace IntegrationHub.Application.Tests.Queries.Auditoria.ListarRegistrosAuditoria;

public sealed class ListarRegistrosAuditoriaValidatorTests
{
    private const string MensagemPeriodo = "A data inicial deve ser anterior à final.";
    private static readonly DateTimeOffset Dia = new(2026, 12, 4, 0, 0, 0, TimeSpan.Zero);

    private readonly ListarRegistrosAuditoriaValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoEstiverNosLimites()
    {
        ListarRegistrosAuditoriaRequest[] aceitos =
        [
            new(null, null, null, null),
            new(Dia, Dia.AddTicks(1), null, string.Empty),
            new(Dia, null, null, null),
            new(null, Dia, null, null),
            new(null, null, null, new string('a', 100), Pagina: 1, TamanhoPagina: 1),
            new(null, null, null, null, Pagina: int.MaxValue, TamanhoPagina: 100),
        ];

        aceitos.Select(request => _validator.Validate(request)).ShouldAllBe(resultado => resultado.IsValid);
    }

    [Fact]
    public void DeveRecusarOPeriodo_QuandoOInicioNaoForAntesDoFim()
    {
        var igual = _validator.Validate(new ListarRegistrosAuditoriaRequest(Dia, Dia, null, null));
        var depois = _validator.Validate(new ListarRegistrosAuditoriaRequest(Dia.AddDays(1), Dia, null, null));
        // O mesmo instante em outro fuso também é igual.
        var igualEmOutroFuso = _validator.Validate(new ListarRegistrosAuditoriaRequest(Dia.ToOffset(TimeSpan.FromHours(-3)), Dia, null, null));

        foreach (var resultado in new[] { igual, depois, igualEmOutroFuso })
        {
            var erro = resultado.Errors.ShouldHaveSingleItem();
            erro.PropertyName.ShouldBe(nameof(ListarRegistrosAuditoriaRequest.De));
            erro.ErrorMessage.ShouldBe(MensagemPeriodo);
        }
    }

    [Fact]
    public void DeveRecusarOAutor_QuandoPassarDe100Caracteres()
    {
        var resultado = _validator.Validate(new ListarRegistrosAuditoriaRequest(null, null, null, new string('a', 101)));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarRegistrosAuditoriaRequest.Autor));
    }

    [Fact]
    public void DeveRecusarAPagina_QuandoForMenorQueUm()
    {
        var resultado = _validator.Validate(new ListarRegistrosAuditoriaRequest(null, null, null, null, Pagina: 0));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarRegistrosAuditoriaRequest.Pagina));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void DeveRecusarOTamanho_QuandoSairDe1A100(int tamanhoPagina)
    {
        var resultado = _validator.Validate(new ListarRegistrosAuditoriaRequest(null, null, null, null, TamanhoPagina: tamanhoPagina));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarRegistrosAuditoriaRequest.TamanhoPagina));
    }
}
