using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;
using SmartSociety.Infrastructure.Security;
using SmartSociety.Application.Identity;

namespace SmartSociety.Api.Auth;

public sealed record TokenSettings(string Issuer, string Audience, string SigningKey);

public static class AuthEndpoints
{
    private const string RefreshCookie = "smart-society-refresh";
    private static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);

    public static void MapAuthEndpoints(this WebApplication app)
    {
        var auth = app.MapGroup("/api/v1/auth").RequireRateLimiting("auth");

        auth.MapGet("/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Ok(new { requestToken = tokens.RequestToken });
        });

        auth.MapPost("/login", Login)
            .Produces(StatusCodes.Status200OK).ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .WithMetadata(new AccessAuditMetadata("Login", "Session"));
        auth.MapPost("/password/change", ChangePassword)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .WithMetadata(new AccessAuditMetadata("ChangePassword", "Account"));
        auth.MapPost("/refresh", Refresh)
            .Produces(StatusCodes.Status200OK).ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .WithMetadata(new AccessAuditMetadata("Refresh", "Session"));
        auth.MapPost("/logout", Logout)
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .WithMetadata(new AccessAuditMetadata("Logout", "Session"));
        auth.MapGet("/session", async (HttpContext context) =>
        {
            await AccessAudit.RecordAsync(context, context.User.FindFirstValue("sub"),
                "Read", "Session", AuditOutcome.Allowed);
            context.Response.Headers.CacheControl = "no-store";
            return Results.NoContent();
        }).RequireAuthorization().Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .WithMetadata(new AccessAuditMetadata("Read", "Session"));

        app.MapPost(
                "/api/v1/platform/accounts/{userId}/password/reset",
                ResetPassword)
            .RequireAuthorization()
            .RequireRateLimiting("auth")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .WithMetadata(new AccessAuditMetadata(
                "ResetPassword", "Account"));
    }

    private static async Task<IResult> Login(
        LoginRequest request,
        HttpContext context,
        IAntiforgery antiforgery,
        UserManager<IdentityUser> users,
        SignInManager<IdentityUser> signIn,
        SocietyDbContext db,
        ISocietyAccessReader societyAccess,
        IAuditWriter audit,
        IAccountCredentialStore credentials,
        TokenSettings settings)
    {
        if (!await IsAntiforgeryValid(context, antiforgery))
        {
            await AccessAudit.RecordAsync(context, null, "Login", "Session", AuditOutcome.Denied);
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid antiforgery token.");
        }

        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrEmpty(request.Password))
        {
            await AccessAudit.RecordAsync(context, null, "Login", "Session", AuditOutcome.Denied);
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Username and password are required.");
        }

        var user = await users.FindByNameAsync(request.Username.Trim());
        if (user is null || !(await signIn.CheckPasswordSignInAsync(user, request.Password, true)).Succeeded)
        {
            await AccessAudit.RecordAsync(context, user?.Id, "Login", "Session", AuditOutcome.Denied);
            return Results.Unauthorized();
        }
        var credentialState = await credentials.FindAsync(user.Id, context.RequestAborted);
        if (credentialState?.MustChangePassword == true)
        {
            await AccessAudit.RecordAsync(
                context, user.Id, "Login", "Session", AuditOutcome.Allowed);
            return Results.Ok(new
            {
                passwordChangeRequired = true,
                username = user.UserName
            });
        }

        var now = DateTimeOffset.UtcNow;
        var rawToken = CreateRefreshToken();
        var session = new RefreshSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = HashToken(rawToken),
            ExpiresAt = now.Add(RefreshLifetime)
        };
        db.RefreshSessions.Add(session);
        AccessAudit.Stage(audit, context, user.Id, "Login", "Session", AuditOutcome.Allowed);
        await db.SaveChangesAsync(context.RequestAborted);

        SetRefreshCookie(context, rawToken, session.ExpiresAt);
        return await AccessResponse(
            context, user, users, societyAccess, session.Id, settings, now, context.RequestAborted);
    }

    private static async Task<IResult> ChangePassword(
        PasswordChangeRequest request,
        HttpContext context,
        IAntiforgery antiforgery,
        IAccountCredentialStore credentials)
    {
        if (!await IsAntiforgeryValid(context, antiforgery))
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid antiforgery token.");
        if (string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrEmpty(request.CurrentPassword) ||
            string.IsNullOrEmpty(request.NewPassword))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Username, current password, and new password are required.");
        }
        var changed = await credentials.ChangePasswordAsync(
            request.Username.Trim(),
            request.CurrentPassword,
            request.NewPassword,
            DateTimeOffset.UtcNow,
            context.RequestAborted);
        if (!changed)
        {
            await AccessAudit.RecordAsync(
                context, null, "ChangePassword", "Account", AuditOutcome.Failed);
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "The current password or new password is invalid.");
        }
        await AccessAudit.RecordAsync(
            context, null, "ChangePassword", "Account", AuditOutcome.Succeeded);
        return Results.NoContent();
    }

    private static async Task<IResult> ResetPassword(
        string userId,
        HttpContext context,
        UserManager<IdentityUser> users,
        IAccountCredentialStore credentials,
        AccountWorkflows accountWorkflows)
    {
        var actorId = context.User.FindFirstValue("sub");
        var actor = await users.FindByIdAsync(actorId ?? string.Empty);
        if (actor is null ||
            !await users.IsInRoleAsync(actor, SocietyRoleNames.PlatformAdministrator))
        {
            await AccessAudit.RecordAsync(
                context, actorId, "ResetPassword", "Account", AuditOutcome.Denied);
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Platform administrator access is required.");
        }
        var temporaryPassword = accountWorkflows.GenerateTemporaryPassword();
        await credentials.ResetPasswordAsync(
            userId,
            actorId!,
            temporaryPassword,
            DateTimeOffset.UtcNow,
            context.RequestAborted);
        await AccessAudit.RecordAsync(
            context, actorId, "ResetPassword", "Account", AuditOutcome.Succeeded);
        return Results.Ok(new
        {
            temporaryPassword,
            passwordChangeRequired = true
        });
    }

    private static async Task<IResult> Refresh(
        HttpContext context,
        IAntiforgery antiforgery,
        UserManager<IdentityUser> users,
        SignInManager<IdentityUser> signIn,
        SocietyDbContext db,
        ISocietyAccessReader societyAccess,
        IAuditWriter audit,
        TokenSettings settings)
    {
        if (!await IsAntiforgeryValid(context, antiforgery))
        {
            await AccessAudit.RecordAsync(context, null, "Refresh", "Session", AuditOutcome.Denied);
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid antiforgery token.");
        }

        if (!context.Request.Cookies.TryGetValue(RefreshCookie, out var rawToken))
        {
            await AccessAudit.RecordAsync(context, null, "Refresh", "Session", AuditOutcome.Denied);
            return Results.Unauthorized();
        }

        var now = DateTimeOffset.UtcNow;
        var tokenHash = HashToken(rawToken);
        var session = await db.RefreshSessions.AsNoTracking().SingleOrDefaultAsync(
            item => item.TokenHash == tokenHash && item.RevokedAt == null && item.ExpiresAt > now,
            context.RequestAborted);
        if (session is null)
        {
            await AccessAudit.RecordAsync(context, null, "Refresh", "Session", AuditOutcome.Denied);
            return Results.Unauthorized();
        }

        var user = await users.FindByIdAsync(session.UserId);
        if (user is null || await users.IsLockedOutAsync(user) || !await signIn.CanSignInAsync(user))
        {
            await AccessAudit.RecordAsync(context, session.UserId, "Refresh", "Session", AuditOutcome.Denied);
            return Results.Unauthorized();
        }

        var nextToken = CreateRefreshToken();
        var nextHash = HashToken(nextToken);
        var nextExpiry = now.Add(RefreshLifetime);
        await using var transaction = await db.Database.BeginTransactionAsync(context.RequestAborted);
        var updated = await db.RefreshSessions
            .Where(item => item.Id == session.Id && item.TokenHash == tokenHash &&
                item.RevokedAt == null && item.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.TokenHash, nextHash)
                .SetProperty(item => item.ExpiresAt, nextExpiry), context.RequestAborted);
        if (updated != 1)
        {
            AccessAudit.Stage(audit, context, user.Id, "Refresh", "Session", AuditOutcome.Denied);
            await db.SaveChangesAsync(context.RequestAborted);
            await transaction.CommitAsync(context.RequestAborted);
            AccessAudit.MarkRecorded(context);
            return Results.Unauthorized();
        }

        AccessAudit.Stage(audit, context, user.Id, "Refresh", "Session", AuditOutcome.Allowed);
        await db.SaveChangesAsync(context.RequestAborted);
        await transaction.CommitAsync(context.RequestAborted);
        SetRefreshCookie(context, nextToken, nextExpiry);
        return await AccessResponse(
            context, user, users, societyAccess, session.Id, settings, now, context.RequestAborted);
    }

    private static async Task<IResult> Logout(
        HttpContext context,
        IAntiforgery antiforgery,
        SocietyDbContext db,
        IAuditWriter audit)
    {
        if (!await IsAntiforgeryValid(context, antiforgery))
        {
            await AccessAudit.RecordAsync(context, null, "Logout", "Session", AuditOutcome.Denied);
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid antiforgery token.");
        }

        if (!context.Request.Cookies.TryGetValue(RefreshCookie, out var rawToken))
        {
            await AccessAudit.RecordAsync(context, null, "Logout", "Session", AuditOutcome.Denied);
            return Results.Unauthorized();
        }

        var tokenHash = HashToken(rawToken);
        var now = DateTimeOffset.UtcNow;
        var session = await db.RefreshSessions.AsNoTracking()
            .SingleOrDefaultAsync(item => item.TokenHash == tokenHash && item.RevokedAt == null,
                context.RequestAborted);
        if (session is null)
        {
            await AccessAudit.RecordAsync(context, null, "Logout", "Session", AuditOutcome.Denied);
            return Results.Unauthorized();
        }

        if (context.Request.Headers.ContainsKey("Authorization"))
        {
            var bearer = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
            if (!bearer.Succeeded ||
                bearer.Principal?.FindFirstValue("sid") != session.Id.ToString() ||
                bearer.Principal.FindFirstValue("sub") != session.UserId)
            {
                await AccessAudit.RecordAsync(context, null, "Logout", "Session", AuditOutcome.Denied);
                return Results.Unauthorized();
            }
        }

        await using var transaction = await db.Database.BeginTransactionAsync(context.RequestAborted);
        var revoked = await db.RefreshSessions.Where(item => item.TokenHash == tokenHash && item.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.RevokedAt, now),
                context.RequestAborted);
        if (revoked != 1)
        {
            AccessAudit.Stage(audit, context, session.UserId, "Logout", "Session", AuditOutcome.Denied);
            await db.SaveChangesAsync(context.RequestAborted);
            await transaction.CommitAsync(context.RequestAborted);
            AccessAudit.MarkRecorded(context);
            return Results.Unauthorized();
        }

        AccessAudit.Stage(audit, context, session.UserId, "Logout", "Session", AuditOutcome.Allowed);
        await db.SaveChangesAsync(context.RequestAborted);
        await transaction.CommitAsync(context.RequestAborted);
        context.Response.Cookies.Delete(RefreshCookie, CookieOptions());
        context.Response.Headers.CacheControl = "no-store";
        return Results.NoContent();
    }

    private static async Task<bool> IsAntiforgeryValid(HttpContext context, IAntiforgery antiforgery)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(context);
            return true;
        }
        catch (AntiforgeryValidationException)
        {
            return false;
        }
    }

    private static async Task<IResult> AccessResponse(
        HttpContext context,
        IdentityUser user,
        UserManager<IdentityUser> users,
        ISocietyAccessReader societyAccess,
        Guid sessionId,
        TokenSettings settings,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var isPlatformAdmin =
            await users.IsInRoleAsync(user, SocietyRoleNames.PlatformAdministrator);
        var societyRoles = await societyAccess.GetEffectiveRolesAsync(user.Id, cancellationToken);
        var displayName = await context.RequestServices
            .GetRequiredService<SocietyDbContext>()
            .Residents.AsNoTracking()
            .Where(item => item.UserId == user.Id)
            .Select(item => item.FullName)
            .FirstOrDefaultAsync(cancellationToken);
        var expires = now.Add(AccessLifetime);
        var token = new JwtSecurityToken(
            settings.Issuer,
            settings.Audience,
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id),
                new Claim("sid", sessionId.ToString()),
                new Claim("username", user.UserName ?? user.Id),
                new Claim("display_name", displayName ?? user.UserName ?? user.Id),
                new Claim("platform_admin", isPlatformAdmin ? "true" : "false"),
                new Claim("society_roles", JsonSerializer.Serialize(societyRoles))
            ],
            now.UtcDateTime,
            expires.UtcDateTime,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey)),
                SecurityAlgorithms.HmacSha256));

        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new { accessToken = new JwtSecurityTokenHandler().WriteToken(token), expiresAt = expires });
    }

    private static string CreateRefreshToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static void SetRefreshCookie(HttpContext context, string token, DateTimeOffset expires)
    {
        var options = CookieOptions();
        options.Expires = expires;
        context.Response.Cookies.Append(RefreshCookie, token, options);
    }

    private static CookieOptions CookieOptions() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/v1/auth"
    };

    public sealed record LoginRequest(string Username, string Password);

    public sealed record PasswordChangeRequest(
        string Username, string CurrentPassword, string NewPassword);
}
