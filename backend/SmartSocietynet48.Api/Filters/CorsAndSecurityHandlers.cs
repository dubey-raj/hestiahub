using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SmartSocietynet48.Api.Configuration;
using SmartSocietynet48.Api.Infrastructure;
using SmartSocietynet48.Api.Serialization;
using Swashbuckle.Application;

namespace SmartSocietynet48.Api.Filters
{
    public sealed class EndpointsDisabledHandler : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(HttpsHandler.Problem(
                HttpStatusCode.ServiceUnavailable,
                "The API endpoints are disabled.", request));
        }
    }

    public sealed class HttpsHandler : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var secure = request.RequestUri.Scheme == Uri.UriSchemeHttps ||
                System.Web.HttpContext.Current != null &&
                System.Web.HttpContext.Current.Request.IsSecureConnection;
            if (!secure)
            {
                return Task.FromResult(Problem(
                    HttpStatusCode.BadRequest, "HTTPS is required.", request));
            }
            return base.SendAsync(request, cancellationToken);
        }

        public static HttpResponseMessage Problem(
            HttpStatusCode status, string title, HttpRequestMessage request)
        {
            return new HttpResponseMessage(status)
            {
                RequestMessage = request,
                Content = new StringContent(JsonConvert.SerializeObject(new
                {
                    type = "about:blank",
                    title,
                    status = (int)status,
                    traceId = request.GetHashCode().ToString("X8", CultureInfo.InvariantCulture)
                }, JsonConfiguration.Create()),
                Encoding.UTF8, "application/problem+json")
            };
        }
    }

    public sealed class CorsHandler : DelegatingHandler
    {
        private readonly string[] _origins;

        public CorsHandler(CompatibilitySettings settings)
        {
            _origins = settings == null
                ? new string[0]
                : settings.AllowedOrigins;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var origin = request.Headers.GetValuesOrDefault("Origin", null);
            var allowed = origin != null &&
                _origins.Contains(origin, StringComparer.OrdinalIgnoreCase);
            if (request.Method == HttpMethod.Options)
            {
                if (!allowed)
                    return HttpsHandler.Problem(
                        HttpStatusCode.Forbidden, "The origin is not permitted.", request);
                var preflight = new HttpResponseMessage(HttpStatusCode.NoContent)
                {
                    RequestMessage = request
                };
                AddHeaders(preflight, origin);
                return preflight;
            }
            var response = await base.SendAsync(request, cancellationToken);
            if (allowed)
                AddHeaders(response, origin);
            return response;
        }

        private static void AddHeaders(HttpResponseMessage response, string origin)
        {
            response.Headers.TryAddWithoutValidation("Access-Control-Allow-Origin", origin);
            response.Headers.TryAddWithoutValidation("Vary", "Origin");
            response.Headers.TryAddWithoutValidation(
                "Access-Control-Allow-Headers", "Authorization, Content-Type, X-CSRF-TOKEN");
            response.Headers.TryAddWithoutValidation(
                "Access-Control-Allow-Methods", "GET, POST, PUT, PATCH, DELETE, OPTIONS");
            response.Headers.TryAddWithoutValidation("Access-Control-Allow-Credentials", "true");
        }
    }

    public sealed class RateLimitHandler : DelegatingHandler
    {
        private const int MaximumWindows = 10000;
        private static readonly ConcurrentDictionary<string, Window> Windows =
            new ConcurrentDictionary<string, Window>(StringComparer.Ordinal);
        private static readonly object EvictionLock = new object();

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var address = System.Web.HttpContext.Current != null
                ? System.Web.HttpContext.Current.Request.UserHostAddress
                : "unknown";
            var auth = request.RequestUri.AbsolutePath.StartsWith(
                "/api/v1/auth", StringComparison.OrdinalIgnoreCase);
            var limit = auth ? 20 : 120;
            var key = (auth ? "auth:" : "all:") + address;
            var now = DateTimeOffset.UtcNow;
            var window = GetWindow(key, now);
            if (window == null || !window.TryAcquire(limit, now))
            {
                var response = HttpsHandler.Problem(
                    (HttpStatusCode)429, "Too many requests.", request);
                response.Headers.RetryAfter =
                    new System.Net.Http.Headers.RetryConditionHeaderValue(
                        TimeSpan.FromMinutes(1));
                return Task.FromResult(response);
            }
            return base.SendAsync(request, cancellationToken);
        }

        private static Window GetWindow(string key, DateTimeOffset now)
        {
            Window window;
            if (Windows.TryGetValue(key, out window))
                return window;
            lock (EvictionLock)
            {
                if (Windows.TryGetValue(key, out window))
                    return window;
                foreach (var item in Windows)
                {
                    if (item.Value.IsStale(now))
                        Windows.TryRemove(item.Key, out window);
                }
                if (Windows.Count >= MaximumWindows)
                {
                    var oldest = Windows.OrderBy(item => item.Value.LastSeen)
                        .FirstOrDefault();
                    if (!string.IsNullOrEmpty(oldest.Key))
                        Windows.TryRemove(oldest.Key, out window);
                }
                return Windows.GetOrAdd(key, _ => new Window(now));
            }
        }

        private sealed class Window
        {
            private readonly object _sync = new object();
            private DateTimeOffset _started;
            private int _count;

            public Window()
                : this(DateTimeOffset.UtcNow)
            {
            }

            public Window(DateTimeOffset now)
            {
                _started = now;
                LastSeen = now;
            }

            public DateTimeOffset LastSeen { get; private set; }

            public bool TryAcquire(int limit, DateTimeOffset now)
            {
                lock (_sync)
                {
                    LastSeen = now;
                    if (_started == default(DateTimeOffset) ||
                        now - _started >= TimeSpan.FromMinutes(1))
                    {
                        _started = now;
                        _count = 0;
                    }
                    _count++;
                    return _count <= limit;
                }
            }

            public bool IsStale(DateTimeOffset now)
            {
                lock (_sync)
                    return now - LastSeen >= TimeSpan.FromMinutes(2);
            }
        }
    }

    public sealed class AuditCompletionHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            var services = RequestServices.From(request);
            if (services.Database.HasPendingWrites &&
                (int)response.StatusCode < 500)
                await services.Database.FlushAuditAsync(cancellationToken);
            response.Headers.TryAddWithoutValidation("Cache-Control", "no-store");
            response.Headers.TryAddWithoutValidation("X-Content-Type-Options", "nosniff");
            var swaggerUi = request.GetRouteData()?.Route?.Handler is SwaggerUiHandler &&
                string.Equals(response.Content?.Headers.ContentType?.MediaType,
                    "text/html", StringComparison.OrdinalIgnoreCase);
            response.Headers.TryAddWithoutValidation(
                "Content-Security-Policy", swaggerUi
                    ? "default-src 'none'; script-src 'self' 'unsafe-inline'; " +
                      "style-src 'self' 'unsafe-inline'; img-src 'self' data:; " +
                      "font-src 'self' data:; connect-src 'self'; " +
                      "base-uri 'none'; form-action 'self'; frame-ancestors 'none'"
                    : "default-src 'none'; frame-ancestors 'none'");
            return response;
        }
    }

    public sealed class AntiforgeryService
    {
        public const string HeaderName = "X-CSRF-TOKEN";
        private const string CookieName = "smart-society-antiforgery";
        private readonly byte[] _key;

        public AntiforgeryService(string key)
        {
            _key = Encoding.UTF8.GetBytes(
                key ?? throw new ArgumentNullException(nameof(key)));
        }

        public AntiforgeryTokens Create(System.Web.HttpContextBase context)
        {
            var cookie = Convert.ToBase64String(Random(32));
            var request = Sign(cookie);
            var header = new System.Web.HttpCookie(
                CookieName, cookie)
            {
                HttpOnly = true,
                Secure = true,
                SameSite = System.Web.SameSiteMode.Strict,
                Path = "/api/v1/auth"
            };
            context.Response.Cookies.Add(header);
            return new AntiforgeryTokens(request);
        }

        public bool Validate(System.Web.HttpRequestBase request)
        {
            var cookie = request.Cookies[CookieName];
            var supplied = request.Headers[HeaderName];
            if (cookie == null || string.IsNullOrWhiteSpace(supplied))
                return false;
            var expected = Sign(cookie.Value);
            return FixedTimeEquals(
                Encoding.UTF8.GetBytes(expected),
                Encoding.UTF8.GetBytes(supplied));
        }

        private string Sign(string value)
        {
            using (var hmac = new HMACSHA256(_key))
                return Convert.ToBase64String(hmac.ComputeHash(
                    Encoding.UTF8.GetBytes(value)));
        }

        private static byte[] Random(int length)
        {
            var bytes = new byte[length];
            using (var generator = RandomNumberGenerator.Create())
                generator.GetBytes(bytes);
            return bytes;
        }

        private static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            uint difference = (uint)(left.Length ^ right.Length);
            for (var index = 0; index < left.Length && index < right.Length; index++)
                difference |= (uint)(left[index] ^ right[index]);
            return difference == 0;
        }
    }

    public sealed class AntiforgeryTokens
    {
        public AntiforgeryTokens(string requestToken)
        {
            RequestToken = requestToken;
        }

        public string RequestToken { get; private set; }
    }

    internal static class HeaderExtensions
    {
        public static string GetValuesOrDefault(
            this System.Net.Http.Headers.HttpHeaders headers,
            string name, string defaultValue)
        {
            System.Collections.Generic.IEnumerable<string> values;
            if (!headers.TryGetValues(name, out values))
                return defaultValue;
            return string.Join(",", values);
        }
    }
}
