using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.Tests.TransferObjects.Auditoria;

public sealed class AlvoAuditoriaDtoTests
{
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private static readonly DateTimeOffset CriadoEm = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DeveGuardarONomeCompletoEOEmail_QuandoVierDoUsuario()
    {
        var usuario = new UsuarioDto(Id, "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Analista, true, CriadoEm, false);
        var semSobrenome = usuario with { Sobrenome = string.Empty };
        var semNome = usuario with { Nome = string.Empty, Sobrenome = string.Empty };

        AlvoAuditoriaDto.Usuario(usuario).ShouldBe(new AlvoAuditoriaDto(Id, "Ana Teste", "ana.teste@exemplo.com"));
        AlvoAuditoriaDto.Usuario(semSobrenome).Nome.ShouldBe("Ana");
        AlvoAuditoriaDto.Usuario(semNome).ShouldBe(new AlvoAuditoriaDto(Id, null, "ana.teste@exemplo.com"));
    }

    [Fact]
    public void DeveGuardarSoOId_QuandoOUsuarioAindaNaoFoiLido()
    {
        AlvoAuditoriaDto.SoId(Id).ShouldBe(new AlvoAuditoriaDto(Id, null, null));
    }

    // O Wolverine escreve a mensagem que falhou no log de erro: o alvo e o autor aparecem nele só pelo id.
    [Fact]
    public void DeveMostrarSoOIdDoAlvoEDoAutor_QuandoConverterEmTexto()
    {
        var alvo = new AlvoAuditoriaDto(Id, "Ana Teste", "ana.teste@exemplo.com");
        var autor = new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");
        var mensagem = $"{RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.Desativar, autor, alvo)}";

        $"{alvo}".ShouldBe($"AlvoAuditoriaDto {{ Id = {Id} }}");
        $"{autor}".ShouldBe("AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f }");
        mensagem.ShouldContain($"Alvo = AlvoAuditoriaDto {{ Id = {Id} }}");
        mensagem.ShouldNotContain("Ana Teste");
        mensagem.ShouldNotContain("ana.teste@exemplo.com");
        mensagem.ShouldNotContain("Admin Teste");
    }
}
