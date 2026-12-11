using IntegrationHub.Domain.Usuarios;
using IntegrationHub.SharedKernel.Exceptions;

namespace IntegrationHub.Domain.Tests.Usuarios;

public sealed class TravaAcessoHelperTests
{
    private const string Ana = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string Bruno = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string Carla = "9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d";

    [Fact]
    public void DeveRecusarOProprioAcessoAntesDoUltimoAdministrador_QuandoConferirARetirada()
    {
        // A Ana é a única administradora ativa e tenta tirar o próprio acesso: as duas travas quebrariam.
        var excecao = Should.Throw<BusinessRuleViolationException>(() => TravaAcessoHelper.ConferirRetirada(Ana, Ana, [Ana]));

        excecao.Code.ShouldBe("usuarios.proprio_acesso");
        excecao.Message.ShouldBe("Não é possível alterar o próprio acesso.");
    }

    [Fact]
    public void DeveRecusarOProprioAcesso_QuandoHouverOutrosAdministradores()
    {
        var excecao = Should.Throw<BusinessRuleViolationException>(() => TravaAcessoHelper.ConferirRetirada(Ana, Ana, [Ana, Bruno]));

        excecao.Code.ShouldBe("usuarios.proprio_acesso");
    }

    [Fact]
    public void DeveRecusarSemAdministradorAtivo_QuandoOAlvoForOUnicoAdministradorAtivo()
    {
        var excecao = Should.Throw<BusinessRuleViolationException>(() => TravaAcessoHelper.ConferirRetirada(Bruno, Ana, [Ana]));

        excecao.Code.ShouldBe("usuarios.sem_administrador_ativo");
        excecao.Message.ShouldBe("Não é possível: o hub ficaria sem administrador ativo.");
    }

    [Fact]
    public void DeveAplicarSoAUltimaTrava_QuandoOAutorForNuloNaSubida()
    {
        var unicoAdministrador = Should.Throw<BusinessRuleViolationException>(() => TravaAcessoHelper.ConferirRetirada(null, Ana, [Ana]));
        var comOutroAdministrador = () => TravaAcessoHelper.ConferirRetirada(null, Ana, [Ana, Bruno]);

        unicoAdministrador.Code.ShouldBe("usuarios.sem_administrador_ativo");
        comOutroAdministrador.ShouldNotThrow();
    }

    [Fact]
    public void DevePassar_QuandoOAlvoNaoForAdministradorAtivo()
    {
        var comUmAdministrador = () => TravaAcessoHelper.ConferirRetirada(Ana, Carla, [Ana]);
        var semAdministrador = () => TravaAcessoHelper.ConferirRetirada(null, Carla, []);

        comUmAdministrador.ShouldNotThrow();
        semAdministrador.ShouldNotThrow();
    }

    [Fact]
    public void DevePassar_QuandoOAlvoForUmDeDoisAdministradoresAtivos()
    {
        var retirada = () => TravaAcessoHelper.ConferirRetirada(Bruno, Ana, [Ana, Bruno]);

        retirada.ShouldNotThrow();
    }

    [Fact]
    public void DeveRecusarSoOAdministradorDoKeycloak_QuandoConferirOAlvo()
    {
        var excecao = Should.Throw<BusinessRuleViolationException>(() => TravaAcessoHelper.ConferirAdministradorKeycloak(true));
        var outroUsuario = () => TravaAcessoHelper.ConferirAdministradorKeycloak(false);

        excecao.Code.ShouldBe("usuarios.administrador_keycloak");
        excecao.Message.ShouldBe("Não é possível alterar um administrador do Keycloak pelo hub.");
        outroUsuario.ShouldNotThrow();
    }
}
