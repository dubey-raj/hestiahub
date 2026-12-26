using System.Text.Json;
using System.Text.RegularExpressions;

namespace SmartSociety.Api.Logging;

public sealed class PrivacySafeLoggerProvider(bool includeDetails = false) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new PrivacySafeLogger(categoryName, includeDetails);

    public void Dispose()
    {
    }

    private sealed class PrivacySafeLogger(string categoryName, bool includeDetails) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            string? traceId = null;
            int? statusCode = null;
            if (state is IEnumerable<KeyValuePair<string, object?>> properties)
            {
                foreach (var property in properties)
                {
                    if (property.Key == "TraceId" && property.Value is string value &&
                        value.Length is > 0 and <= 128 &&
                        value.All(character => char.IsAsciiLetterOrDigit(character) ||
                            character is '-' or '_' or ':' or '.'))
                    {
                        traceId = value;
                    }
                    else if (property.Key == "StatusCode" && property.Value is int status &&
                             status is >= 100 and <= 599)
                    {
                        statusCode = status;
                    }
                }
            }

            var category = categoryName.Length <= 200 &&
                categoryName.All(character => char.IsAsciiLetterOrDigit(character) ||
                    character is '.' or '_' or '+' or '`' or '[' or ']' or ',')
                ? categoryName : "Other";
            var eventName = eventId.Name is { Length: > 0 and <= 200 } name &&
                name.All(character => char.IsAsciiLetterOrDigit(character) ||
                    character is '.' or '_' or '-')
                ? name : null;
            var message = includeDetails
                ? RedactCredentials(formatter(state, exception))
                : null;
            var exceptionDetail = includeDetails
                ? RedactCredentials(exception?.ToString())
                : null;
            var entry = new
            {
                timestamp = DateTimeOffset.UtcNow,
                level = logLevel.ToString(),
                category,
                eventId = eventId.Id,
                eventName,
                message = message is null ? null : message.Length <= 4000
                    ? message.Replace("\r", " ").Replace("\n", " ")
                    : message[..4000].Replace("\r", " ").Replace("\n", " "),
                exceptionType = exception?.GetType().FullName,
                exceptionDetail = exceptionDetail is { Length: > 0 }
                    ? exceptionDetail.Length <= 16000
                        ? exceptionDetail
                        : exceptionDetail[..16000]
                    : null,
                traceId,
                statusCode
            };
            Console.Error.WriteLine(JsonSerializer.Serialize(entry));
        }

        private static string? RedactCredentials(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return value;
            return Regex.Replace(
                value,
                @"(?i)(password|temporaryPassword|passwordHash)(\s*[""']?\s*[:=]\s*[""']?)[^\s,;&}]+",
                "$1$2[REDACTED]");
        }
    }
}
