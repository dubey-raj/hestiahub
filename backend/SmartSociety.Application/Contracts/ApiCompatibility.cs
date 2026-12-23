namespace SmartSociety.Application.Contracts;

public enum ApiCompatibilityInput
{
    Query,
    Route,
    Json,
    Multipart,
    Cookie
}

public enum ApiCompatibilityOutput
{
    Json,
    File,
    ProblemDetails,
    Status,
    Header
}

public enum ApiCompatibilitySecurity
{
    Authentication,
    Antiforgery,
    Authorization,
    Cors,
    RateLimit,
    Audit
}

public sealed record ApiCompatibilityContract(
    string BasePath,
    IReadOnlyList<ApiCompatibilityInput> Inputs,
    IReadOnlyList<ApiCompatibilityOutput> Outputs,
    IReadOnlyList<ApiCompatibilitySecurity> Security);

public static class ApiCompatibility
{
    public const string ContractVersion = "v1";
    public const string BasePath = "/api/v1";

    public static ApiCompatibilityContract Current { get; } = new(
        BasePath,
        new[]
        {
            ApiCompatibilityInput.Query,
            ApiCompatibilityInput.Route,
            ApiCompatibilityInput.Json,
            ApiCompatibilityInput.Multipart,
            ApiCompatibilityInput.Cookie
        },
        new[]
        {
            ApiCompatibilityOutput.Json,
            ApiCompatibilityOutput.File,
            ApiCompatibilityOutput.ProblemDetails,
            ApiCompatibilityOutput.Status,
            ApiCompatibilityOutput.Header
        },
        new[]
        {
            ApiCompatibilitySecurity.Authentication,
            ApiCompatibilitySecurity.Antiforgery,
            ApiCompatibilitySecurity.Authorization,
            ApiCompatibilitySecurity.Cors,
            ApiCompatibilitySecurity.RateLimit,
            ApiCompatibilitySecurity.Audit
        });
}
