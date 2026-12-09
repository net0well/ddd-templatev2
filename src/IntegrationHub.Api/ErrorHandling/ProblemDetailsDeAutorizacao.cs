using IntegrationHub.Application.Common.Lifetimes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;

namespace IntegrationHub.Api.ErrorHandling;

// Token ausente ou inválido vira 401 e papel faltando vira 403, os dois em ProblemDetails com código.
public sealed class ProblemDetailsDeAutorizacao(IProblemDetailsService problemDetails)
    : IAuthorizationMiddlewareResultHandler, IInjectSingleton
{
    private readonly AuthorizationMiddlewareResultHandler _padrao = new();

    public async Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Challenged)
        {
            await context.ChallengeAsync();
            await EscreverAsync(context, StatusCodes.Status401Unauthorized, TitulosDeErro.NaoAutenticado, CodigosDeErro.NaoAutenticado);
        }
        else if (authorizeResult.Forbidden)
        {
            await context.ForbidAsync();
            await EscreverAsync(context, StatusCodes.Status403Forbidden, TitulosDeErro.AcessoNegado, CodigosDeErro.AcessoNegado);
        }
        else
        {
            await _padrao.HandleAsync(next, context, policy, authorizeResult);
        }
    }

    private async Task EscreverAsync(HttpContext context, int status, string titulo, string codigo)
    {
        context.Response.StatusCode = status;
        await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = status, Title = titulo, Extensions = { ["codigo"] = codigo } }
        });
    }
}
