using IntegrationHub.Application.TransferObjects.Casos;
using IntegrationHub.Connectors.Salesforce.ExternalModels;
using IntegrationHub.Connectors.Salesforce.Mappers;

namespace IntegrationHub.Connectors.Salesforce.Tests.Mappers;

public sealed class CasoMapperTests
{
    [Fact]
    public void DeveLevarOsNoveCampos_QuandoConverterUmCasoFechado()
    {
        var registro = new CaseRegistro(
            "500gL00001naJnRQAU", "00001030", "Caso Teste 05 - Atualização de cadastro", "Closed", "Medium", "Web",
            "001gL00002ICAD8QAP", "2026-12-14T17:43:58.000+0000", "2026-12-15T09:10:11.000+0000");

        var caso = CasoMapper.ParaDto(registro);

        caso.ShouldBe(new CasoDto(
            "500gL00001naJnRQAU", "00001030", "Caso Teste 05 - Atualização de cadastro", "Closed", "Medium", "Web",
            "001gL00002ICAD8QAP", new DateTimeOffset(2026, 12, 14, 17, 43, 58, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 15, 9, 10, 11, TimeSpan.Zero)));
    }

    [Fact]
    public void DeveDeixarFechadoEmNulo_QuandoOCasoEstiverAberto()
    {
        var aberto = new CaseRegistro(
            "500gL00001naJnQQAU", "00001029", "Caso Teste 04 - Integração parada", "New", "High", "Email",
            "001gL00002ICAD8QAP", "2026-12-14T17:43:58.000+0000", null);

        var caso = CasoMapper.ParaDto(aberto);

        caso.FechadoEm.ShouldBeNull();
        caso.CriadoEm.ShouldBe(new DateTimeOffset(2026, 12, 14, 17, 43, 58, TimeSpan.Zero));
        caso.Status.ShouldBe("New");
    }

    // O Salesforce manda null no campo vazio; texto vazio também sai como null.
    [Fact]
    public void DeveDeixarNulo_QuandoUmCampoVierVazio()
    {
        var semConta = new CaseRegistro(
            "500gL00001naJnSQAU", "00001031", "", "Escalated", null, "Phone", "", "2026-12-14T17:43:58.000+0000", null);

        var caso = CasoMapper.ParaDto(semConta);

        caso.Assunto.ShouldBeNull();
        caso.Prioridade.ShouldBeNull();
        caso.ContaIdCrm.ShouldBeNull();
        caso.Origem.ShouldBe("Phone");
    }
}
