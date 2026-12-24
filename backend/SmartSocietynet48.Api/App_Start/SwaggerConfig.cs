using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Http;
using System.Web.Http.Description;
using SmartSocietynet48.Api.Configuration;
using SmartSocietynet48.Api.Controllers;
using Swashbuckle.Application;
using Swashbuckle.Swagger;

namespace SmartSocietynet48.Api
{
    public static class SwaggerConfig
    {
        public static bool IsEnabled(CompatibilitySettings settings) =>
            settings.EnableSwagger ?? string.Equals(
                Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
                "Development", StringComparison.OrdinalIgnoreCase);

        public static void Register(HttpConfiguration config)
        {
            config.EnableSwagger(options =>
            {
                options.SingleApiVersion("v1", "Smart Society API");
                options.ApiKey("Bearer")
                    .Description("Enter Bearer followed by the access token obtained from login.")
                    .Name("Authorization")
                    .In("header");
                options.OperationFilter<SwaggerOperationFilter>();
            }).EnableSwaggerUi(options => options.DisableValidator());
        }
    }

    public sealed class SwaggerOperationFilter : IOperationFilter
    {
        public void Apply(Operation operation, SchemaRegistry schemaRegistry, ApiDescription apiDescription)
        {
            var action = apiDescription.ActionDescriptor;
            var controller = action.ControllerDescriptor;
            var isAnonymous = action.GetCustomAttributes<AllowAnonymousAttribute>().Any() ||
                              controller.GetCustomAttributes<AllowAnonymousAttribute>().Any();
            var isAuthorized = action.GetCustomAttributes<AuthorizeAttribute>().Any() ||
                               controller.GetCustomAttributes<AuthorizeAttribute>().Any();
            if (isAuthorized && !isAnonymous)
            {
                operation.security = new List<IDictionary<string, IEnumerable<string>>>
                {
                    new Dictionary<string, IEnumerable<string>> { { "Bearer", new string[0] } }
                };
            }

            if (controller.ControllerType == typeof(AuthController) &&
                (action.ActionName == "Login" || action.ActionName == "Refresh" ||
                 action.ActionName == "Logout"))
            {
                if (operation.parameters == null)
                    operation.parameters = new List<Parameter>();
                operation.parameters.Add(new Parameter
                {
                    name = "X-CSRF-TOKEN",
                    @in = "header",
                    required = true,
                    type = "string",
                    description = "Request token from GET /api/v1/auth/antiforgery, using the same browser session."
                });
            }
        }
    }
}
