using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Text;
using Npgsql;
using SmartSocietynet48.Infrastructure.Notifications;

namespace SmartSocietynet48.Api.Configuration
{
    public sealed class CompatibilitySettings
    {
        private CompatibilitySettings()
        {
            AllowedOrigins = new string[0];
        }

        public string ConnectionString { get; private set; }
        public string JwtIssuer { get; private set; }
        public string JwtAudience { get; private set; }
        public string JwtSigningKey { get; private set; }
        public string AntiforgeryKey { get; private set; }
        public string[] AllowedOrigins { get; private set; }
        public string DocumentRoot { get; private set; }
        public string ContentRoot { get; private set; }
        public string UpiRecipientVpa { get; private set; }
        public bool EnableEndpoints { get; private set; }
        public bool? EnableSwagger { get; private set; }
        public SmtpSettings Smtp { get; private set; }

        public static CompatibilitySettings Load(string contentRoot)
        {
            var swaggerEnabled = App("Swagger:Enabled");
            var settings = new CompatibilitySettings
            {
                ContentRoot = contentRoot,
                ConnectionString = SecureRequired("ConnectionStrings:Society"),
                JwtIssuer = Required("Authentication:Issuer"),
                JwtAudience = Required("Authentication:Audience"),
                JwtSigningKey = SecureRequired("Authentication:SigningKey"),
                AntiforgeryKey = SecureRequired("Authentication:AntiforgeryKey"),
                DocumentRoot = Required("Documents:RootDirectory"),
                UpiRecipientVpa = App("Payments:RecipientVpa"),
                EnableEndpoints = ParseBool(
                    App("Authentication:EnableEndpoints"), false,
                    "Authentication:EnableEndpoints"),
                EnableSwagger = string.IsNullOrWhiteSpace(swaggerEnabled)
                    ? (bool?)null
                    : ParseBool(swaggerEnabled, false, "Swagger:Enabled"),
                AllowedOrigins = (App("Cors:AllowedOrigins") ?? string.Empty)
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries),
                Smtp = new SmtpSettings
                {
                    Host = App("Smtp:Host"),
                    Port = ParseInt(App("Smtp:Port"), 587),
                    EnableSsl = bool.Parse(App("Smtp:EnableSsl") ?? "true"),
                    UserName = App("Smtp:UserName"),
                    Password = SecureOptional("Smtp:Password"),
                    FromAddress = App("Smtp:FromAddress")
                }
            };
            settings.Validate();
            return settings;
        }

