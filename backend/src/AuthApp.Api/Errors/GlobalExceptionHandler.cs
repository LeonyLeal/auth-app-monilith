using System.Diagnostics;
using AuthApp.Application.Common.Errors;
using Microsoft.AspNetCore.Diagnostics;

namespace AuthApp.Api.Errors;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        httpContext.Response.ContentType = "application/json";

        switch (exception)
        {
            case ValidationException validationException:
                httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
                await httpContext.Response.WriteAsJsonAsync(
                    new
                    {
                        code = validationException.Code,
                        message = validationException.Message,
                        errors = validationException.Errors
                    },
                    cancellationToken);
                return true;

            case ConflictException conflictException:
                httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
                await httpContext.Response.WriteAsJsonAsync(
                    new
                    {
                        code = conflictException.Code,
                        message = conflictException.Message
                    },
                    cancellationToken);
                return true;

            default:
                httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
                await httpContext.Response.WriteAsJsonAsync(
                    new
                    {
                        code = "internal_server_error",
                        message = "An unexpected error occurred.",
                        traceId
                    },
                    cancellationToken);
                return true;
        }
    }
}
