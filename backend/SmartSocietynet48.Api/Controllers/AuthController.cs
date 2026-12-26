using System;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Http;
using Microsoft.IdentityModel.Tokens;
using Newtonsoft.Json;
using SmartSociety.Application.Identity;
using SmartSociety.Domain.Auditing;
using SmartSocietynet48.Api.Auth;
using SmartSocietynet48.Api.Auditing;
using SmartSocietynet48.Api.Filters;

namespace SmartSocietynet48.Api.Controllers
{
    [RoutePrefix("api/v1/auth")]
    public sealed class AuthController : CompatibilityController
    {
        private const string RefreshCookie = "smart-society-refresh";
        private static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(15);
        private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);

        [HttpGet]
        [Route("antiforgery")]
        public HttpResponseMessage Antiforgery()
        {
            var service = new AntiforgeryService(
                Services.Settings.AntiforgeryKey);
            var token = service.Create(
                new HttpContextWrapper(HttpContext.Current));
            var response = Request.CreateResponse(
                HttpStatusCode.OK, token);
            response.Headers.CacheControl =
                new CacheControlHeaderValue { NoStore = true };
            return response;
        }

        [HttpPost]
        [Route("login")]
        public async Task<HttpResponseMessage> Login(
            LoginRequest request, CancellationToken cancellationToken)
        {
            var antiforgery = new AntiforgeryService(
                Services.Settings.AntiforgeryKey);
            if (!antiforgery.Validate(
                    new HttpRequestWrapper(HttpContext.Current.Request)))
            {
                RequestAudit.Stage(
                    Request, "Login", "Session", AuditOutcome.Denied);
                return Invalid("Invalid antiforgery token.");
            }
            if (request == null ||
                string.IsNullOrWhiteSpace(request.Username) ||
                string.IsNullOrEmpty(request.Password))
            {
                return Invalid("Username and password are required.");
            }
            var account = await Services.Identity.GetPasswordRecordAsync(
                request.Username.Trim(), cancellationToken);
            var locked = account != null && account.LockoutEnabled &&
                    account.LockoutEnd.HasValue &&
                    account.LockoutEnd.Value > DateTimeOffset.UtcNow;
            var passwordValid = !locked && account != null &&
                !string.IsNullOrWhiteSpace(account.PasswordHash) &&
                await Services.Identity.VerifyPasswordAsync(
                    account.Id, account.PasswordHash, request.Password,
                    cancellationToken);
            if (!passwordValid)
            {
                if (account != null && !locked)
                    await Services.Identity.RecordFailedPasswordAsync(
                        account.Id, DateTimeOffset.UtcNow, cancellationToken);
                RequestAudit.Stage(
                    Request, "Login", "Session", AuditOutcome.Denied);
                return new HttpResponseMessage(HttpStatusCode.Unauthorized)
                {
                    RequestMessage = Request
                };
            }
            var credentialState = await Services.Identity.FindAsync(
                account.Id, cancellationToken);
            if (credentialState != null && credentialState.MustChangePassword)
            {
                RequestAudit.StageForActor(
                    Request, account.Id, "Login", "Session",
                    AuditOutcome.Succeeded, null, null);
                return Request.CreateResponse(HttpStatusCode.OK, new
                {
                    passwordChangeRequired = true,
                    username = request.Username.Trim()
                });
            }
            var rawToken = CreateRefreshToken();
            var now = DateTimeOffset.UtcNow;
            RefreshSessionRecord session;
            await Services.Database.BeginAsync(cancellationToken);
            try
            {
                await Services.Identity.ResetFailedPasswordCountAsync(
                    account.Id, cancellationToken);
                session = await Services.Sessions.CreateAsync(
                    new RefreshSessionCreation(
                        account.Id, HashToken(rawToken), now.Add(RefreshLifetime)),
                    cancellationToken);
                RequestAudit.StageForActor(
                    Request, account.Id, "Login", "Session",
                    AuditOutcome.Succeeded, null, session.Id);
                await Services.Database.CommitAsync(cancellationToken);
            }
            catch
            {
                await Services.Database.RollbackAsync(CancellationToken.None);
                throw;
            }
            SetRefreshCookie(rawToken, session.ExpiresAt);
            return await AccessResponseAsync(
                account.Id, session.Id, now, cancellationToken);
        }