        private void Validate()
        {
            if (string.IsNullOrWhiteSpace(ConnectionString))
                throw new ConfigurationErrorsException(
                    "The Society database connection string is required.");
            var database = new NpgsqlConnectionStringBuilder(ConnectionString);
            if (database.IncludeErrorDetail || database.LogParameters)
                throw new ConfigurationErrorsException(
                    "PostgreSQL error detail and parameter logging must remain disabled.");
            if (!IsLocalDatabaseHost(database.Host) &&
                database.SslMode != Npgsql.SslMode.VerifyFull)
                throw new ConfigurationErrorsException(
                    "Remote PostgreSQL connections must use SSL Mode=VerifyFull.");
            if (Encoding.UTF8.GetByteCount(JwtSigningKey) < 32)
                throw new ConfigurationErrorsException(
                    "The JWT signing key must contain at least 32 UTF-8 bytes.");
            if (Encoding.UTF8.GetByteCount(AntiforgeryKey) < 32)
                throw new ConfigurationErrorsException(
                    "The antiforgery key must contain at least 32 UTF-8 bytes.");
            if (AllowedOrigins.Length == 0 || AllowedOrigins.Any(origin =>
                {
                    Uri uri;
                    return IsPlaceholder(origin) ||
                           !Uri.TryCreate(origin, UriKind.Absolute, out uri) ||
                           uri.Scheme != Uri.UriSchemeHttps ||
                           !string.IsNullOrEmpty(uri.UserInfo) ||
                           uri.AbsolutePath != "/" ||
                           !string.IsNullOrEmpty(uri.Query) ||
                           !string.IsNullOrEmpty(uri.Fragment) ||
                           !string.Equals(
                               origin, uri.GetLeftPart(UriPartial.Authority),
                               StringComparison.OrdinalIgnoreCase);
                }))
                throw new ConfigurationErrorsException(
                    "At least one valid HTTPS CORS origin is required.");
            if (!System.IO.Path.IsPathRooted(DocumentRoot) ||
                !System.IO.Directory.Exists(DocumentRoot))
                throw new ConfigurationErrorsException(
                    "A fully qualified existing document root is required.");
            var root = System.IO.Path.GetFullPath(DocumentRoot).TrimEnd(
                System.IO.Path.DirectorySeparatorChar,
                System.IO.Path.AltDirectorySeparatorChar);
            var content = System.IO.Path.GetFullPath(ContentRoot).TrimEnd(
                System.IO.Path.DirectorySeparatorChar,
                System.IO.Path.AltDirectorySeparatorChar);
            if (root.StartsWith(content + System.IO.Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(root, content, StringComparison.OrdinalIgnoreCase))
                throw new ConfigurationErrorsException(
                    "The document root must be outside the application content root.");
        }

        private static string Required(string key)
        {
            var value = App(key);
            if (string.IsNullOrWhiteSpace(value) || IsPlaceholder(value))
                throw new ConfigurationErrorsException(
                    "The secure configuration value '" + key + "' is required.");
            return value;
        }

        private static string SecureRequired(string key)
        {
            var value = Environment.GetEnvironmentVariable(
                key.Replace(":", "__"));
            if (string.IsNullOrWhiteSpace(value) || IsPlaceholder(value))
                throw new ConfigurationErrorsException(
                    "The secure configuration value '" + key +
                    "' must be supplied through the protected process environment.");
            return value;
        }

        private static string SecureOptional(string key)
        {
            var value = Environment.GetEnvironmentVariable(
                key.Replace(":", "__"));
            if (IsPlaceholder(value))
                throw new ConfigurationErrorsException(
                    "The secure configuration value '" + key +
                    "' must not contain a placeholder.");
            return value;
        }

        private static string App(string key)
        {
            return Environment.GetEnvironmentVariable(key.Replace(":", "__")) ??
                ConfigurationManager.AppSettings[key];
        }

        private static int ParseInt(string value, int fallback)
        {
            int parsed;
            return int.TryParse(value, out parsed) ? parsed : fallback;
        }

        private static bool ParseBool(string value, bool fallback, string key)
        {
            bool parsed;
            if (string.IsNullOrWhiteSpace(value))
                return fallback;
            if (bool.TryParse(value.Trim(), out parsed))
                return parsed;
            throw new ConfigurationErrorsException(
                "The configuration value '" + key + "' must be true or false.");
        }

        private static bool IsPlaceholder(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;
            var normalized = value.Trim();
            return normalized.IndexOf(
                       "SET-THROUGH", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   normalized.IndexOf(
                       "SET_THROUGH", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   normalized.IndexOf(
                       "CHANGEME", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   normalized.IndexOf(
                       "CHANGE_ME", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   normalized.IndexOf(
                       "example.invalid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (normalized.StartsWith("<", StringComparison.Ordinal) &&
                    normalized.EndsWith(">", StringComparison.Ordinal));
        }

        private static bool IsLocalDatabaseHost(string hosts)
        {
            if (string.IsNullOrWhiteSpace(hosts))
                return false;
            foreach (var host in hosts.Split(
                new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var value = host.Trim();
                if (!string.Equals(value, "localhost", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(value, "127.0.0.1", StringComparison.Ordinal) &&
                    !string.Equals(value, "::1", StringComparison.Ordinal))
                    return false;
            }
            return true;
        }
    }
}
