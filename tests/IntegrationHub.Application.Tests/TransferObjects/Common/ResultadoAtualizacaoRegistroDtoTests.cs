using IntegrationHub.Application.TransferObjects.Common;

namespace IntegrationHub.Application.Tests.TransferObjects.Common;

public sealed class ResultadoAtualizacaoRegistroDtoTests
{
    private const string Erro = "INVALID_EMAIL_ADDRESS: Email: invalid email address: nao-e-um-email";

    [Fact]
    public void DeveMontarCadaResultado_QuandoUsarOsAtalhos()
    {
        ResultadoAtualizacaoRegistroDto.Atualizado.ShouldBe(new ResultadoAtualizacaoRegistroDto(true, null));
        ResultadoAtualizacaoRegistroDto.NaoEncontrado.ShouldBe(new ResultadoAtualizacaoRegistroDto(false, null));
        ResultadoAtualizacaoRegistroDto.Recusado(Erro).ShouldBe(new ResultadoAtualizacaoRegistroDto(true, Erro));
    }

    // A mensagem do Salesforce repete o valor enviado; o Wolverine escreve no log o texto do que falhou.
    [Fact]
    public void DeveNaoMostrarOErro_QuandoConverterEmTexto()
    {
        var recusado = ResultadoAtualizacaoRegistroDto.Recusado(Erro);

        var texto = $"{recusado}";

        texto.ShouldBe("ResultadoAtualizacaoRegistroDto { Encontrado = True }");
        texto.ShouldNotContain("nao-e-um-email");
        texto.ShouldNotContain("INVALID_EMAIL_ADDRESS");
        recusado.Erro.ShouldBe(Erro);
    }
}
