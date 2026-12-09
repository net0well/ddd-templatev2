using System.Text.Json;
using IntegrationHub.IntegrationTests.Api.Exemplos;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class ValidacaoTests(AppDeTeste app) : IClassFixture<AppDeTeste>
{
    [Fact]
    public async Task DeveResponder400ComErrosEmCamelCase_QuandoOValidatorRecusar()
    {
        var request = new ValidarRegistrosRequest(
        [
            new("001Xx000003DGb2AAG"), new("001Xx000003DGb3AAG"), new("001Xx000003DGb4AAG"), new("001-curto")
        ]);

        var resultado = await app.Host.Scenario(cenario =>
        {
            cenario.Post.Json(request).ToUrl("/teste/validacao");
            cenario.WithBearerToken(TokenDeTeste.Gerar("usuario-1", []));
            cenario.StatusCodeShouldBe(400);
        });

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("status").GetInt32().ShouldBe(400);
        problema.GetProperty("title").GetString().ShouldBe("Dados inválidos");
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        var erros = problema.GetProperty("errors").EnumerateObject().ToList();
        erros.ShouldHaveSingleItem().Name.ShouldBe("registros[3].idCrm");
        erros[0].Value.EnumerateArray().Select(mensagem => mensagem.GetString())
            .ShouldBe(["Informe um ID do Salesforce com 18 caracteres."]);
    }
}
