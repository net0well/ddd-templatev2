using IntegrationHub.Application.TransferObjects.Usuarios;

namespace IntegrationHub.Application.Tests.TransferObjects.Usuarios;

public sealed class SenhaTemporariaDtoTests
{
    private const string Senha = "k7#Rm2Qx9!Ab4Zp_";
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    [Fact]
    public void DeveNaoMostrarASenha_QuandoConverterEmTexto()
    {
        var criado = new UsuarioCriadoDto(Id, Senha, PerfilAtribuido: true);
        var redefinida = new SenhaTemporariaDto(Senha);

        var textoCriado = $"{criado}";
        var textoRedefinida = $"{redefinida}";

        textoCriado.ShouldNotContain(Senha);
        textoCriado.ShouldBe($"UsuarioCriadoDto {{ Id = {Id}, PerfilAtribuido = True }}");
        textoRedefinida.ShouldNotContain(Senha);
        textoRedefinida.ShouldBe("SenhaTemporariaDto { }");
        criado.SenhaTemporaria.ShouldBe(Senha);
        redefinida.SenhaTemporaria.ShouldBe(Senha);
    }
}
