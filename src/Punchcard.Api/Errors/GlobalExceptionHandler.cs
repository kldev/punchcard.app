using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Punchcard.Api.Errors;

/// <summary>
/// Every exception of a request as ProblemDetails. A refusal (<see cref="RefusedException"/>) is an answer, not an
/// error: its status comes from the number's range and the body lists every problem; it is not logged as an error.
/// Anything else is a 500 without details, logged here: since .NET 10 the middleware does not log a handled exception.
/// </summary>
internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<GlobalExceptionHandler> logger
) : IExceptionHandler
{
    /// <summary>The client closed the connection; nobody reads the answer (nginx's code).</summary>
    private const int ClientClosedRequest = 499;

    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is OperationCanceledException && http.RequestAborted.IsCancellationRequested)
        {
            http.Response.StatusCode = ClientClosedRequest;
            return true;
        }

        ProblemDetails problem;
        if (exception is RefusedException refused)
        {
            problem = new ProblemDetails
            {
                Status = refused.Status,
                Title = Title(refused.Status),
                Detail = refused.Problems[0].Detail,
                Extensions = { ["problems"] = refused.Problems },
            };
        }
        else
        {
            logger.LogError(
                exception,
                "Unhandled exception on {Method} {Path}",
                http.Request.Method,
                http.Request.Path
            );
            problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred.",
            };
        }

        http.Response.StatusCode = problem.Status.Value;
        return await problemDetails.TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = http,
                ProblemDetails = problem,
                Exception = exception,
            }
        );
    }

    private static string Title(int status) =>
        status switch
        {
            StatusCodes.Status403Forbidden => "Not allowed.",
            StatusCodes.Status404NotFound => "Not found.",
            StatusCodes.Status409Conflict => "Conflict with the stored data.",
            _ => "The request is not valid.",
        };
}
