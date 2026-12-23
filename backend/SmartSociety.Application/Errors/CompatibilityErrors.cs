namespace SmartSociety.Application.Errors;

public enum CompatibilityErrorCode
{
    InvalidRequest,
    AuthenticationRequired,
    AccessDenied,
    ResourceNotFound,
    Conflict,
    RateLimitExceeded,
    InternalFailure
}

public sealed record CompatibilityProblemDetails(
    CompatibilityErrorCode Code,
    int Status,
    string Title,
    string? Detail,
    string? Instance,
    string? TraceId = null);

public static class CompatibilityErrorMapping
{
    public static CompatibilityProblemDetails InvalidRequest(
        string instance, string traceId) =>
        new(CompatibilityErrorCode.InvalidRequest, 400, "Invalid request.", null, instance, traceId);

    public static CompatibilityProblemDetails AuthenticationRequired(
        string instance, string traceId) =>
        new(CompatibilityErrorCode.AuthenticationRequired, 401, "Authentication is required.", null, instance, traceId);

    public static CompatibilityProblemDetails AccessDenied(
        string instance, string traceId) =>
        new(CompatibilityErrorCode.AccessDenied, 403, "Access denied.", null, instance, traceId);

    public static CompatibilityProblemDetails NotFound(
        string instance, string traceId) =>
        new(CompatibilityErrorCode.ResourceNotFound, 404, "Resource not found.", null, instance, traceId);

    public static CompatibilityProblemDetails Conflict(
        string instance, string traceId) =>
        new(CompatibilityErrorCode.Conflict, 409, "The request conflicts with existing state.", null, instance, traceId);

    public static CompatibilityProblemDetails RateLimited(
        string instance, string traceId) =>
        new(CompatibilityErrorCode.RateLimitExceeded, 429, "Too many requests.", null, instance, traceId);

    public static CompatibilityProblemDetails InternalFailure(
        string instance, string traceId) =>
        new(CompatibilityErrorCode.InternalFailure, 500, "An unexpected error occurred.", null, instance, traceId);
}
