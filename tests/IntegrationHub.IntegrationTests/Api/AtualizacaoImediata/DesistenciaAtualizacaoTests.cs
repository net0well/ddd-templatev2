using IntegrationHub.Application.Commands.Contatos.AtualizarContato;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using IntegrationHub.IntegrationTests.Api.Usuarios;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using static IntegrationHub.IntegrationTests.Api.Salesforce.AtualizacoesSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.AtualizacaoImediata;

// Quem chamou desiste com o PATCH já enviado, e o Salesforce demora 6 s para responder: a atualização espera a resposta,
// sem ser cortada antes do tempo limite do conector, e a auditoria grava o que de fato aconteceu.
public sealed class DesistenciaAtualizacaoTests(Infraestrutura infraestrutura)
{
    [Fact]
    public async Task DeveEsperarOSalesforceEGravarOResultado_QuandoQuemChamouDesistir()
    {
        using var salesforce = new SalesforceFalso();
        using var desistencia = new CancellationTokenSource();
        salesforce.ResponderDepoisDeAvisar("PATCH", $"sobjects/Contact/{IdContato}", 204, TimeSpan.FromSeconds(6), desistencia.Cancel);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);
        using var escopo = host.Services.CreateScope();
        var bus = escopo.ServiceProvider.GetRequiredService<IMessageBus>();
        var inicio = TimeProvider.System.GetTimestamp();

        await bus.InvokeAsync(
            new AtualizarContatoRequest(IdContato, null, null, "Gerente de Compras", new AutorDto(AutorId, AutorNome)), desistencia.Token);

        desistencia.IsCancellationRequested.ShouldBeTrue();
        TimeProvider.System.GetElapsedTime(inicio).ShouldBeGreaterThanOrEqualTo(TimeSpan.FromSeconds(6));
        CorpoJson(salesforce.ChamadasApi().ShouldHaveSingleItem().Body).ShouldBe("""{"Title":"Gerente de Compras"}""");
        (await RegistrosAuditoriaTeste.LinhasComObjetoAsync(host)).Select(linha => string.Join('|', linha.Split('|')[..10]))
            .ShouldBe([$"Atualizar|Contato|Sucesso|{AutorId}|{AutorNome}|{IdContato}|||cargo|"]);
    }
}
