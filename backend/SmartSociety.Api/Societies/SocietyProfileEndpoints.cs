using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Api.Auth;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;
using SmartSociety.Infrastructure.Security;

namespace SmartSociety.Api.Societies;

public static class SocietyProfileEndpoints
{
    public static void MapSocietyProfileEndpoints(this WebApplication app)
    {
        var profile = app.MapGroup("/api/v1/societies/{societyId:guid}")
            .RequireAuthorization();

        profile.MapGet("", Read)
            .Produces(StatusCodes.Status200OK).Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound)
            .WithMetadata(new AccessAuditMetadata(SocietyProfilePolicy.Read, SocietyProfilePolicy.Resource));
        profile.MapPatch("", Update)
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status404NotFound)
            .WithMetadata(new AccessAuditMetadata(SocietyProfilePolicy.Update, SocietyProfilePolicy.Resource));
    }

    private static async Task<IResult> Read(
        Guid societyId, HttpContext context, SocietyDbContext db,
        UserManager<IdentityUser> users, SocietyAuthorization authorization,
        CancellationToken cancellationToken)
    {
        var userId = context.User.FindFirstValue("sub")!;
        var allowed = await IsAllowed(userId, societyId, SocietyProfilePolicy.Read,
            users, authorization, cancellationToken);
        var society = allowed
            ? await db.Societies.AsNoTracking().SingleOrDefaultAsync(
                item => item.Id == societyId, cancellationToken)
            : null;

        await AccessAudit.RecordAsync(context, userId, SocietyProfilePolicy.Read,
            SocietyProfilePolicy.Resource, society is null ? AuditOutcome.Denied : AuditOutcome.Allowed,
            societyId == Guid.Empty ? null : societyId);
        if (society is null)
        {
            return Results.NotFound();
        }

        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new
        {
            society.Id, society.Name, society.Address, society.FinancialYearDefinition, society.Status
        });
    }

    private static async Task<IResult> Update(
        Guid societyId, SocietyProfileUpdate request, HttpContext context,
        SocietyDbContext db, UserManager<IdentityUser> users, SocietyAuthorization authorization,
        IAuditWriter audit, CancellationToken cancellationToken)
    {
        var userId = context.User.FindFirstValue("sub")!;
        var allowed = await IsAllowed(userId, societyId, SocietyProfilePolicy.Update,
            users, authorization, cancellationToken);
        var society = allowed
            ? await db.Societies.SingleOrDefaultAsync(item => item.Id == societyId, cancellationToken)
            : null;
        if (society is null)
        {
            await AccessAudit.RecordAsync(context, userId, SocietyProfilePolicy.Update,
                SocietyProfilePolicy.Resource, AuditOutcome.Denied,
                societyId == Guid.Empty ? null : societyId);
            return Results.NotFound();
        }

        if ((request.Name is null && request.Address is null && request.FinancialYearDefinition is null) ||
            (request.Name is not null && string.IsNullOrWhiteSpace(request.Name)) ||
            (request.Address is not null && string.IsNullOrWhiteSpace(request.Address)) ||
            (request.FinancialYearDefinition is not null &&
                string.IsNullOrWhiteSpace(request.FinancialYearDefinition)))
        {
            await AccessAudit.RecordAsync(context, userId, SocietyProfilePolicy.Update,
                SocietyProfilePolicy.Resource, AuditOutcome.Denied, societyId, societyId);
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid society profile.");
        }

        society.Name = request.Name?.Trim() ?? society.Name;
        society.Address = request.Address?.Trim() ?? society.Address;
        society.FinancialYearDefinition = request.FinancialYearDefinition?.Trim() ?? society.FinancialYearDefinition;
        AccessAudit.Stage(audit, context, userId, SocietyProfilePolicy.Update, SocietyProfilePolicy.Resource,
            AuditOutcome.Succeeded, societyId, societyId);
        await db.SaveChangesAsync(cancellationToken);
        AccessAudit.MarkRecorded(context);
        return Results.NoContent();
    }

    private static async Task<bool> IsAllowed(
        string userId, Guid societyId, string action, UserManager<IdentityUser> users,
        SocietyAuthorization authorization, CancellationToken cancellationToken)
    {
        if (societyId == Guid.Empty)
        {
            return false;
        }

        var user = await users.FindByIdAsync(userId);
        if (user is not null && await users.IsInRoleAsync(user, SocietyRoleNames.PlatformAdministrator))
        {
            return true;
        }

        return await authorization.IsAllowedAsync(
            new SocietyAuthorizationRequest(userId, societyId, SocietyProfilePolicy.Resource, action, societyId),
            cancellationToken);
    }
}

public sealed record SocietyProfileUpdate(string? Name, string? Address, string? FinancialYearDefinition);
