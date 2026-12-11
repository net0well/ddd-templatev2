using IntegrationHub.Domain.Usuarios.Rules;

namespace IntegrationHub.Domain.Tests.Usuarios.Rules;

public sealed class HubMantemAdministradorAtivoRuleTests
{
    [Fact]
    public void DeveQuebrarSoQuandoOAlvoForOUnicoAdministradorAtivo_QuandoConferir()
    {
        (bool AlvoEhAdministradorAtivo, int AdministradoresAtivos)[] casos = [(true, 1), (true, 2), (false, 1), (false, 0), (false, 2)];

        var quebradas = casos.Select(caso => new HubMantemAdministradorAtivoRule(caso.AlvoEhAdministradorAtivo, caso.AdministradoresAtivos).IsBroken());

        quebradas.ShouldBe([true, false, false, false, false]);
    }

    [Fact]
    public void DeveTerOCodigoEOTexto_QuandoQuebrar()
    {
        var regra = new HubMantemAdministradorAtivoRule(alvoEhAdministradorAtivo: true, administradoresAtivos: 1);

        regra.Code.ShouldBe("usuarios.sem_administrador_ativo");
        regra.Message.ShouldBe("Não é possível: o hub ficaria sem administrador ativo.");
    }
}
