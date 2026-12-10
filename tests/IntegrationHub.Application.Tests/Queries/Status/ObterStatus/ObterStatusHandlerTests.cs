using FakeItEasy;
using IntegrationHub.Application.Abstractions;
using IntegrationHub.Application.Common.Status;
using IntegrationHub.Application.Queries.Status.ObterStatus;
using IntegrationHub.Application.TransferObjects.Status;

namespace IntegrationHub.Application.Tests.Queries.Status.ObterStatus;

public sealed class ObterStatusHandlerTests
{
    private readonly IInformacoesDaAplicacao _aplicacao = A.Fake<IInformacoesDaAplicacao>();
    private readonly IVerificadorDeDependencias _dependencias = A.Fake<IVerificadorDeDependencias>();

    [Fact]
    public async Task DeveMontarOStatusComAplicacaoDependenciasEConectores_QuandoPedirOStatus()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var dataDaVersao = new DateTimeOffset(2026, 12, 9, 13, 0, 0, TimeSpan.Zero);
        DependenciaDto[] dependencias =
        [
            new("PostgreSQL", SituacaoDependencia.Conectado, 12),
            new("RabbitMQ", SituacaoDependencia.Erro, 3000),
            new("Keycloak", SituacaoDependencia.Conectado, 40)
        ];
        A.CallTo(() => _aplicacao.Aplicacao).Returns("IntegrationHub");
        A.CallTo(() => _aplicacao.Ambiente).Returns("Development");
        A.CallTo(() => _aplicacao.Versao).Returns("1.0.0+d4d6528");
        A.CallTo(() => _aplicacao.DataDaVersao).Returns(dataDaVersao);
        A.CallTo(() => _aplicacao.Conectores).Returns(["Salesforce"]);
        A.CallTo(() => _dependencias.VerificarAsync(cancellationToken)).Returns(dependencias);
        var handler = new ObterStatusHandler(_aplicacao, _dependencias);

        var status = await handler.Handle(new ObterStatusRequest(), cancellationToken);

        status.Aplicacao.ShouldBe("IntegrationHub");
        status.Ambiente.ShouldBe("Development");
        status.Versao.ShouldBe("1.0.0+d4d6528");
        status.DataDaVersao.ShouldBe(dataDaVersao);
        status.Dependencias.ShouldBe(dependencias);
        status.Conectores.ShouldBe(["Salesforce"]);
    }
}
