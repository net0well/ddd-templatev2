namespace IntegrationHub.ArchitectureTests;

public sealed class ReferenciasEntreProjetosTests
{
    private const string Dominio = "IntegrationHub.Domain";
    private const string Aplicacao = "IntegrationHub.Application";
    private const string Persistencia = "IntegrationHub.Persistence";
    private const string Infraestrutura = "IntegrationHub.Infrastructure";
    private const string Api = "IntegrationHub.Api";
    private const string Jobs = "IntegrationHub.Jobs";
    private const string AppHost = "IntegrationHub.AppHost";
    private const string PrefixoConector = "IntegrationHub.Connectors.";

    private static readonly string[] PacotesDeBancoEWeb = ["Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore"];

    [Fact]
    public void DeveNaoTerReferencias_QuandoForODominio()
    {
        var dominio = Projeto(Dominio);

        dominio.Projetos.ShouldBeEmpty();
        dominio.Pacotes.ShouldBeEmpty();
        dominio.Frameworks.ShouldBeEmpty();
    }

    [Fact]
    public void DeveReferenciarSoODominio_QuandoForAAplicacao()
    {
        var aplicacao = Projeto(Aplicacao);

        aplicacao.Sdk.ShouldBe("Microsoft.NET.Sdk");
        aplicacao.Projetos.ShouldBeSubsetOf([Dominio]);
        aplicacao.Frameworks.ShouldBeEmpty();
        aplicacao.Pacotes.Where(EhPacoteDeBancoOuWeb).ShouldBeEmpty();
    }

    [Fact]
    public void DeveReferenciarSoAAplicacao_QuandoForUmConector()
    {
        var conectores = Solucao.ProjetosDeSrc().Where(projeto => EhConector(projeto.Nome)).ToList();

        conectores.ShouldNotBeEmpty();
        conectores.SelectMany(conector => conector.Projetos.Where(referencia => referencia != Aplicacao)
                .Select(referencia => $"{conector.Nome} -> {referencia}"))
            .ShouldBeEmpty();
        conectores.SelectMany(conector => conector.Pacotes.Where(EhPacoteDeBancoOuWeb)
                .Select(pacote => $"{conector.Nome} -> {pacote}"))
            .ShouldBeEmpty();
    }

    [Fact]
    public void DeveNaoSeReferenciar_QuandoForemApiEJobs()
    {
        Projeto(Api).Projetos.ShouldNotContain(Jobs);
        Projeto(Jobs).Projetos.ShouldNotContain(Api);
    }

    [Fact]
    public void DeveUsarSoReferenciasPermitidas_QuandoForQualquerProjetoDeSrc()
    {
        var violacoes = Solucao.ProjetosDeSrc()
            .SelectMany(projeto => projeto.Projetos
                .Where(referencia => !Permitida(projeto.Nome, referencia))
                .Select(referencia => $"{projeto.Nome} -> {referencia}"))
            .ToList();

        violacoes.ShouldBeEmpty();
    }

    // Tabela de docs/ESTRUTURA-SOLUCAO.md, seção 3. Projeto fora da tabela não pode referenciar nada até entrar nela.
    private static bool Permitida(string projeto, string referencia) => projeto switch
    {
        Dominio => false,
        Aplicacao => referencia == Dominio,
        Persistencia => referencia == Aplicacao,
        Infraestrutura => referencia is Aplicacao or Persistencia,
        Api or Jobs => referencia is Aplicacao or Persistencia or Infraestrutura || EhConector(referencia),
        AppHost => referencia is Api or Jobs,
        _ when EhConector(projeto) => referencia == Aplicacao,
        _ => false
    };

    private static ProjetoCsproj Projeto(string nome) => Solucao.ProjetosDeSrc().Single(projeto => projeto.Nome == nome);

    private static bool EhConector(string nome) => nome.StartsWith(PrefixoConector, StringComparison.Ordinal);

    private static bool EhPacoteDeBancoOuWeb(string pacote) =>
        PacotesDeBancoEWeb.Any(prefixo => pacote.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase));
}
