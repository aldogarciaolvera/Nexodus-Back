using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nexodus_Back.Core.Exceptions;

namespace Nexodus_Back.API.Middleware;

/// <summary>
/// Global exception handler that intercepts domain and unhandled exceptions,
/// transforms them into standardized ProblemDetails (RFC 7807/9457), and logs error diagnostics.
/// </summary>
public class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IHostEnvironment env) : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IHostEnvironment _env = env ?? throw new ArgumentNullException(nameof(env));

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            ValidationException => (StatusCodes.Status400BadRequest, "Bad Request"),
            BadHttpRequestException badRequestEx => (
                badRequestEx.StatusCode,
                ReasonPhrases.GetReasonPhrase(badRequestEx.StatusCode) is { Length: > 0 } phrase
                    ? phrase
                    : "Bad Request"),
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Forbidden"),
            NotFoundException => (StatusCodes.Status404NotFound, "Not Found"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error")
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception occurred while processing request on {Path}", httpContext.Request.Path);
        }
        else if (exception is BadHttpRequestException)
        {
            _logger.LogWarning(exception, "Malformed HTTP request rejected on {Path}", httpContext.Request.Path);
        }
        else
        {
            _logger.LogWarning("Handled domain exception {ExceptionType} on {Path}: {Message}", exception.GetType().Name, httpContext.Request.Path, exception.Message);
        }

        httpContext.Response.StatusCode = statusCode;

        if (exception is ValidationException validationEx)
        {
            var validationProblem = new HttpValidationProblemDetails(validationEx.Errors)
            {
                Status = statusCode,
                Title = title,
                Detail = validationEx.Message,
                Instance = httpContext.Request.Path
            };

            await httpContext.Response.WriteAsJsonAsync(
                validationProblem,
                options: null,
                contentType: "application/problem+json",
                cancellationToken: cancellationToken);
            return true;
        }

        var detail = statusCode switch
        {
            StatusCodes.Status500InternalServerError when !_env.IsDevelopment()
                => "Ocurrió un error inesperado al procesar tu solicitud. Intenta de nuevo más tarde.",
            _ when exception is BadHttpRequestException && !_env.IsDevelopment()
                => "La solicitud contiene datos inválidos o mal formados.",
            _ => exception.Message
        };

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);
        return true;
    }
}
