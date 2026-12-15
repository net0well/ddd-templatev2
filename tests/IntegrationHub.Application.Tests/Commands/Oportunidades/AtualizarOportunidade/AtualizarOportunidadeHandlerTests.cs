using System.Diagnostics.Metrics;
using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Commands.Oportunidades.AtualizarOportunidade;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Common.Metrics;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Oportunidades;
using IntegrationHub.Domain.Auditoria;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Wolverine;

namespace IntegrationHub.Application.Tests.Commands.Oportunidades.AtualizarOportunidade;

public sealed class AtualizarOportunidadeHandlerTests : IDisposable
{
    private const string IdCrm = "006gL00000aqXzJQAU";
    private const string Erros = "FIELD_CUSTOM_VALIDATION_EXCEPTION: A etapa Closed Won exige o valor";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");
    private static readonly AtualizarOportunidadeRequest Request = new(IdCrm, "Negotiation/Review", 1500.50m, new DateOnly(2027, 1, 5), Autor);
    private static readonly CamposOportunidadeDto Campos = new("Negotiation/Review", 1500.50m, new DateOnly(2027, 1, 5));

    private readonly ICrmOportunidadePort _crm = A.Fake<ICrmOportunidadePort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();
    private readonly ServiceProvider _servicos = new ServiceCollection().AddMetrics().BuildServiceProvider();
    private readonly MetricCollector<long> _atualizacoes;

    public AtualizarOportunidadeHandlerTests() =>
        _atualizacoes = new(_servicos.GetRequiredService<IMeterFactory>(), IntegrationHubMetrics.Nome, "integrationhub.atualizacoes_imediatas");

    [Fact]
    public async Task DeveGravarSucessoComOsNomesDosCamposEnviados_QuandoOSalesforceAtualizar()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, CancellationToken.None)).Returns(ResultadoAtualizacaoRegistroDto.Atualizado);

        await Handler().Handle(Request);

        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Atualizar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Oportunidade);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(IdCrm, null, null));
        registro.CamposAlterados.ShouldBe(["etapa", "valor", "dataFechamento"]);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Perfil.ShouldBeNull();
        A.CallTo(_crm).MustHaveHappenedOnceExactly();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
        Medida().ShouldBe(("oportunidade", "atualizado"));
    }

    [Fact]
    public async Task DeveGuardarSoOValor_QuandoSoOValorForEnviado()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(A<string>._, A<CamposOportunidadeDto>._, A<CancellationToken>._)).Returns(ResultadoAtualizacaoRegistroDto.Atualizado);

        await Handler().Handle(new AtualizarOportunidadeRequest(IdCrm, null, 0m, null, Autor));

        registros.ShouldHaveSingleItem().CamposAlterados.ShouldBe(["valor"]);
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, new CamposOportunidadeDto(null, 0m, null), CancellationToken.None)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveLancar404EGravarFalha_QuandoAOportunidadeNaoExistir()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, A<CancellationToken>._)).Returns(ResultadoAtualizacaoRegistroDto.NaoEncontrado);

        var erro = await Should.ThrowAsync<NotFoundException>(() => Handler().Handle(Request));

        erro.Codigo.ShouldBe("oportunidades.oportunidade_nao_encontrada");
        erro.Message.ShouldBe("Oportunidade não encontrada no Salesforce.");
        var registro = registros.ShouldHaveSingleItem();
        registro.Objeto.ShouldBe(ObjetoAuditoria.Oportunidade);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
        Medida().ShouldBe(("oportunidade", "nao_encontrado"));
    }

    [Fact]
    public async Task DeveLancarRecusadoPeloCrmComOsErrosEGravarFalha_QuandoOSalesforceRecusar()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, A<CancellationToken>._)).Returns(ResultadoAtualizacaoRegistroDto.Recusado(Erros));

        var erro = await Should.ThrowAsync<RejeitadoPeloCrmException>(() => Handler().Handle(Request));

        erro.Codigo.ShouldBe("comum.rejeitado_pelo_crm");
        erro.Erros.ShouldBe(Erros);
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.CamposAlterados.ShouldBe(["etapa", "valor", "dataFechamento"]);
        Medida().ShouldBe(("oportunidade", "rejeitado"));
    }

    [Fact]
    public async Task DeveGravarFalhaERelancarAMesmaExcecaoSemSomarNaMetrica_QuandoOSalesforceEstiverIndisponivel()
    {
        var registros = Capturar();
        var indisponivel = new ServiceUnavailableException("comum.salesforce_indisponivel", "Não foi possível falar com o Salesforce.");
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, A<CancellationToken>._)).ThrowsAsync(indisponivel);

        var erro = await Should.ThrowAsync<ServiceUnavailableException>(() => Handler().Handle(Request));

        erro.ShouldBeSameAs(indisponivel);
        registros.ShouldHaveSingleItem().Resultado.ShouldBe(ResultadoAuditoria.Falha);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
        _atualizacoes.GetMeasurementSnapshot().ShouldBeEmpty();
    }

    // A oportunidade já mudou no Salesforce: a falha ao gravar o Sucesso sobe (500) e não vira um registro de Falha.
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

    private AtualizarOportunidadeHandler Handler() => new(_crm, new IntegrationHubMetrics(_servicos.GetRequiredService<IMeterFactory>()), _bus);

    private (object? Objeto, object? Resultado) Medida()
    {
        var medida = _atualizacoes.GetMeasurementSnapshot().ShouldHaveSingleItem();
        medida.Value.ShouldBe(1L);

        return (medida.Tags["objeto"], medida.Tags["resultado"]);
    }

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }
}
