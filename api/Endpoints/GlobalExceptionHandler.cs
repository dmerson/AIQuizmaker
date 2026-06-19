// Centralized exception handler — CC-1
// Maps known exception types to the stable { code, message } wire shape.
// Registered via builder.Services.AddExceptionHandler<GlobalExceptionHandler>()
// and activated by app.UseExceptionHandler().
//
// KNOWN mappings:
//   AiUnavailableException    → 502  ai_unavailable
//   AiInvalidResponseException → 502  ai_invalid_response
//   anything else             → 500  internal_error  (no details leaked)

using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using QuizMaker.Api.Endpoints.Generation;

namespace QuizMaker.Api.Endpoints;

internal sealed class GlobalExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, code, message) = exception switch
        {
            AiUnavailableException => (
                StatusCodes.Status502BadGateway,
                "ai_unavailable",
                "The question generator is temporarily unavailable. Please try again."),

            AiInvalidResponseException => (
                StatusCodes.Status502BadGateway,
                "ai_invalid_response",
                "The question generator returned an unexpected response. Please try again."),

            _ => (
                StatusCodes.Status500InternalServerError,
                "internal_error",
                "An unexpected error occurred.")
        };

        httpContext.Response.StatusCode  = statusCode;
        httpContext.Response.ContentType = "application/json";

        var payload = JsonSerializer.Serialize(new { code, message });
        await httpContext.Response.WriteAsync(payload, cancellationToken);

        return true; // handled — short-circuit the pipeline
    }
}
