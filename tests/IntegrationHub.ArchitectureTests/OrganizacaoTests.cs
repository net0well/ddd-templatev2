namespace IntegrationHub.ArchitectureTests;

public sealed class OrganizacaoTests
{
    private static readonly string[] PermitidosNaRaiz = ["DependencyInjection.cs", "Program.cs"];

    // Arquivos que mostram as pastas combinadas; arquivo novo de um assunto vai para a pasta dele.
    private static readonly string[] ArquivosNasPastas =
    [
        "src/IntegrationHub.SharedKernel/Primitives/Entity.cs",
        "src/IntegrationHub.SharedKernel/Rules/IBusinessRule.cs",
        "src/IntegrationHub.SharedKernel/Exceptions/DomainException.cs",
        "src/IntegrationHub.SharedKernel/Exceptions/BusinessRuleViolationException.cs",
        "src/IntegrationHub.Domain/Crm/ObjetoCrm.cs",
        "src/IntegrationHub.Application/Common/Exceptions/NotFoundException.cs",
        "src/IntegrationHub.Application/Common/Exceptions/ConflictException.cs",
        "src/IntegrationHub.Application/Common/Exceptions/RejeitadoPeloCrmException.cs",
        "src/IntegrationHub.Application/Common/Pagination/PagedResponse.cs",
        "src/IntegrationHub.Application/Common/Validation/RuleBuilderExtensions.cs",
        "src/IntegrationHub.Application/Common/Options/SincronismoOptions.cs",
        "src/IntegrationHub.Application/Common/Lifetimes/InjectableServicesExtensions.cs",
        "src/IntegrationHub.Application/Common/Status/SituacaoDependencia.cs",
        "src/IntegrationHub.Persistence/Context/IntegrationHubDbContext.cs",
        "src/IntegrationHub.Persistence/Context/IntegrationHubDbContextFactory.cs",
        "src/IntegrationHub.Persistence/Context/IntegrationHubDbContextOptions.cs",
        "src/IntegrationHub.Persistence/Helpers/SchemaHelper.cs",
        "src/IntegrationHub.Persistence/Helpers/LikeHelper.cs"
    ];

    [Fact]
    public void DeveTerSoDependencyInjectionEProgramNaRaiz_QuandoForUmProjetoDeSrc()
    {
        var soltos = PastasDosProjetos()
            .SelectMany(pasta => pasta.GetFiles("*.cs", SearchOption.TopDirectoryOnly))
            .Where(arquivo => !PermitidosNaRaiz.Contains(arquivo.Name))
            .Select(Solucao.CaminhoRelativo)
            .ToList();

        soltos.ShouldBeEmpty();
    }

    [Fact]
    public void DeveTerOsArquivosNasPastasCombinadas_QuandoForSharedKernelDomainApplicationEPersistence()
    {
        var faltando = ArquivosNasPastas
            .Where(caminho => !File.Exists(Path.Combine(Solucao.Raiz.FullName, caminho)))
            .ToList();
        var soltosNoCommon = new DirectoryInfo(Path.Combine(Solucao.PastaSrc.FullName, "IntegrationHub.Application", "Common"))
            .GetFiles("*.cs", SearchOption.TopDirectoryOnly)
            .Select(Solucao.CaminhoRelativo)
            .ToList();

        faltando.ShouldBeEmpty();
        soltosNoCommon.ShouldBeEmpty();
    }

    private static IEnumerable<DirectoryInfo> PastasDosProjetos() =>
        Solucao.PastaSrc.GetFiles("*.csproj", SearchOption.AllDirectories)
            .Where(arquivo => !arquivo.FullName.Split(Path.DirectorySeparatorChar).Any(parte => parte is "bin" or "obj"))
            .Select(arquivo => arquivo.Directory!);
}
