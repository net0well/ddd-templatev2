using IntegrationHub.Domain.Usuarios.Rules;
using IntegrationHub.SharedKernel.Exceptions;
using IntegrationHub.SharedKernel.Rules;

namespace IntegrationHub.Domain.Usuarios;

// Travas de quem perde o hub.admin, é desativado ou é excluído (os administradores ativos são os ids lidos na hora), e do
// administrador do Keycloak, que o hub não altera.
public static class TravaAcessoHelper
{
    public static void ConferirRetirada(string? autorId, string alvoId, IReadOnlyCollection<string> administradoresAtivos)
    {
        Conferir(new ProprioAcessoNaoPodeMudarRule(autorId, alvoId));
        Conferir(new HubMantemAdministradorAtivoRule(administradoresAtivos.Contains(alvoId), administradoresAtivos.Count));
    }

    public static void ConferirAdministradorKeycloak(bool alvoEhAdministradorKeycloak) =>
        Conferir(new AdministradorKeycloakNaoPodeMudarRule(alvoEhAdministradorKeycloak));

    private static void Conferir(IBusinessRule regra)
    {
        if (regra.IsBroken())
            throw new BusinessRuleViolationException(regra);
    }
}
