using IntegrationHub.Application.Common.Logging;

namespace IntegrationHub.Application.Tests.Common.Logging;

public sealed class LogHelperTests
{
    [Theory]
    [InlineData("x\r\nfail: forjada", @"x\r\nfail: forjada")]
    [InlineData("a\rb", @"a\rb")]
    [InlineData("a\nb\n", @"a\nb\n")]
    [InlineData("001gL00002IDMCDQA5", "001gL00002IDMCDQA5")]
    public void DeveEscreverORetornoDeCarroEAQuebraDeLinhaComoTexto_QuandoDeixarNumaLinha(string texto, string esperado) =>
        LogHelper.UmaLinha(texto).ShouldBe(esperado);

    [Fact]
    public void DeveDevolverNulo_QuandoOTextoForNulo() => LogHelper.UmaLinha(null).ShouldBeNull();
}
