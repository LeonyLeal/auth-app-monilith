using System.Diagnostics;
using AuthApp.Api.Authentication;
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
            case InvalidOriginException:
                httpContext.Response.StatusCode = StatusCodes.Status403Forbidden;
                await httpContext.Response.WriteAsJsonAsync(
                    new
                    {
                        type = "https://httpstatuses.com/403",
                        title = "Forbidden",
                        status = StatusCodes.Status403Forbidden,
                        code = "invalid_origin",
                        traceId
                    },
                    cancellationToken);
                return true;

            case ValidationException validationException:
                httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
                await httpContext.Response.WriteAsJsonAsync(
                    new
                    {
                        type = "https://httpstatuses.com/400",
                        title = "Validation failed",
                        status = StatusCodes.Status400BadRequest,
                        code = validationException.Code,
                        errors = validationException.Errors,
                        traceId
                    },
                    cancellationToken);
                return true;

            case ConflictException conflictException:
                httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
                await httpContext.Response.WriteAsJsonAsync(
                    new
                    {
                        type = "https://httpstatuses.com/409",
                        title = "Email is already registered",
                        status = StatusCodes.Status409Conflict,
                        code = conflictException.Code,
                        traceId
                    },
                    cancellationToken);
                return true;

            case AuthenticationException authenticationException:
                await WriteUnauthorizedAsync(httpContext, authenticationException.Code, traceId, cancellationToken);
                return true;

            case InvalidSessionException invalidSessionException:
                await WriteUnauthorizedAsync(httpContext, invalidSessionException.Code, traceId, cancellationToken);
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

    private static Task WriteUnauthorizedAsync(
        HttpContext httpContext,
        string code,
        string traceId,
        CancellationToken cancellationToken)
    {
        httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;

        return httpContext.Response.WriteAsJsonAsync(
            new
            {
                type = "https://httpstatuses.com/401",
                title = "Unauthorized",
                status = StatusCodes.Status401Unauthorized,
                code,
                traceId
            },
            cancellationToken);
    }
}
