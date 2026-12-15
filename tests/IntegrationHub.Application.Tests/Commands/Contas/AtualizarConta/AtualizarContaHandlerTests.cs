using System.Diagnostics.Metrics;
using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Commands.Contas.AtualizarConta;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Common.Metrics;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Contas;
using IntegrationHub.Domain.Auditoria;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Wolverine;

namespace IntegrationHub.Application.Tests.Commands.Contas.AtualizarConta;

public sealed class AtualizarContaHandlerTests : IDisposable
{
    private const string IdCrm = "001gL00002IDMCDQA5";
    private const string Erros = "FIELD_CUSTOM_VALIDATION_EXCEPTION: Telefone fora do padrão; REQUIRED_FIELD_MISSING: Campo obrigatório";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");
    private static readonly AtualizarContaRequest Request = new(IdCrm, "Acme Teste", "+55 11 5555-0100", null, "Technology", Autor);
    private static readonly CamposContaDto Campos = new("Acme Teste", "+55 11 5555-0100", null, "Technology");

    private readonly ICrmContaPort _crm = A.Fake<ICrmContaPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();
    private readonly ServiceProvider _servicos = new ServiceCollection().AddMetrics().BuildServiceProvider();
    private readonly MetricCollector<long> _atualizacoes;

    public AtualizarContaHandlerTests() =>
        _atualizacoes = new(_servicos.GetRequiredService<IMeterFactory>(), IntegrationHubMetrics.Nome, "integrationhub.atualizacoes_imediatas");

    [Fact]
    public async Task DeveGravarSucessoComOsNomesDosCamposEnviados_QuandoOSalesforceAtualizar()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, CancellationToken.None)).Returns(ResultadoAtualizacaoRegistroDto.Atualizado);

        await Handler().Handle(Request);

        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Atualizar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Conta);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(IdCrm, null, null));
        registro.CamposAlterados.ShouldBe(["nome", "telefone", "setor"]);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Perfil.ShouldBeNull();
        registro.CamposAlterados.ShouldNotContain("Acme Teste");
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
        Medida().ShouldBe(("conta", "atualizado"));
    }

    [Fact]
    public async Task DeveGuardarOsQuatroCampos_QuandoTodosForemEnviados()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(A<string>._, A<CamposContaDto>._, A<CancellationToken>._)).Returns(ResultadoAtualizacaoRegistroDto.Atualizado);

        await Handler().Handle(new AtualizarContaRequest(IdCrm, "Acme", "+55 11 5555-0100", "https://acme.example.com", "Technology", Autor));

        registros.ShouldHaveSingleItem().CamposAlterados.ShouldBe(["nome", "telefone", "site", "setor"]);
    }

    // Uma chamada só, o PATCH, sem ler a conta antes; o token de quem chamou não chega ao Salesforce.
    [Fact]
    public async Task DeveFazerUmaChamadaSoAoPortSemLerAntes_QuandoAtualizar()
    {
        Capturar();
        A.CallTo(() => _crm.AtualizarAsync(A<string>._, A<CamposContaDto>._, A<CancellationToken>._)).Returns(ResultadoAtualizacaoRegistroDto.Atualizado);

        await Handler().Handle(Request);

        A.CallTo(_crm).MustHaveHappenedOnceExactly();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, CancellationToken.None)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveLancar404EGravarFalha_QuandoAContaNaoExistir()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, A<CancellationToken>._)).Returns(ResultadoAtualizacaoRegistroDto.NaoEncontrado);

        var erro = await Should.ThrowAsync<NotFoundException>(() => Handler().Handle(Request));

        erro.Codigo.ShouldBe("contas.conta_nao_encontrada");
        erro.Message.ShouldBe("Conta não encontrada no Salesforce.");
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Atualizar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Conta);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
        registro.CamposAlterados.ShouldBe(["nome", "telefone", "setor"]);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
        Medida().ShouldBe(("conta", "nao_encontrado"));
    }

    [Fact]
    public async Task DeveLancarRecusadoPeloCrmComOsErrosEGravarFalha_QuandoOSalesforceRecusar()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, A<CancellationToken>._)).Returns(ResultadoAtualizacaoRegistroDto.Recusado(Erros));

        var erro = await Should.ThrowAsync<RejeitadoPeloCrmException>(() => Handler().Handle(Request));

        erro.Codigo.ShouldBe("comum.rejeitado_pelo_crm");
        erro.Erros.ShouldBe(Erros);
        erro.Message.ShouldNotContain("Telefone fora do padrão");
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
        Medida().ShouldBe(("conta", "rejeitado"));
    }

    // 503 quando o Salesforce está fora; 500 quando responde o que o hub não espera. Nenhum dos dois soma na métrica.
    [Theory]
    [InlineData(503)]
    [InlineData(500)]
    public async Task DeveGravarFalhaERelancarAMesmaExcecaoSemSomarNaMetrica_QuandoOSalesforceFalhar(int status)
    {
        var registros = Capturar();
        Exception falha = status == 503
            ? new ServiceUnavailableException("comum.salesforce_indisponivel", "Não foi possível falar com o Salesforce.")
            : new InvalidOperationException("O Salesforce recusou a chamada.");
        A.CallTo(() => _crm.AtualizarAsync(IdCrm, Campos, A<CancellationToken>._)).ThrowsAsync(falha);

        var erro = await Should.ThrowAsync<Exception>(() => Handler().Handle(Request));

        erro.ShouldBeSameAs(falha);
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.CamposAlterados.ShouldBe(["nome", "telefone", "setor"]);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
        _atualizacoes.GetMeasurementSnapshot().ShouldBeEmpty();
    }

    // A conta já mudou no Salesforce: a falha ao gravar o Sucesso sobe (500) e não vira um registro de Falha.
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

    private AtualizarContaHandler Handler() => new(_crm, new IntegrationHubMetrics(_servicos.GetRequiredService<IMeterFactory>()), _bus);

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
