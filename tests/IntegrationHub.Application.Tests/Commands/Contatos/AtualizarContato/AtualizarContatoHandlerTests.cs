using System.Diagnostics.Metrics;
using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Commands.Contatos.AtualizarContato;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Common.Metrics;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Contatos;
using IntegrationHub.Domain.Auditoria;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Wolverine;

namespace IntegrationHub.Application.Tests.Commands.Contatos.AtualizarContato;

public sealed class AtualizarContatoHandlerTests : IDisposable
{
    private const string IdCrm = "003gL00001nina0AAA";
    private const string Erros = "INVALID_EMAIL_ADDRESS: Email: invalid email address: nina@exemplo";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");
    private static readonly AtualizarContatoRequest Request = new(IdCrm, "nina.ficticia@example.com", null, "Compradora", Autor);
    private static readonly CamposContatoDto Campos = new("nina.ficticia@example.com", null, "Compradora");

    private readonly ICrmContatoPort _crm = A.Fake<ICrmContatoPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();
    private readonly ServiceProvider _servicos = new ServiceCollection().AddMetrics().BuildServiceProvider();
    private readonly MetricCollector<long> _atualizacoes;

    public AtualizarContatoHandlerTests() =>
        _atualizacoes = new(_servicos.GetRequiredService<IMeterFactory>(), IntegrationHubMetrics.Nome, "integrationhub.atualizacoes_imediatas");

    [Fact]
    public async Task DeveGravarSucessoComOsNomesDosCamposEnviados_QuandoOSalesforceAtualizar()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, CancellationToken.None)).Returns(ResultadoAtualizacaoRegistroDto.Atualizado);

        await Handler().Handle(Request);

        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Atualizar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Contato);
        registro.Autor.ShouldBe(Autor);
        registro.CamposAlterados.ShouldBe(["email", "cargo"]);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Perfil.ShouldBeNull();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    // O alvo é só o idCrm: o hub não lê o contato para guardar o nome ou o e-mail dele.
    [Fact]
    public async Task DeveGuardarSoOIdCrmNoAlvoSemLerOContato_QuandoAtualizar()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(A<string>._, A<CamposContatoDto>._, A<CancellationToken>._)).Returns(ResultadoAtualizacaoRegistroDto.Atualizado);

        await Handler().Handle(Request);

        var alvo = registros.ShouldHaveSingleItem().Alvo;
        alvo.Id.ShouldBe(IdCrm);
        alvo.Nome.ShouldBeNull();
        alvo.Email.ShouldBeNull();
        A.CallTo(_crm).MustHaveHappenedOnceExactly();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, CancellationToken.None)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveSomarUmNaMetricaComObjetoEResultado_QuandoOSalesforceResponder()
    {
        Capturar();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, A<CamposContatoDto>._, A<CancellationToken>._))
            .ReturnsNextFromSequence(
                ResultadoAtualizacaoRegistroDto.Atualizado, ResultadoAtualizacaoRegistroDto.NaoEncontrado, ResultadoAtualizacaoRegistroDto.Recusado(Erros));
        A.CallTo(() => _crm.AtualizarAsync("003gL00001ERRO503A", A<CamposContatoDto>._, A<CancellationToken>._))
            .ThrowsAsync(new ServiceUnavailableException("comum.salesforce_indisponivel", "Não foi possível falar com o Salesforce."));

        await Handler().Handle(Request);
        await Should.ThrowAsync<NotFoundException>(() => Handler().Handle(Request));
        await Should.ThrowAsync<RejeitadoPeloCrmException>(() => Handler().Handle(Request));
        await Should.ThrowAsync<ServiceUnavailableException>(() => Handler().Handle(Request with { IdCrm = "003gL00001ERRO503A" }));

        var medidas = _atualizacoes.GetMeasurementSnapshot();
        medidas.Select(medida => medida.Value).ShouldBe([1L, 1L, 1L]);
        medidas.Select(medida => medida.Tags["objeto"]).ShouldBe(["contato", "contato", "contato"]);
        medidas.Select(medida => medida.Tags["resultado"]).ShouldBe(["atualizado", "nao_encontrado", "rejeitado"]);
    }

    [Fact]
    public async Task DeveLancar404EGravarFalha_QuandoOContatoNaoExistir()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, A<CancellationToken>._)).Returns(ResultadoAtualizacaoRegistroDto.NaoEncontrado);

        var erro = await Should.ThrowAsync<NotFoundException>(() => Handler().Handle(Request));

        erro.Codigo.ShouldBe("contatos.contato_nao_encontrado");
        erro.Message.ShouldBe("Contato não encontrado no Salesforce.");
        var registro = registros.ShouldHaveSingleItem();
        registro.Objeto.ShouldBe(ObjetoAuditoria.Contato);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
        registro.CamposAlterados.ShouldBe(["email", "cargo"]);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveLancarRecusadoPeloCrmComOsErrosEGravarFalha_QuandoOSalesforceRecusar()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, A<CancellationToken>._)).Returns(ResultadoAtualizacaoRegistroDto.Recusado(Erros));

        var erro = await Should.ThrowAsync<RejeitadoPeloCrmException>(() => Handler().Handle(Request));

        erro.Codigo.ShouldBe("comum.rejeitado_pelo_crm");
        erro.Erros.ShouldBe(Erros);
        erro.Message.ShouldNotContain("nina@exemplo");
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    // 503 quando o Salesforce está fora; 500 quando responde o que o hub não espera.
    [Theory]
    [InlineData(503)]
    [InlineData(500)]
    public async Task DeveGravarFalhaERelancarAMesmaExcecao_QuandoOSalesforceFalhar(int status)
    {
        var registros = Capturar();
        Exception falha = status == 503
            ? new ServiceUnavailableException("comum.salesforce_indisponivel", "Não foi possível falar com o Salesforce.")
            : new InvalidOperationException("O Salesforce recusou a chamada.");
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, A<CancellationToken>._)).ThrowsAsync(falha);

        var erro = await Should.ThrowAsync<Exception>(() => Handler().Handle(Request));

        erro.ShouldBeSameAs(falha);
        registros.ShouldHaveSingleItem().Resultado.ShouldBe(ResultadoAuditoria.Falha);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
        _atualizacoes.GetMeasurementSnapshot().ShouldBeEmpty();
    }

    // O contato já mudou no Salesforce: a falha ao gravar o Sucesso sobe (500) e não vira um registro de Falha.
    [Fact]
    public async Task DeveLancarSemGravarFalha_QuandoAGravacaoDoSucessoFalhar()
    {
        var gravacao = new InvalidOperationException("O banco não respondeu.");
        var resultados = new List<ResultadoAuditoria>();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, A<CancellationToken>._)).Returns(ResultadoAtualizacaoRegistroDto.Atualizado);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => resultados.Add(((RegistrarAuditoriaRequest)mensagem).Resultado))
            .ThrowsAsync(gravacao);

        var erro = await Should.ThrowAsync<InvalidOperationException>(() => Handler().Handle(Request));

        erro.ShouldBeSameAs(gravacao);
        resultados.ShouldBe([ResultadoAuditoria.Sucesso]);
    }

    public void Dispose()
    {
        _atualizacoes.Dispose();
        _servicos.Dispose();
    }

    private AtualizarContatoHandler Handler() => new(_crm, new IntegrationHubMetrics(_servicos.GetRequiredService<IMeterFactory>()), _bus);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }
}
