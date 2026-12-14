using IntegrationHub.Domain.Usuarios;
using IntegrationHub.Identity.ExternalModels;
using IntegrationHub.Identity.Mappers;

namespace IntegrationHub.Identity.Tests.Mappers;

public sealed class UsuarioMapperTests
{
    private static readonly UserRepresentation Ana = new()
    {
        Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77",
        Email = "ana.teste@exemplo.com",
        FirstName = "Ana",
        LastName = "Teste",
        Enabled = true,
        CreatedTimestamp = 1796994100223,
        RequiredActions = []
    };

    [Fact]
    public void DeveCalcularOPerfilPelosPapeis_QuandoConverterOUsuario()
    {
        var soAdmin = UsuarioMapper.Converter(Ana, ["hub.admin", "default-roles-integrationhub"]);
        var adminEAnalista = UsuarioMapper.Converter(Ana, ["hub.analista", "hub.admin"]);
        var soAnalista = UsuarioMapper.Converter(Ana, ["default-roles-integrationhub", "hub.analista"]);
        var semPapelDoHub = UsuarioMapper.Converter(Ana, ["default-roles-integrationhub", "offline_access"]);
        var semPapel = UsuarioMapper.Converter(Ana, []);
        var resumoAnalista = UsuarioMapper.ConverterResumo(Ana, ["hub.analista"]);

        soAdmin.Perfil.ShouldBe(PerfilUsuario.Administrador);
        adminEAnalista.Perfil.ShouldBe(PerfilUsuario.Administrador);
        soAnalista.Perfil.ShouldBe(PerfilUsuario.Analista);
        semPapelDoHub.Perfil.ShouldBe(PerfilUsuario.SemPerfil);
        semPapel.Perfil.ShouldBe(PerfilUsuario.SemPerfil);
        resumoAnalista.ShouldBe(new("0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77", "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Analista, true));
    }

    [Fact]
    public void DeveConverterCriadoEmETrocaPendente_QuandoLerORepresentation()
    {
        var semAcao = UsuarioMapper.Converter(Ana, ["hub.analista"]);
        var comTrocaSenha = UsuarioMapper.Converter(Ana with { RequiredActions = ["UPDATE_PASSWORD"] }, ["hub.analista"]);
        var comOutraAcao = UsuarioMapper.Converter(Ana with { RequiredActions = ["VERIFY_EMAIL"] }, ["hub.analista"]);
        var desativadaSemNome = UsuarioMapper.Converter(Ana with { Enabled = false, FirstName = null, LastName = null }, []);

        semAcao.ShouldBe(new(
            "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77", "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Analista, true,
            new DateTimeOffset(2026, 12, 11, 13, 1, 40, 223, TimeSpan.Zero), false));
        semAcao.CriadoEm.Offset.ShouldBe(TimeSpan.Zero);
        comTrocaSenha.TrocaSenhaPendente.ShouldBeTrue();
        comOutraAcao.TrocaSenhaPendente.ShouldBeFalse();
        desativadaSemNome.Ativo.ShouldBeFalse();
        (desativadaSemNome.Nome, desativadaSemNome.Sobrenome).ShouldBe((string.Empty, string.Empty));
    }

    [Fact]
    public void DeveDarONomeDoPapelDoRealm_QuandoConverterOPerfil()
    {
        var administrador = UsuarioMapper.NomePapel(PerfilUsuario.Administrador);
        var analista = UsuarioMapper.NomePapel(PerfilUsuario.Analista);

        administrador.ShouldBe("hub.admin");
        analista.ShouldBe("hub.analista");
        Should.Throw<ArgumentOutOfRangeException>(() => UsuarioMapper.NomePapel(PerfilUsuario.SemPerfil));
    }
}
