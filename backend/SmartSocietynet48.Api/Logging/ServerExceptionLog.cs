using System;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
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
                builder.Append(RedactCredentials(exception.ToString()));
            }
            else
            {
                builder.Append(" enable Diagnostics:DetailedErrors to include exception details.");
            }

            var traceLine = builder.ToString();
            Trace.TraceError(traceLine);

            try
            {
                var directory = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory, "App_Data", "HestiaHubLogs");
                Directory.CreateDirectory(directory);
                var path = Path.Combine(
                    directory, "server-errors-" + DateTime.UtcNow.ToString("yyyyMMdd") + ".log");
                var fileLine = detailed
                    ? traceLine
                    : traceLine + " exception=" +
                      RedactCredentials(exception.ToString());
                lock (FileLock)
                {
                    File.AppendAllText(
                        path, fileLine + Environment.NewLine + Environment.NewLine,
                        Encoding.UTF8);
                    DeleteExpiredLogs(directory);
                }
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

        private static void DeleteExpiredLogs(string directory)
        {
            var cutoff = DateTime.UtcNow.AddDays(-30);
            foreach (var file in Directory.GetFiles(
                directory, "server-errors-*.log", SearchOption.TopDirectoryOnly))
                if (File.GetLastWriteTimeUtc(file) < cutoff)
                    File.Delete(file);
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

        private static string RedactCredentials(string value)
        {
            if (string.IsNullOrEmpty(value))
                return value;
            return Regex.Replace(
                value,
                "(?i)(password|temporaryPassword|passwordHash)" +
                "(\\s*[\"']?\\s*[:=]\\s*[\"']?)[^\\s,;&}]+",
                "$1$2[REDACTED]");
        }

        private static readonly object FileLock = new object();
    }
}
