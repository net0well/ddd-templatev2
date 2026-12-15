using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.Queries.Leads.ListarLeads;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Leads;
using IntegrationHub.Domain.Auditoria;
using Wolverine;

namespace IntegrationHub.Application.Tests.Queries.Leads.ListarLeads;

public sealed class ListarLeadsHandlerTests
{
    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");

    private readonly ICrmLeadPort _crm = A.Fake<ICrmLeadPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();

    [Fact]
    public async Task DeveMarcarAProximaPaginaSemOItemAMais_QuandoVierUmLeadAlemDaPagina()
    {
        var leads = Leads(21);
        A.CallTo(() => _crm.ListarAsync(null, null, 0, 21, A<CancellationToken>._)).Returns(leads);

        var pagina = await Handler().Handle(new ListarLeadsRequest(null, null, Autor, 1, 20), TestContext.Current.CancellationToken);

        pagina.Itens.ShouldBe(leads.Take(20));
        pagina.Pagina.ShouldBe(1);
        pagina.TamanhoPagina.ShouldBe(20);
        pagina.TemProximaPagina.ShouldBeTrue();
        // Sem total: o Salesforce não conta os registros.
        typeof(PagedResponse<LeadDto>).GetProperties().Select(propriedade => propriedade.Name)
            .ShouldBe(["Itens", "Pagina", "TamanhoPagina", "TemProximaPagina"], ignoreOrder: true);
    }

    [Fact]
    public async Task DeveResponderListaVaziaSemProximaPagina_QuandoNenhumLeadAtenderAosFiltros()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.ListarAsync("Ninguém", "Closed - Converted", 0, 21, A<CancellationToken>._)).Returns([]);

        var pagina = await Handler().Handle(new ListarLeadsRequest("Ninguém", "Closed - Converted", Autor), TestContext.Current.CancellationToken);

        pagina.Itens.ShouldBeEmpty();
        pagina.TemProximaPagina.ShouldBeFalse();
        registros.ShouldHaveSingleItem().Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
    }

    [Fact]
    public async Task DevePedirOSaltoEUmLeadAMais_QuandoPedirATerceiraPaginaDeDez()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        A.CallTo(() => _crm.ListarAsync(A<string?>._, A<string?>._, A<int>._, A<int>._, A<CancellationToken>._)).Returns(Leads(3));

        var pagina = await Handler().Handle(new ListarLeadsRequest("Lara", "Open - Not Contacted", Autor, 3, 10), cancellationToken);

        A.CallTo(() => _crm.ListarAsync("Lara", "Open - Not Contacted", 20, 11, cancellationToken)).MustHaveHappenedOnceExactly();
        pagina.Pagina.ShouldBe(3);
        pagina.Itens.Count.ShouldBe(3);
        pagina.TemProximaPagina.ShouldBeFalse();
    }

    // Nem filtros, nem página, nem valores dos leads: só a ação, o objeto e quem consultou.
    [Fact]
    public async Task DeveGravarSucessoComAcaoObjetoEAutorSemAlvoNemCampos_QuandoListar()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.ListarAsync(A<string?>._, A<string?>._, A<int>._, A<int>._, A<CancellationToken>._)).Returns(Leads(2));

        await Handler().Handle(new ListarLeadsRequest("Lara", "Open - Not Contacted", Autor, 2, 5), TestContext.Current.CancellationToken);

        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Consultar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Lead);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(null, null, null));
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.CamposAlterados.ShouldBeEmpty();
        registro.Perfil.ShouldBeNull();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOSalesforceEstiverIndisponivel()
    {
        var registros = Capturar();
        var indisponivel = new ServiceUnavailableException("comum.salesforce_indisponivel", "O Salesforce não respondeu.");
        A.CallTo(() => _crm.ListarAsync(A<string?>._, A<string?>._, A<int>._, A<int>._, A<CancellationToken>._)).ThrowsAsync(indisponivel);

        var erro = await Should.ThrowAsync<ServiceUnavailableException>(
            () => Handler().Handle(new ListarLeadsRequest(null, null, Autor), TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(indisponivel);
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Acao.ShouldBe(AcaoAuditoria.Consultar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Lead);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(null, null, null));
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveGravarFalhaERelancar_QuandoOSalesforceResponderComErroInesperado()
    {
        var registros = Capturar();
        var inesperado = new InvalidOperationException("O Salesforce recusou a consulta.");
        A.CallTo(() => _crm.ListarAsync(A<string?>._, A<string?>._, A<int>._, A<int>._, A<CancellationToken>._)).ThrowsAsync(inesperado);

        var erro = await Should.ThrowAsync<InvalidOperationException>(
            () => Handler().Handle(new ListarLeadsRequest(null, null, Autor), TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(inesperado);
        registros.ShouldHaveSingleItem().Resultado.ShouldBe(ResultadoAuditoria.Falha);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    // O bus falso recusa o token cancelado, como o Wolverine faz ao gravar.
    [Fact]
    public async Task DeveGravarSucesso_QuandoQuemChamouDesistirDepoisDaLeitura()
    {
        using var cancelamento = new CancellationTokenSource();
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken token, TimeSpan? _) =>
            {
                token.ThrowIfCancellationRequested();
                registros.Add((RegistrarAuditoriaRequest)mensagem);
            });
        A.CallTo(() => _crm.ListarAsync(A<string?>._, A<string?>._, A<int>._, A<int>._, A<CancellationToken>._))
            .ReturnsLazily(() =>
            {
                cancelamento.Cancel();
                return Leads(1);
            });

        await Handler().Handle(new ListarLeadsRequest(null, null, Autor), cancelamento.Token);

        cancelamento.IsCancellationRequested.ShouldBeTrue();
        registros.ShouldHaveSingleItem().Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
    }

    private ListarLeadsHandler Handler() => new(_crm, _bus);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }

    private static List<LeadDto> Leads(int quantidade) =>
        Enumerable.Range(1, quantidade)
            .Select(numero => new LeadDto($"00QgL00000m8lS{numero:D2}AI", $"Lead Teste {numero:D2}", "Empresa Teste", null, null,
                "Open - Not Contacted", "Web", new DateTimeOffset(2026, 12, 9, 16, 21, 33, TimeSpan.Zero)))
            .ToList();
}
