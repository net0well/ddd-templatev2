using System.Runtime.CompilerServices;
using IntegrationHub.SharedKernel.Exceptions;
using IntegrationHub.SharedKernel.Primitives;
using IntegrationHub.SharedKernel.Tests.Primitives.Exemplos;

namespace IntegrationHub.SharedKernel.Tests.Primitives;

public sealed class EntityTests
{
    [Fact]
    public void DeveTerIdSoDeInicializacao_QuandoForUmaEntidade()
    {
        var id = new Guid("0193a5f0-7c3e-7000-8000-000000000001");

        var entidade = new EntidadeExemplo { Id = id };

        var propriedade = typeof(Entity).GetProperty(nameof(Entity.Id)).ShouldNotBeNull();
        propriedade.PropertyType.ShouldBe(typeof(Guid));
        propriedade.SetMethod.ShouldNotBeNull().ReturnParameter.GetRequiredCustomModifiers()
            .ShouldContain(typeof(IsExternalInit));
        entidade.Id.ShouldBe(id);
    }

    [Fact]
    public void DeveLancarComCodigoEMensagem_QuandoARegraEstiverQuebrada()
    {
        var entidade = new EntidadeExemplo();
        var regra = new RegraExemplo(quebrada: true);

        var excecao = Should.Throw<BusinessRuleViolationException>(() => entidade.Verificar(regra));

        excecao.ShouldBeAssignableTo<DomainException>();
        excecao.Code.ShouldBe("exemplos.regra_quebrada");
        excecao.Message.ShouldBe("A regra de exemplo foi quebrada.");
    }

    [Fact]
    public void DeveNaoLancar_QuandoARegraNaoEstiverQuebrada()
    {
        var entidade = new EntidadeExemplo();
        var regra = new RegraExemplo(quebrada: false);

        var verificar = () => entidade.Verificar(regra);

        verificar.ShouldNotThrow();
    }
}
