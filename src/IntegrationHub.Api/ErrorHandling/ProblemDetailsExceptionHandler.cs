using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;

namespace IntegrationHub.Api.ErrorHandling;

public sealed class ProblemDetailsExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ValidationException validacao)
            return false;

        var problema = new HttpValidationProblemDetails(ErrosEmCamelCase(validacao))
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Dados inválidos",
            Extensions = { ["codigo"] = "comum.validacao" }
        };
        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

        return await problemDetails.TryWriteAsync(
            new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problema, Exception = exception });
    }

    private static Dictionary<string, string[]> ErrosEmCamelCase(ValidationException validacao) =>
        validacao.Errors
            .GroupBy(erro => NomeEmCamelCase(erro.PropertyName))
            .ToDictionary(grupo => grupo.Key, grupo => grupo.Select(erro => erro.ErrorMessage).ToArray());

    // "Registros[3].IdCrm" vira "registros[3].idCrm", no mesmo formato do JSON.
    private static string NomeEmCamelCase(string propriedade) =>
        string.Join('.', propriedade.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
