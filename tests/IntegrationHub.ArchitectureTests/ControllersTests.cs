using System.Reflection;
using System.Text.RegularExpressions;
using Asp.Versioning;
using IntegrationHub.Api.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace IntegrationHub.ArchitectureTests;

public sealed partial class ControllersTests
{
    [Fact]
    public void DeveHerdarABaseETerApiVersion_QuandoForControllerVersionado()
    {
        var controllers = typeof(ApiControllerBase).Assembly.GetTypes()
            .Where(tipo => tipo is { IsClass: true, IsAbstract: false } && tipo.IsSubclassOf(typeof(ControllerBase)))
            .ToList();

        // Todo controller da Api fica numa pasta de versão (Controllers/v1, v2...), herda a base e declara a versão.
        var violacoes = controllers
            .Where(controller => !PastaDeVersao().IsMatch(controller.Namespace ?? string.Empty)
                || !controller.IsSubclassOf(typeof(ApiControllerBase))
                || controller.GetCustomAttribute<ApiVersionAttribute>(inherit: false) is null)
            .Select(controller => controller.FullName)
            .ToList();

        controllers.ShouldNotBeEmpty();
        violacoes.ShouldBeEmpty();
    }

    [GeneratedRegex(@"^IntegrationHub\.Api\.Controllers\.v\d+$")]
    private static partial Regex PastaDeVersao();
}
