using System;
using System.IO;
using System.Web;
using System.Web.Http;
using SmartSocietynet48.Api.Configuration;
using SmartSocietynet48.Api.Logging;

namespace SmartSocietynet48.Api
{
    public class WebApiApplication : HttpApplication
    {
        public static CompatibilitySettings Settings { get; private set; }

        protected void Application_Start()
        {
            try
            {
                Settings = CompatibilitySettings.Load(Server.MapPath("~"));
                GlobalConfiguration.Configure(WebApiConfig.Register);
            }
            catch (Exception exception)
            {
                ServerExceptionLog.WriteApplication(
                    exception, null, "ApplicationStart");
                throw;
            }
        }

        protected void Application_Error(object sender, EventArgs eventArgs)
        {
            var exception = Server.GetLastError();
            if (exception != null)
                ServerExceptionLog.WriteApplication(
                    exception, null, "HttpApplicationError");
        }

        protected void Application_BeginRequest(object sender, EventArgs eventArgs)
        {
            var request = HttpContext.Current.Request;
            if (request.HttpMethod != "GET" && request.HttpMethod != "HEAD")
                return;
            var appPath = request.AppRelativeCurrentExecutionFilePath;
            if (Settings.EnableEndpoints && SwaggerConfig.IsEnabled(Settings) &&
                (string.Equals(appPath, "~/swagger", StringComparison.OrdinalIgnoreCase) ||
                 appPath.StartsWith("~/swagger/", StringComparison.OrdinalIgnoreCase)))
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
