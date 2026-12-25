using System;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Web;
using Microsoft.Data.SqlClient;
using SmartSocietynet48.Api.Auditing;

namespace SmartSocietynet48.Api.Logging
{
    public static class ServerExceptionLog
    {
        public static void Write(
            Exception exception, HttpRequestMessage request, string category)
        {
            var detailed = IsEnabled("Diagnostics:DetailedErrors");
            var traceId = request == null ? null : RequestAudit.TraceId(request);
            Write(exception, traceId, category, detailed);
        }

        public static void WriteApplication(
            Exception exception, string traceId, string category)
        {
            Write(exception, traceId, category, IsEnabled("Diagnostics:DetailedErrors"));
        }

        private static void Write(
            Exception exception, string traceId, string category, bool detailed)
        {
            if (exception == null)
                return;

            var builder = new StringBuilder();
            builder.AppendFormat(
                "UTC={0:O}; category={1}; trace={2}; type={3};",
                DateTimeOffset.UtcNow,
                SafeValue(category),
                SafeValue(traceId),
                exception.GetType().FullName);

            var sql = FindSqlException(exception);
            if (sql != null)
                builder.AppendFormat(
                    " sqlNumber={0}; sqlState={1}; sqlClass={2}; procedure={3}; line={4};",
                    sql.Number, sql.State, sql.Class, SafeValue(sql.Procedure), sql.LineNumber);

            if (detailed)
            {
                builder.Append(" exception=");
                builder.Append(exception);
            }
            else
            {
                builder.Append(" enable Diagnostics:DetailedErrors to include exception details.");
            }

            var line = builder.ToString();
            Trace.TraceError(line);

            if (!detailed)
                return;

            try
            {
                var root = HttpContext.Current == null
                    ? AppDomain.CurrentDomain.BaseDirectory
                    : HttpContext.Current.Server.MapPath("~/App_Data");
                var directory = Path.Combine(root, "HestiaHubLogs");
                Directory.CreateDirectory(directory);
                var path = Path.Combine(
                    directory, "server-errors-" + DateTime.UtcNow.ToString("yyyyMMdd") + ".log");
                File.AppendAllText(
                    path, line + Environment.NewLine + Environment.NewLine,
                    Encoding.UTF8);
            }
            catch (Exception loggingException)
            {
                Trace.TraceError(
                    "HestiaHub exception file logging failed; type={0}; message={1}.",
                    loggingException.GetType().FullName,
                    loggingException.Message);
            }
        }

        private static bool IsEnabled(string key)
        {
            var value = Environment.GetEnvironmentVariable(key.Replace(":", "__")) ??
                ConfigurationManager.AppSettings[key.Replace(":", "__")] ??
                ConfigurationManager.AppSettings[key];
            bool enabled;
            return bool.TryParse(value, out enabled) && enabled;
        }

        private static SqlException FindSqlException(Exception exception)
        {
            for (var current = exception; current != null; current = current.InnerException)
            {
                var sql = current as SqlException;
                if (sql != null)
                    return sql;
            }
            return null;
        }

        private static string SafeValue(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? "-"
                : value.Replace("\r", string.Empty).Replace("\n", string.Empty);
        }
    }
}
