using System.Security.Claims;
using Microsoft.AspNetCore.WebUtilities;
using SmartSociety.Api.Auth;
using SmartSociety.Domain.Auditing;

namespace SmartSociety.Api.Middleware;

public sealed class ApiErrors(
    RequestDelegate next,
    ILogger<ApiErrors> logger,
    IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            try
            {
                await next(context);
            }
            catch (BadHttpRequestException exception) when (exception.StatusCode is >= 400 and < 500)
            {
                logger.LogWarning(new EventId(1001, "InvalidHttpRequest"),
                    "Invalid HTTP request with status {StatusCode}; trace {TraceId}.",
                    exception.StatusCode, context.TraceIdentifier);
                if (context.Response.HasStarted)
                {
                    throw;
                }

                context.Response.Clear();
                context.Response.StatusCode = exception.StatusCode;
            }

            var statusCode = context.Response.StatusCode;
            var metadata = AccessAudit.GetPendingRejectedRequest(context);
            if (statusCode is >= 400 and < 500 and not StatusCodes.Status429TooManyRequests &&
                metadata is not null)
            {
                await AccessAudit.RecordAsync(context, context.User.FindFirstValue("sub"),
                    metadata.Action, metadata.ResourceType, AuditOutcome.Denied);
            }

            if (!context.Response.HasStarted && statusCode >= 400)
            {
                await WriteProblem(context, statusCode);
            }
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(new EventId(1002, "UnhandledRequestError"),
                exception, "Unhandled request error; trace {TraceId}.",
                context.TraceIdentifier);
            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();
            await WriteProblem(context, StatusCodes.Status500InternalServerError, exception);
        }
    }

    private Task WriteProblem(HttpContext context, int statusCode, Exception? exception = null)
    {
        var detail = environment.IsDevelopment() && exception is not null
            ? $"{exception.GetType().Name}: {exception.Message}"
            : null;
        return Results.Problem(
            statusCode: statusCode,
            title: ReasonPhrases.GetReasonPhrase(statusCode),
            detail: detail,
            extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier })
            .ExecuteAsync(context);
    }
}
