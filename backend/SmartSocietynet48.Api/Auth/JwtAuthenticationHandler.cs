using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.IdentityModel.Tokens;
using SmartSocietynet48.Api.Configuration;
using SmartSocietynet48.Api.Infrastructure;

namespace SmartSocietynet48.Api.Auth
{
    public sealed class JwtAuthenticationHandler : DelegatingHandler
    {
        private readonly CompatibilitySettings _settings;
        private readonly JwtSecurityTokenHandler _tokens =
            new JwtSecurityTokenHandler();
        private readonly TokenValidationParameters _validation;

        public JwtAuthenticationHandler(CompatibilitySettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _tokens.MapInboundClaims = false;
            _validation = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = settings.JwtIssuer,
                ValidateAudience = true,
                ValidAudience = settings.JwtAudience,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(settings.JwtSigningKey)),
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = JwtRegisteredClaimNames.Sub
            };
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Headers.Authorization != null &&
                string.Equals(
                    request.Headers.Authorization.Scheme, "Bearer",
                    StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(
                    request.Headers.Authorization.Parameter))
            {
                try
                {
                    ClaimsPrincipal principal;
                    await Task.Yield();
                    principal = _tokens.ValidateToken(
                        request.Headers.Authorization.Parameter,
                        _validation, out var validated);
                    var sessionValue = principal.FindFirst("sid")?.Value;
                    var userId = principal.FindFirst(
                        JwtRegisteredClaimNames.Sub)?.Value;
                    Guid sessionId;
                    if (Guid.TryParse(sessionValue, out sessionId) &&
                        !string.IsNullOrWhiteSpace(userId))
                    {
                        var services = RequestServices.From(request);
                        var active = await services.Sessions.IsActiveAsync(
                            sessionId, userId, DateTimeOffset.UtcNow,
                            cancellationToken);
                        var account = await services.Identity.FindByIdAsync(
                            userId, cancellationToken);
                        if (active && account != null && !account.IsLockedOut)
                        {
                            System.Threading.Thread.CurrentPrincipal = principal;
                            request.GetRequestContext().Principal = principal;
                            if (System.Web.HttpContext.Current != null)
                                System.Web.HttpContext.Current.User = principal;
                        }
                    }
                }
                catch (SecurityTokenException)
                {
                    Thread.CurrentPrincipal = null;
                }
                catch (ArgumentException)
                {
                    Thread.CurrentPrincipal = null;
                }
            }
            var message = await base.SendAsync(request, cancellationToken);
            Thread.CurrentPrincipal = null;
            if (System.Web.HttpContext.Current != null)
                System.Web.HttpContext.Current.User = null;
            return message;
        }
    }
}
