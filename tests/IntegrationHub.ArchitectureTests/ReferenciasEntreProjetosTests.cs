using System.Reflection;

namespace IntegrationHub.ArchitectureTests;

public sealed class ReferenciasEntreProjetosTests
{
    private const string SharedKernel = "IntegrationHub.SharedKernel";
    private const string Dominio = "IntegrationHub.Domain";
    private const string Aplicacao = "IntegrationHub.Application";
    private const string Persistencia = "IntegrationHub.Persistence";
    private const string Infraestrutura = "IntegrationHub.Infrastructure";
    private const string Api = "IntegrationHub.Api";
    private const string Jobs = "IntegrationHub.Jobs";
    private const string AppHost = "IntegrationHub.AppHost";
    private const string Bff = "IntegrationHub.Bff";
    private const string PrefixoDaSolucao = "IntegrationHub.";
    private const string PrefixoConector = "IntegrationHub.Connectors.";

    private static readonly string[] PacotesDeBancoEWeb = ["Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore"];

    [Fact]
    public void DeveNaoTerReferencias_QuandoForOSharedKernel()
    {
        var sharedKernel = Projeto(SharedKernel);

        sharedKernel.Sdk.ShouldBe("Microsoft.NET.Sdk");
        sharedKernel.Projetos.ShouldBeEmpty();
        sharedKernel.Pacotes.ShouldBeEmpty();
        sharedKernel.Frameworks.ShouldBeEmpty();
    }

    [Fact]
    public void DeveReferenciarSoOSharedKernel_QuandoForODominio()
    {
        var dominio = Projeto(Dominio);

        dominio.Projetos.ShouldBe([SharedKernel]);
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
    public void DeveNaoUsarEfCoreNemAspNetCore_QuandoForAAplicacao()
    {
        // O assembly compilado mostra também o que chegaria por um pacote indireto.
        var referencias = Assembly.Load(Aplicacao).GetReferencedAssemblies()
            .Select(referencia => referencia.Name ?? string.Empty)
            .ToList();

        referencias.ShouldContain("FluentValidation");
        referencias.Where(EhPacoteDeBancoOuWeb).ShouldBeEmpty();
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
    public void DeveNaoReferenciarOutrosProjetos_QuandoForOBff()
    {
        var bff = Projeto(Bff);

        var referencias = Assembly.Load(Bff).GetReferencedAssemblies()
            .Select(referencia => referencia.Name ?? string.Empty)
            .ToList();

        bff.Projetos.ShouldBeEmpty();
        referencias.Where(nome => nome.StartsWith(PrefixoDaSolucao, StringComparison.Ordinal)).ShouldBeEmpty();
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

    // Projeto fora da tabela não pode referenciar nada até entrar nela.
    private static bool Permitida(string projeto, string referencia) => projeto switch
    {
        SharedKernel => false,
        Dominio => referencia == SharedKernel,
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
