using System;
using System.Web.Http;
using SmartSocietynet48.Api.Filters;
using SmartSocietynet48.Api.Serialization;
using SmartSocietynet48.Api.Auth;
using SmartSocietynet48.Api.Configuration;

namespace SmartSocietynet48.Api
{
    public static class WebApiConfig
    {
        public static void Register(HttpConfiguration config)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));
            config.Formatters.Remove(config.Formatters.XmlFormatter);
            JsonConfiguration.Configure(config.Formatters.JsonFormatter);
            config.IncludeErrorDetailPolicy = IncludeErrorDetailPolicy.Never;
            config.Filters.Add(new SafeExceptionFilter());

            var settings = WebApiApplication.Settings;
            if (!settings.EnableEndpoints)
            {
                config.MessageHandlers.Add(new EndpointsDisabledHandler());
                return;
            }
            config.MapHttpAttributeRoutes();
            if (SwaggerConfig.IsEnabled(settings))
                SwaggerConfig.Register(config);
            config.MessageHandlers.Add(new RequestScopeHandler(settings));
            config.MessageHandlers.Add(new HttpsHandler());
            config.MessageHandlers.Add(new CorsHandler(settings));
            config.MessageHandlers.Add(new RateLimitHandler());
            config.MessageHandlers.Add(new JwtAuthenticationHandler(settings));
            config.MessageHandlers.Add(new AuditCompletionHandler());
            config.MessageHandlers.Add(new PrivacySafeTraceHandler());
        }
    }
}