        [HttpPost]
        [Route("refresh")]
        public async Task<HttpResponseMessage> Refresh(
            CancellationToken cancellationToken)
        {
            try
            {
                var antiforgery = new AntiforgeryService(
                Services.Settings.AntiforgeryKey);
                if (!antiforgery.Validate(
                        new HttpRequestWrapper(HttpContext.Current.Request)))
                {
                    RequestAudit.Stage(
                        Request, "Refresh", "Session", AuditOutcome.Denied);
                    return Invalid("Invalid antiforgery token.");
                }
                var rawToken = HttpContext.Current.Request.Cookies[RefreshCookie]?.Value;
                if (string.IsNullOrWhiteSpace(rawToken))
                    return UnauthorizedSession("Refresh");
                var now = DateTimeOffset.UtcNow;
                var existing = await Services.Sessions.FindByTokenHashAsync(
                    HashToken(rawToken), now, cancellationToken);
                if (existing == null)
                    return UnauthorizedSession("Refresh");
                var account = await Services.Identity.FindByIdAsync(
                    existing.UserId, cancellationToken);
                if (account == null || account.IsLockedOut)
                    return UnauthorizedSession("Refresh");
                var replacement = CreateRefreshToken();
                var replacementExpiry = now.Add(RefreshLifetime);
                RefreshSessionRecord rotated;
                await Services.Database.BeginAsync(cancellationToken);
                rotated = await Services.Sessions.RotateAsync(
                    new RefreshSessionRotation(
                        existing.Id, HashToken(rawToken), HashToken(replacement),
                        replacementExpiry),
                    cancellationToken);
                RequestAudit.StageForActor(
                    Request, existing.UserId, "Refresh", "Session",
                    rotated == null ? AuditOutcome.Denied : AuditOutcome.Succeeded,
                    null, existing.Id);
                await Services.Database.CommitAsync(cancellationToken);
                if (rotated == null)
                    return new HttpResponseMessage(HttpStatusCode.Unauthorized)
                    {
                        RequestMessage = Request
                    };
                SetRefreshCookie(replacement, replacementExpiry);
                return await AccessResponseAsync(
                    existing.UserId, existing.Id, now, cancellationToken);
            }
            catch
            {
                await Services.Database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        [HttpPost]
        [Route("logout")]
        public async Task<HttpResponseMessage> Logout(
            CancellationToken cancellationToken)
        {
            var antiforgery = new AntiforgeryService(
                Services.Settings.AntiforgeryKey);
            if (!antiforgery.Validate(
                    new HttpRequestWrapper(HttpContext.Current.Request)))
                return Invalid("Invalid antiforgery token.");
            var rawToken = HttpContext.Current.Request.Cookies[RefreshCookie]?.Value;
            if (string.IsNullOrWhiteSpace(rawToken))
                return UnauthorizedSession("Logout");
            var session = await Services.Sessions.FindByTokenHashAsync(
                HashToken(rawToken), DateTimeOffset.MinValue, cancellationToken);
            if (session == null)
                return UnauthorizedSession("Logout");
            if (Request.Headers.Authorization != null &&
                (!string.Equals(ActorOrDefault, session.UserId, StringComparison.Ordinal) ||
                 !SessionMatchesBearer(session.Id)))
                return UnauthorizedSession("Logout");
            bool revoked;
            await Services.Database.BeginAsync(cancellationToken);
            try
            {
                revoked = await Services.Sessions.RevokeAsync(
                    session.UserId, session.TokenHash, DateTimeOffset.UtcNow,
                    cancellationToken);
                RequestAudit.StageForActor(
                    Request, session.UserId, "Logout", "Session",
                    revoked ? AuditOutcome.Succeeded : AuditOutcome.Denied,
                    null, session.Id);
                await Services.Database.CommitAsync(cancellationToken);
            }
            catch
            {
                await Services.Database.RollbackAsync(CancellationToken.None);
                throw;
            }
            if (!revoked)
                return new HttpResponseMessage(HttpStatusCode.Unauthorized)
                {
                    RequestMessage = Request
                };
            var response = new HttpResponseMessage(HttpStatusCode.NoContent)
            {
                RequestMessage = Request
            };
            var expired = new HttpCookie(RefreshCookie, string.Empty)
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/api/v1/auth",
                Expires = DateTime.UtcNow.AddYears(-1)
            };
            HttpContext.Current.Response.Cookies.Add(expired);
            return response;
        }

        [HttpGet]
        [Route("session")]
        [Authorize]
        public HttpResponseMessage Session()
        {
            AuditAllowed("Read", "Session");
            return new HttpResponseMessage(HttpStatusCode.NoContent)
            {
                RequestMessage = Request
            };
        }

        [HttpPost]
        [Route("password/change")]
        public async Task<HttpResponseMessage> ChangePassword(
            PasswordChangeRequest request, CancellationToken cancellationToken)
        {
            var antiforgery = new AntiforgeryService(
                Services.Settings.AntiforgeryKey);
            if (!antiforgery.Validate(
                    new HttpRequestWrapper(HttpContext.Current.Request)))
                return Invalid("Invalid antiforgery token.");
            if (request == null ||
                string.IsNullOrWhiteSpace(request.Username) ||
                string.IsNullOrEmpty(request.CurrentPassword) ||
                string.IsNullOrEmpty(request.NewPassword))
                return Invalid(
                    "Username, current password, and new password are required.");
            var changed = await Services.Identity.ChangePasswordAsync(
                request.Username.Trim(),
                request.CurrentPassword,
                request.NewPassword,
                DateTimeOffset.UtcNow,
                cancellationToken);
            if (!changed)
            {
                RequestAudit.Stage(
                    Request, "ChangePassword", "Account", AuditOutcome.Denied);
                return Invalid("The current password or new password is invalid.");
            }
            RequestAudit.Stage(
                Request, "ChangePassword", "Account", AuditOutcome.Succeeded);
            return new HttpResponseMessage(HttpStatusCode.NoContent)
            {
                RequestMessage = Request
            };
        }

        [HttpPost]
        [Route("~/api/v1/platform/accounts/{userId}/password/reset")]
        [Authorize]
        public async Task<HttpResponseMessage> ResetPassword(
            string userId, CancellationToken cancellationToken)
        {
            if (!await Services.Identity.IsPlatformAdministratorAsync(
                    Actor, cancellationToken))
            {
                RequestAudit.Stage(
                    Request, "ResetPassword", "Account", AuditOutcome.Denied);
                return Forbidden();
            }
            var temporaryPassword =
                new AccountWorkflows().GenerateTemporaryPassword();
            await Services.Identity.ResetPasswordAsync(
                userId, Actor, temporaryPassword, DateTimeOffset.UtcNow,
                cancellationToken);
            RequestAudit.Stage(
                Request, "ResetPassword", "Account", AuditOutcome.Succeeded);
            return Request.CreateResponse(HttpStatusCode.OK, new
            {
                temporaryPassword,
                passwordChangeRequired = true
            });
        }

        private async Task<HttpResponseMessage> AccessResponseAsync(
            string userId, Guid sessionId, DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            var platformAdmin =
                await Services.Identity.IsPlatformAdministratorAsync(
                    userId, cancellationToken);
            var roles = await Services.Access.GetEffectiveRolesAsync(
                userId, cancellationToken);
            var account = await Services.Identity.FindByIdAsync(
                userId, cancellationToken);
            var displayName = await Services.Database.ExecuteScalarAsync<string>(
                @"SELECT TOP (1) ""FullName"" FROM ""Residents""
                  WHERE ""UserId"" = @UserId
                  ORDER BY ""Id""",
                new { UserId = Guid.Parse(userId) },
                cancellationToken) ?? account?.Username ?? userId;
            var expires = now.Add(AccessLifetime);
            var token = new JwtSecurityToken(
                Services.Settings.JwtIssuer,
                Services.Settings.JwtAudience,
                new[]
                {
                    new Claim(JwtRegisteredClaimNames.Sub, userId),
                    new Claim("sid", sessionId.ToString("D")),
                    new Claim("username", account?.Username ?? userId),
                    new Claim("display_name", displayName),
                    new Claim("platform_admin", platformAdmin ? "true" : "false"),
                    new Claim("society_roles", JsonConvert.SerializeObject(roles))
                },
                now.UtcDateTime,
                expires.UtcDateTime,
                new SigningCredentials(new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(Services.Settings.JwtSigningKey)),
                    SecurityAlgorithms.HmacSha256));
            return Request.CreateResponse(HttpStatusCode.OK, new
            {
                accessToken = new JwtSecurityTokenHandler().WriteToken(token),
                expiresAt = expires
            });
        }

        private HttpResponseMessage UnauthorizedSession(string action)
        {
            RequestAudit.Stage(
                Request, action, "Session", AuditOutcome.Denied);
            return new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                RequestMessage = Request
            };
        }

        private bool SessionMatchesBearer(Guid sessionId)
        {
            var principal = Thread.CurrentPrincipal as ClaimsPrincipal;
            return principal != null &&
                string.Equals(
                    principal.FindFirst("sid")?.Value,
                    sessionId.ToString("D"),
                    StringComparison.Ordinal);
        }

        private static string CreateRefreshToken()
        {
            var bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create())
                random.GetBytes(bytes);
            return Convert.ToBase64String(bytes)
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static string HashToken(string token)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(
                    sha.ComputeHash(Encoding.UTF8.GetBytes(token)))
                    .Replace("-", string.Empty);
        }

        private static void SetRefreshCookie(
            string token, DateTimeOffset expires)
        {
            var cookie = new HttpCookie(RefreshCookie, token)
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/api/v1/auth",
                Expires = expires.UtcDateTime
            };
            HttpContext.Current.Response.Cookies.Add(cookie);
        }
    }

    public sealed class LoginRequest
    {
        public string Username { get; set; }
        public string Password { get; set; }
    }

    public sealed class PasswordChangeRequest
    {
        public string Username { get; set; }
        public string CurrentPassword { get; set; }
        public string NewPassword { get; set; }
    }
}
