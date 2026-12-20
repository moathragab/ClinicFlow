using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ClinicFlow.Server.Common.Exceptions;

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IHostEnvironment env) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = 499;
            return true;
        }

        if (exception is BadHttpRequestException badReq)
        {
            logger.LogWarning(badReq, "Bad HTTP request for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = badReq.StatusCode;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = badReq.StatusCode,
                Title = "Invalid request",
                Detail = env.IsDevelopment() || env.IsEnvironment("Testing") ? badReq.Message : "Malformed or oversized request.",
                Instance = httpContext.Request.Path
            }, cancellationToken);
            return true;
        }

        logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);

        var isInfraError = exception.TargetSite?.DeclaringType?.Namespace?.Contains(".Services", StringComparison.Ordinal) == true &&
                           exception.Message.Contains("Cloudinary", StringComparison.OrdinalIgnoreCase);

        var (status, title) = exception switch
        {
            ArgumentException => (StatusCodes.Status400BadRequest, "Invalid request"),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            InvalidOperationException when !isInfraError => (StatusCodes.Status409Conflict, "Operation conflict"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")
        };

        var exposeMessage = env.IsDevelopment() || env.IsEnvironment("Testing") ||
            (exception.Source?.StartsWith("ClinicFlow", StringComparison.Ordinal) == true &&
             status != StatusCodes.Status500InternalServerError);

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = exposeMessage ? exception.Message : "Please try again later.",
            Instance = httpContext.Request.Path
        };

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
