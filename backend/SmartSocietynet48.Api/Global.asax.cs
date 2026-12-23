using System;
using System.IO;
using System.Threading;
using System.Web;
using System.Web.Http;
using SmartSocietynet48.Api.Configuration;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Api
{
    public sealed class WebApiApplication : HttpApplication
    {
        public static CompatibilitySettings Settings { get; private set; }

        protected void Application_Start()
        {
            Settings = CompatibilitySettings.Load(Server.MapPath("~"));
            GlobalConfiguration.Configure(WebApiConfig.Register);
            if (Settings.EnableEndpoints)
            {
                using (var database = new DatabaseScope(Settings.ConnectionString))
                {
                    new SchemaCompatibilityCheck().ValidateAsync(
                        database, CancellationToken.None).GetAwaiter().GetResult();
                }
            }
        }

        protected void Application_BeginRequest(object sender, EventArgs eventArgs)
        {
            var request = HttpContext.Current.Request;
            if (request.HttpMethod != "GET" && request.HttpMethod != "HEAD")
                return;
            if (request.Path.StartsWith("/api", StringComparison.OrdinalIgnoreCase))
                return;
            var path = request.Path.Trim('/');
            if (path.IndexOf('.') >= 0)
                return;
            var index = Server.MapPath("~/index.html");
            if (File.Exists(index) &&
                (request.Headers["Accept"] ?? string.Empty)
                    .IndexOf("text/html", StringComparison.OrdinalIgnoreCase) >= 0)
                HttpContext.Current.RewritePath("/index.html");
        }
    }
}
