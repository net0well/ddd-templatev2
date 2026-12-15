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
        "src/IntegrationHub.Domain/Usuarios/PerfilUsuario.cs",
        "src/IntegrationHub.Domain/Usuarios/TravaAcessoHelper.cs",
        "src/IntegrationHub.Domain/Usuarios/Rules/ProprioAcessoNaoPodeMudarRule.cs",
        "src/IntegrationHub.Domain/Usuarios/Rules/HubMantemAdministradorAtivoRule.cs",
        "src/IntegrationHub.Domain/Auditoria/RegistroAuditoria.cs",
        "src/IntegrationHub.Domain/Auditoria/AcaoAuditoria.cs",
        "src/IntegrationHub.Domain/Auditoria/ObjetoAuditoria.cs",
        "src/IntegrationHub.Domain/Auditoria/ResultadoAuditoria.cs",
        "src/IntegrationHub.Domain/Auditoria/IRegistroAuditoriaRepository.cs",
        "src/IntegrationHub.Application/Common/Exceptions/NotFoundException.cs",
        "src/IntegrationHub.Application/Common/Exceptions/ConflictException.cs",
        "src/IntegrationHub.Application/Common/Exceptions/RejeitadoPeloCrmException.cs",
        "src/IntegrationHub.Application/Common/Exceptions/ServiceUnavailableException.cs",
        "src/IntegrationHub.Application/Ports/IUsuarioPort.cs",
        "src/IntegrationHub.Application/Ports/ICrmLeadPort.cs",
        "src/IntegrationHub.Application/Common/Pagination/PagedResponse.cs",
        "src/IntegrationHub.Application/Common/Validation/RuleBuilderExtensions.cs",
        "src/IntegrationHub.Application/Common/Options/BootstrapOptions.cs",
        "src/IntegrationHub.Application/Common/Lifetimes/InjectableServicesExtensions.cs",
        "src/IntegrationHub.Application/Common/Metrics/IntegrationHubMetrics.cs",
        "src/IntegrationHub.Application/Common/Status/SituacaoDependencia.cs",
        "src/IntegrationHub.Persistence/Context/IntegrationHubDbContext.cs",
        "src/IntegrationHub.Persistence/Context/IntegrationHubDbContextFactory.cs",
        "src/IntegrationHub.Persistence/Context/IntegrationHubDbContextOptions.cs",
        "src/IntegrationHub.Persistence/Helpers/SchemaHelper.cs",
        "src/IntegrationHub.Persistence/Helpers/LikeHelper.cs",
        "src/IntegrationHub.Persistence/Configurations/RegistroAuditoriaConfiguration.cs",
        "src/IntegrationHub.Persistence/Repositories/RegistroAuditoriaRepository.cs",
        "src/IntegrationHub.Persistence/Queries/RegistroAuditoriaQueries.cs",
        "src/IntegrationHub.Persistence/Migrations/IntegrationHubDbContextModelSnapshot.cs"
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

    // Toda a configuração do BFF fica no DependencyInjection.cs: o Program.cs só cria, configura, monta e roda.
    [Fact]
    public void DeveTerSoOsArquivosPermitidosNaRaiz_QuandoForOBff()
    {
        var pastaBff = new DirectoryInfo(Path.Combine(Solucao.PastaSrc.FullName, "IntegrationHub.Bff"));
        var soltos = pastaBff.GetFiles("*", SearchOption.TopDirectoryOnly)
            .Select(arquivo => arquivo.Name)
            .Where(nome => nome is not ("Program.cs" or "DependencyInjection.cs" or "IntegrationHub.Bff.csproj")
                && !(nome.StartsWith("appsettings", StringComparison.Ordinal) && nome.EndsWith(".json", StringComparison.Ordinal)))
            .ToList();
        var instrucoesDoProgram = File.ReadAllLines(Path.Combine(pastaBff.FullName, "Program.cs"))
            .Where(linha => !linha.TrimStart().StartsWith("using ", StringComparison.Ordinal))
            .Aggregate(string.Empty, (codigo, linha) => codigo + " " + linha)
            .Split(';')
            .Select(instrucao => string.Join(' ', instrucao.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
            .Where(instrucao => instrucao.Length > 0)
            .ToList();

        soltos.ShouldBeEmpty();
        instrucoesDoProgram.ShouldBe(
        [
            "var builder = WebApplication.CreateBuilder(args)",
            "builder.AddIntegrationHubBff()",
            "var app = builder.Build()",
            "app.UseIntegrationHubBff()",
            "await app.RunAsync()",
        ]);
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
