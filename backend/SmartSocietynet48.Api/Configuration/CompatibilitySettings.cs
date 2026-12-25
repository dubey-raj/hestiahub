using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Text;
using Microsoft.Data.SqlClient;
using SmartSociety.Application.Infrastructure;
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
                DocumentRoot = ResolveDocumentRoot(
                    Required("Documents:RootDirectory"), contentRoot),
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
            var database = new SqlConnectionStringBuilder(ConnectionString);
            if (database.IntegratedSecurity ||
                string.IsNullOrWhiteSpace(database.UserID) ||
                string.IsNullOrWhiteSpace(database.Password) ||
                string.IsNullOrWhiteSpace(database.InitialCatalog) ||
                string.IsNullOrWhiteSpace(database.DataSource))
                throw new ConfigurationErrorsException(
                    "A SQL Server database and SQL login credentials are required.");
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
            var root = System.IO.Path.GetFullPath(DocumentRoot).TrimEnd(
                System.IO.Path.DirectorySeparatorChar,
                System.IO.Path.AltDirectorySeparatorChar);
            var content = System.IO.Path.GetFullPath(ContentRoot).TrimEnd(
                System.IO.Path.DirectorySeparatorChar,
                System.IO.Path.AltDirectorySeparatorChar);
            var allowedRelativeRoot = System.IO.Path.GetFullPath(
                System.IO.Path.Combine(content, "uploaded-docs"));
            if (string.Equals(root, content, StringComparison.OrdinalIgnoreCase) ||
                (root.StartsWith(content + System.IO.Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(root, allowedRelativeRoot, StringComparison.OrdinalIgnoreCase)))
                throw new ConfigurationErrorsException(
                    "A document root inside the application must be the uploaded-docs folder.");
        }

        private static string ResolveDocumentRoot(string configuredRoot, string contentRoot)
        {
            var root = System.IO.Path.IsPathRooted(configuredRoot)
                ? System.IO.Path.GetFullPath(configuredRoot)
                : System.IO.Path.GetFullPath(
                    System.IO.Path.Combine(contentRoot, configuredRoot));
            var expectedRelativeRoot = System.IO.Path.GetFullPath(
                System.IO.Path.Combine(contentRoot, "uploaded-docs"));
            if (!System.IO.Path.IsPathRooted(configuredRoot) &&
                !string.Equals(root, expectedRelativeRoot,
                    StringComparison.OrdinalIgnoreCase))
                throw new ConfigurationErrorsException(
                    "A relative document root must be uploaded-docs.");
            if (!System.IO.Directory.Exists(root))
            {
                try
                {
                    System.IO.Directory.CreateDirectory(root);
                }
                catch (System.Exception exception)
                {
                    throw new ConfigurationErrorsException(
                        "The configured document root cannot be created.", exception);
                }
            }
            return root;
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
            var value = App(key);
            if (string.IsNullOrWhiteSpace(value) || IsPlaceholder(value))
                throw new ConfigurationErrorsException(
                    "The secure configuration value '" + key +
                    "' must be supplied through the protected process environment or production Web.config.");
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
            var environmentKey = key.Replace(":", "__");
            return Environment.GetEnvironmentVariable(environmentKey) ??
                ConfigurationManager.AppSettings[environmentKey] ??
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

    }
}
