using System.Text.Json;
using FluentValidation;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Polly;

namespace IntegrationHub.Api.ErrorHandling;

public sealed class ProblemDetailsExceptionHandler(
    IProblemDetailsService problemDetails,
    IHostEnvironment ambiente,
    ILogger<ProblemDetailsExceptionHandler> logger) : IExceptionHandler
{
    private const string DetalheDaConcorrencia = "O registro foi alterado por outra operação. Tente de novo.";
    private const string DetalheDoSistemaExterno = "Não foi possível consultar o CRM no momento.";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, problema) = Converter(exception);

        // O ASP.NET Core não registra no log as exceções tratadas aqui; só as falhas inesperadas e as externas importam.
        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Erro inesperado ao atender a requisição.");
        else if (status == StatusCodes.Status503ServiceUnavailable)
            logger.LogWarning(exception, "Sistema externo indisponível ao atender a requisição.");

        problema.Status = status;
        httpContext.Response.StatusCode = status;

        return await problemDetails.TryWriteAsync(
            new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problema, Exception = exception });
    }

    private (int Status, ProblemDetails Problema) Converter(Exception exception) => exception switch
    {
        ValidationException validacao => (StatusCodes.Status400BadRequest, new HttpValidationProblemDetails(ErrosEmCamelCase(validacao))
        {
            Title = TitulosErro.DadosInvalidos,
            Extensions = { ["codigo"] = CodigosErro.Validacao }
        }),
        NotFoundException naoEncontrado => (StatusCodes.Status404NotFound,
            Problema(TitulosErro.RecursoNaoEncontrado, naoEncontrado.Codigo, naoEncontrado.Message)),
        ConflictException conflito => (StatusCodes.Status409Conflict,
            Problema(TitulosErro.Conflito, conflito.Codigo, conflito.Message)),
        DbUpdateConcurrencyException => (StatusCodes.Status409Conflict,
            Problema(TitulosErro.Conflito, CodigosErro.Concorrencia, DetalheDaConcorrencia)),
        BusinessRuleViolationException regra => (StatusCodes.Status422UnprocessableEntity,
            Problema(TitulosErro.RegraDeNegocioViolada, regra.Code, regra.Message)),
        RejeitadoPeloCrmException rejeitado => (StatusCodes.Status422UnprocessableEntity,
            Problema(TitulosErro.RecusadoPeloCrm, rejeitado.Codigo, rejeitado.Message)),
        ServiceUnavailableException indisponivel => (StatusCodes.Status503ServiceUnavailable,
            Problema(TitulosErro.SistemaExternoIndisponivel, indisponivel.Codigo, indisponivel.Message)),
        HttpRequestException or ExecutionRejectedException => (StatusCodes.Status503ServiceUnavailable,
            Problema(TitulosErro.SistemaExternoIndisponivel, CodigosErro.SistemaExternoIndisponivel, DetalheDoSistemaExterno)),
        _ => (StatusCodes.Status500InternalServerError,
            Problema(TitulosErro.ErroInterno, CodigosErro.ErroInterno, ambiente.IsDevelopment() ? exception.Message : null))
    };

    private static ProblemDetails Problema(string titulo, string codigo, string? detalhe) =>
        new() { Title = titulo, Detail = detalhe, Extensions = { ["codigo"] = codigo } };

    private static Dictionary<string, string[]> ErrosEmCamelCase(ValidationException validacao) =>
        validacao.Errors
            .GroupBy(erro => NomeEmCamelCase(erro.PropertyName))
            .ToDictionary(grupo => grupo.Key, grupo => grupo.Select(erro => erro.ErrorMessage).ToArray());

    // "Registros[3].IdUsuario" vira "registros[3].idUsuario", no mesmo formato do JSON.
    private static string NomeEmCamelCase(string propriedade) =>
        string.Join('.', propriedade.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
