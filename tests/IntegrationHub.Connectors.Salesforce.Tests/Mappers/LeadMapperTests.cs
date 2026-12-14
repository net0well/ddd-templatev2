using IntegrationHub.Application.TransferObjects.Leads;
using IntegrationHub.Connectors.Salesforce.ExternalModels;
using IntegrationHub.Connectors.Salesforce.Mappers;

namespace IntegrationHub.Connectors.Salesforce.Tests.Mappers;

public sealed class LeadMapperTests
{
    [Fact]
    public void DeveLevarOsOitoCampos_QuandoConverterUmLead()
    {
        var registro = new LeadRegistro(
            "00QgL00000m8lSjUAI", "Lara Teste", "Empresa Teste A", "lara.teste@example.com", "+55 11 5555-0300",
            "Open - Not Contacted", "Web", "2026-12-09T16:21:33.000+0000");

        var lead = LeadMapper.ParaDto(registro);

        lead.ShouldBe(new LeadDto(
            "00QgL00000m8lSjUAI", "Lara Teste", "Empresa Teste A", "lara.teste@example.com", "+55 11 5555-0300",
            "Open - Not Contacted", "Web", new DateTimeOffset(2026, 12, 9, 16, 21, 33, TimeSpan.Zero)));
    }

    // O Salesforce manda null no campo vazio; texto vazio também sai como null.
    [Fact]
    public void DeveDeixarOEmailNulo_QuandoOLeadNaoTiverEmail()
    {
        var semEmail = new LeadRegistro(
            "00QgL00000m8lSkUAI", "Mateus Exemplo", "Empresa Teste B", null, "", "Working - Contacted", null,
            "2026-12-09T16:21:33.000+0000");

        var lead = LeadMapper.ParaDto(semEmail);

        lead.Email.ShouldBeNull();
        lead.Telefone.ShouldBeNull();
        lead.Origem.ShouldBeNull();
        lead.Nome.ShouldBe("Mateus Exemplo");
        lead.Empresa.ShouldBe("Empresa Teste B");
        lead.Status.ShouldBe("Working - Contacted");
    }
}
