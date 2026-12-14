using IntegrationHub.SharedKernel.Rules;

namespace IntegrationHub.Domain.Usuarios.Rules;

public sealed class HubMantemAdministradorAtivoRule(bool alvoEhAdministradorAtivo, int administradoresAtivos) : IBusinessRule
{
    public string Code => "usuarios.sem_administrador_ativo";
    public string Message => "Não é possível: o hub ficaria sem administrador ativo.";
    public bool IsBroken() => alvoEhAdministradorAtivo && administradoresAtivos <= 1;
}
