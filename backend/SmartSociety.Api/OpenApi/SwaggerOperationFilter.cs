using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using SmartSociety.Api.Auth;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SmartSociety.Api.OpenApi;

public sealed class SwaggerOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        if (!metadata.OfType<IAuthorizeData>().Any() || metadata.OfType<IAllowAnonymous>().Any())
        {
            operation.Security = [];
        }

        var audit = metadata.OfType<AccessAuditMetadata>().LastOrDefault();
        if (audit?.ResourceType == "Session" && audit.Action is "Login" or "Refresh" or "Logout")
        {
            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = "X-CSRF-TOKEN",
                In = ParameterLocation.Header,
                Required = true,
                Description = "Request token from GET /api/v1/auth/antiforgery, using the same browser session.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String }
            });
        }
    }
}
