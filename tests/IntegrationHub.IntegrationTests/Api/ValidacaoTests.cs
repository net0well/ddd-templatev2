using System.Text.Json;
using IntegrationHub.IntegrationTests.Api.Exemplos;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class ValidacaoTests(AppTeste app) : IClassFixture<AppTeste>
{
    [Fact]
    public async Task DeveResponder400ComErrosEmCamelCase_QuandoOValidatorRecusar()
    {
        var request = new ValidarRegistrosRequest(
        [
            new("0f6a1c2e-8b1d-4c53-9a3e-2d7f5b6c8a10"), new("1f6a1c2e-8b1d-4c53-9a3e-2d7f5b6c8a10"), new("2f6a1c2e-8b1d-4c53-9a3e-2d7f5b6c8a10"), new("curto")
        ]);

        var resultado = await app.Host.Scenario(cenario =>
        {
            cenario.Post.Json(request).ToUrl("/teste/validacao");
            cenario.WithBearerToken(TokenTeste.Gerar("usuario-1", []));
            cenario.StatusCodeShouldBe(400);
        });

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("status").GetInt32().ShouldBe(400);
        problema.GetProperty("title").GetString().ShouldBe("Dados inválidos");
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        var erros = problema.GetProperty("errors").EnumerateObject().ToList();
        erros.ShouldHaveSingleItem().Name.ShouldBe("registros[3].idUsuario");
        erros[0].Value.EnumerateArray().Select(mensagem => mensagem.GetString())
            .ShouldBe(["Informe um id de usuário válido."]);
    }
}
