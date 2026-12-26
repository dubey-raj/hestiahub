using System.Security.Claims;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SmartSociety.Api.Auth;
using SmartSociety.Application.Documents;
using SmartSociety.Application.Residents;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Residents;
using SmartSociety.Infrastructure.Documents;
using SmartSociety.Infrastructure.Security;

namespace SmartSociety.Api.Residents;

public static class ResidentEndpoints
{
    public static void MapResidentEndpoints(this WebApplication app)
    {
        var root = app.MapGroup("/api/v1/societies/{societyId:guid}").RequireAuthorization();

        root.MapGet("/residents", ListResidents);
        root.MapPost("/residents", CreateResident);
        root.MapGet("/residents/{residentId:guid}", ReadResident);
        root.MapPatch("/residents/{residentId:guid}", UpdateResident);
        root.MapGet("/residents/{residentId:guid}/family", ListFamily);
        root.MapPost("/residents/{residentId:guid}/family", AddFamily);
        root.MapGet("/flats/{flatId:guid}/ownerships", ListOwnerships);
        root.MapPost("/flats/{flatId:guid}/ownerships", AddOwnership);
        root.MapGet("/flats/{flatId:guid}/occupancies", ListOccupancies);
        root.MapPost("/flats/{flatId:guid}/occupancies", AddOccupancy);
        root.MapPost("/flats/{flatId:guid}/primary-resident", AssignPrimaryResident);
        root.MapGet("/flats/{flatId:guid}/household", GetHousehold);
        root.MapPost("/flats/{flatId:guid}/household/members", AddHouseholdMember);
        root.MapPatch("/flats/{flatId:guid}/household/members/{memberId:guid}", UpdateHouseholdMember);
        root.MapDelete("/flats/{flatId:guid}/household/members/{memberId:guid}", RemoveHouseholdMember);
        root.MapPost("/tenant-requests", SubmitTenantRequest);
        root.MapPost("/tenant-requests/bulk", SubmitTenantRequests);
        root.MapGet("/tenant-requests/pending", ListPendingTenantRequests);
        root.MapPost("/tenant-requests/{requestId:guid}/decision", DecideTenantRequest);
        root.MapGet("/flat-relationships", ListFlatRelationships);
        root.MapGet("/directory-visibility", ListDirectoryRules);
        root.MapPut("/directory-visibility", ReplaceDirectoryRules);
        root.MapPost("/documents", UploadDocument).DisableAntiforgery();
        root.MapGet("/documents/{documentId:guid}", DownloadDocument);
    }

    private static Task<IResult> ListResidents(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, ISocietyPermissionReader permissions,
        IResidentService residents, CancellationToken cancellationToken) =>
        ReadOperation(context, societyId, ResidentResourcePolicy.Resident, societyId,
            authorization, permissions, async roles =>
            {
                var result = await residents.ListAsync(
                    Actor(context), societyId, roles, page ?? 1, pageSize ?? 20, cancellationToken);
                return Results.Ok(result);
            }, cancellationToken);

    private static Task<IResult> CreateResident(
        Guid societyId, ResidentRequest request, HttpContext context,
        SocietyAuthorization authorization, IResidentService residents,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.Resident, societyId, "Create",
            authorization, async () => Results.Created(
                $"/api/v1/societies/{societyId}/residents",
                await residents.CreateAsync(
                    Actor(context), context.TraceIdentifier, societyId, request.FullName,
                    request.Email, request.Phone, request.EmergencyContact, request.UserId,
                    ParseStatus(request.Status),
                    cancellationToken)), cancellationToken);

    private static Task<IResult> ReadResident(
        Guid societyId, Guid residentId, HttpContext context, SocietyAuthorization authorization,
        ISocietyPermissionReader permissions, IResidentService residents,
        CancellationToken cancellationToken) =>
        ReadOperation(context, societyId, ResidentResourcePolicy.Resident, residentId,
            authorization, permissions, async roles =>
            {
                var resident = await residents.GetAsync(
                    Actor(context), societyId, residentId, roles, cancellationToken);
                return resident is null
                    ? await Denied(context, Actor(context), "Read", ResidentResourcePolicy.Resident,
                        societyId, residentId)
                    : Results.Ok(resident);
            }, cancellationToken);

    private static Task<IResult> UpdateResident(
        Guid societyId, Guid residentId, ResidentRequest request, HttpContext context,
        SocietyAuthorization authorization, IResidentService residents,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.Resident, residentId, "Update",
            authorization, async () =>
            {
                var resident = await residents.UpdateAsync(
                    Actor(context), context.TraceIdentifier, societyId, residentId, request.FullName,
                    request.Email, request.Phone, request.EmergencyContact, request.UserId,
                    ParseStatus(request.Status),
                    cancellationToken);
                return resident is null
                    ? await Denied(context, Actor(context), "Update", ResidentResourcePolicy.Resident,
                        societyId, residentId)
                    : Results.Ok(resident);
            }, cancellationToken);

    private static Task<IResult> ListFamily(
        Guid societyId, Guid residentId, HttpContext context, SocietyAuthorization authorization,
        ISocietyPermissionReader permissions, IResidentService residents,
        CancellationToken cancellationToken) =>
        ReadOperation(context, societyId, ResidentResourcePolicy.Family, residentId,
            authorization, permissions, async _ =>
                Results.Ok(await residents.ListFamilyAsync(societyId, residentId, cancellationToken)),
            cancellationToken);

    private static Task<IResult> AddFamily(
        Guid societyId, Guid residentId, FamilyRequest request, HttpContext context,
        SocietyAuthorization authorization, IResidentService residents,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.Family, residentId, "Create",
            authorization, async () => Results.Created(
                $"/api/v1/societies/{societyId}/residents/{residentId}/family",
                await residents.AddFamilyAsync(
                    Actor(context), context.TraceIdentifier, societyId, residentId,
                    request.Name, request.Relationship, cancellationToken)), cancellationToken);

    private static Task<IResult> ListOwnerships(
        Guid societyId, Guid flatId, HttpContext context, SocietyAuthorization authorization,
        ISocietyPermissionReader permissions, IResidentService residents,
        CancellationToken cancellationToken) =>
        ReadOperation(context, societyId, ResidentResourcePolicy.Ownership, flatId,
            authorization, permissions, async _ =>
                Results.Ok(await residents.ListOwnershipsAsync(societyId, flatId, cancellationToken)),
            cancellationToken);

    private static Task<IResult> AddOwnership(
        Guid societyId, Guid flatId, OwnershipRequest request, HttpContext context,
        SocietyAuthorization authorization, IResidentService residents,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.Ownership, flatId, "Create",
            authorization, async () => Results.Created(
                $"/api/v1/societies/{societyId}/flats/{flatId}/ownerships",
                await residents.AddOwnershipAsync(
                    Actor(context), context.TraceIdentifier, societyId, flatId, request.ResidentId,
                    request.EffectiveFrom, request.EffectiveUntil, cancellationToken)), cancellationToken);

    private static Task<IResult> ListOccupancies(
        Guid societyId, Guid flatId, HttpContext context, SocietyAuthorization authorization,
        ISocietyPermissionReader permissions, IResidentService residents,
        CancellationToken cancellationToken) =>
        ReadOperation(context, societyId, ResidentResourcePolicy.Occupancy, flatId,
            authorization, permissions, async _ =>
                Results.Ok(await residents.ListOccupanciesAsync(societyId, flatId, cancellationToken)),
            cancellationToken);

    private static Task<IResult> AddOccupancy(
        Guid societyId, Guid flatId, OccupancyRequest request, HttpContext context,
        SocietyAuthorization authorization, IResidentService residents,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.Occupancy, flatId, "Create",
            authorization, async () => Results.Created(
                $"/api/v1/societies/{societyId}/flats/{flatId}/occupancies",
                await residents.AddOccupancyAsync(
                    Actor(context), context.TraceIdentifier, societyId, flatId, request.ResidentId,
                    request.OccupantType, request.MoveInDate, request.MoveOutDate,
                    cancellationToken)), cancellationToken);

    private static Task<IResult> ListFlatRelationships(
        Guid societyId, HttpContext context, SocietyAuthorization authorization,
        ISocietyPermissionReader permissions, IResidentService residents,
        CancellationToken cancellationToken) =>
        ReadOperation(context, societyId, ResidentResourcePolicy.Ownership, societyId,
            authorization, permissions, async _ =>
                Results.Ok(await residents.GetFlatRelationshipsAsync(societyId, cancellationToken)),
            cancellationToken);

    private static Task<IResult> ListDirectoryRules(
        Guid societyId, HttpContext context, SocietyAuthorization authorization,
        ISocietyPermissionReader permissions, IResidentService residents,
        CancellationToken cancellationToken) =>
        ReadOperation(context, societyId, ResidentResourcePolicy.Directory, societyId,
            authorization, permissions, async _ =>
                Results.Ok(await residents.ListDirectoryRulesAsync(societyId, cancellationToken)),
            cancellationToken);

    private static Task<IResult> ReplaceDirectoryRules(
        Guid societyId, DirectoryRulesRequest request, HttpContext context,
        SocietyAuthorization authorization, IResidentService residents,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.Directory, societyId, "Update",
            authorization, async () =>
            {
                await residents.ReplaceDirectoryRulesAsync(
                    Actor(context), context.TraceIdentifier, societyId, request.Items, cancellationToken);
                return Results.NoContent();
            }, cancellationToken);

    private static Task<IResult> AssignPrimaryResident(
        Guid societyId, Guid flatId, PrimaryResidentRequest request, HttpContext context,
        SocietyAuthorization authorization, IResidentService residents,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.Assignment, flatId, "Create",
            authorization, async () => Results.Created(
                $"/api/v1/societies/{societyId}/flats/{flatId}/household",
                await residents.AssignPrimaryAsync(
                    Actor(context), context.TraceIdentifier, societyId, flatId, request,
                    cancellationToken)), cancellationToken);

    private static Task<IResult> GetHousehold(
        Guid societyId, Guid flatId, HttpContext context, SocietyAuthorization authorization,
        ISocietyPermissionReader permissions, IResidentService residents,
        CancellationToken cancellationToken) =>
        ReadOperation(context, societyId, ResidentResourcePolicy.HouseholdMember, flatId,
            authorization, permissions, async _ =>
                Results.Ok(await residents.GetHouseholdAsync(
                    societyId, flatId, cancellationToken)), cancellationToken);

    private static Task<IResult> AddHouseholdMember(
        Guid societyId, Guid flatId, HouseholdMemberRequest request, HttpContext context,
        SocietyAuthorization authorization, IResidentService residents,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.HouseholdMember, flatId,
            "Create", authorization, async () => Results.Created(
                $"/api/v1/societies/{societyId}/flats/{flatId}/household/members",
                await residents.AddHouseholdMemberAsync(
                    Actor(context), context.TraceIdentifier, societyId, flatId, request,
                    cancellationToken)), cancellationToken);

    private static Task<IResult> UpdateHouseholdMember(
        Guid societyId, Guid flatId, Guid memberId, HouseholdMemberRequest request,
        HttpContext context, SocietyAuthorization authorization, IResidentService residents,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.HouseholdMember, flatId,
            "Update", authorization, async () =>
            {
                var result = await residents.UpdateHouseholdMemberAsync(
                    Actor(context), context.TraceIdentifier, societyId, flatId, memberId,
                    request, cancellationToken);
                return result is null
                    ? await Denied(context, Actor(context), "Update",
                        ResidentResourcePolicy.HouseholdMember, societyId, memberId)
                    : Results.Ok(result);
            }, cancellationToken);

    private static Task<IResult> RemoveHouseholdMember(
        Guid societyId, Guid flatId, Guid memberId, HttpContext context,
        SocietyAuthorization authorization, IResidentService residents,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.HouseholdMember, flatId,
            "Delete", authorization, async () =>
                await residents.RemoveHouseholdMemberAsync(
                    Actor(context), context.TraceIdentifier, societyId, flatId, memberId,
                    cancellationToken)
                    ? Results.NoContent()
                    : await Denied(context, Actor(context), "Delete",
                        ResidentResourcePolicy.HouseholdMember, societyId, memberId),
            cancellationToken);

    private static Task<IResult> SubmitTenantRequest(
        Guid societyId, TenantApprovalSubmission request, HttpContext context,
        SocietyAuthorization authorization, ITenantApprovalService approvals,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.TenantApproval,
            societyId, "Create", authorization, async () => Results.Created(
                $"/api/v1/societies/{societyId}/tenant-requests",
                await approvals.SubmitTenantAsync(
                    Actor(context), context.TraceIdentifier, societyId, request,
                    cancellationToken)), cancellationToken);

    private static Task<IResult> SubmitTenantRequests(
        Guid societyId, TenantBulkSubmission request, HttpContext context,
        SocietyAuthorization authorization, ITenantApprovalService approvals,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.TenantApproval,
            societyId, "Create", authorization, async () => Results.Ok(
                await approvals.SubmitTenantBulkAsync(
                    Actor(context), context.TraceIdentifier, societyId, request,
                    cancellationToken)), cancellationToken);

    private static Task<IResult> ListPendingTenantRequests(
        Guid societyId, HttpContext context, SocietyAuthorization authorization,
        ISocietyPermissionReader permissions, ITenantApprovalService approvals,
        CancellationToken cancellationToken) =>
        ReadOperation(context, societyId, ResidentResourcePolicy.TenantApproval,
            societyId, authorization, permissions, async _ =>
                Results.Ok(await approvals.ListPendingAsync(
                    societyId, cancellationToken)), cancellationToken);

    private static Task<IResult> DecideTenantRequest(
        Guid societyId, Guid requestId, TenantApprovalDecision request, HttpContext context,
        SocietyAuthorization authorization, ITenantApprovalService approvals,
        CancellationToken cancellationToken) =>
        WriteOperation(context, societyId, ResidentResourcePolicy.TenantApproval,
            requestId, "Decide", authorization, async () =>
            {
                var result = await approvals.DecideAsync(
                    Actor(context), context.TraceIdentifier, societyId, requestId,
                    request, cancellationToken);
                return result is null
                    ? await Denied(context, Actor(context), "Decide",
                        ResidentResourcePolicy.TenantApproval, societyId, requestId)
                    : Results.Ok(result);
            }, cancellationToken);

    private static async Task<IResult> UploadDocument(
        Guid societyId, HttpContext context, [FromForm] UploadDocumentRequest request,
        SocietyAuthorization authorization, IDocumentStore store, CancellationToken cancellationToken)
    {
        var file = request.File;
        var ownerType = request.OwnerType;
        var ownerId = request.OwnerId;
        if (file.Length <= 0 || file.Length > DocumentStore.MaximumSize)
            return await Invalid(context, "Upload", ResidentResourcePolicy.Document, societyId, societyId,
                "The file must be no larger than 5 MB.");
        if (!string.Equals(ownerType, "Resident", StringComparison.Ordinal))
            return await Invalid(context, "Upload", ResidentResourcePolicy.Document, societyId, ownerId,
                "Only resident documents are supported.");
        if (!await Authorize(context, societyId, ResidentResourcePolicy.Document, "Create", ownerId,
                authorization, cancellationToken))
            return await Denied(context, Actor(context), "Upload", ResidentResourcePolicy.Document, societyId, ownerId);
        try
        {
            await using var stream = file.OpenReadStream();
            var stored = await store.StoreAsync(
                Actor(context), context.TraceIdentifier, societyId, ownerType, ownerId,
                file.FileName, file.ContentType, file.Length, stream, cancellationToken);
            AccessAudit.MarkRecorded(context);
            return Results.Created(
                $"/api/v1/societies/{societyId}/documents/{stored.Id}", stored);
        }
        catch (InvalidOperationException exception)
        {
            return await Invalid(context, "Upload", ResidentResourcePolicy.Document, societyId, ownerId,
                exception.Message);
        }
    }

    private static async Task<IResult> DownloadDocument(
        Guid societyId, Guid documentId, HttpContext context, SocietyAuthorization authorization,
        IDocumentStore store, CancellationToken cancellationToken)
    {
        if (!await Authorize(context, societyId, ResidentResourcePolicy.Document, "Read", documentId,
                authorization, cancellationToken))
            return await Denied(context, Actor(context), "Read", ResidentResourcePolicy.Document,
                societyId, documentId);
        var document = await store.OpenAsync(societyId, documentId, cancellationToken);
        if (document is null)
            return await Denied(context, Actor(context), "Read", ResidentResourcePolicy.Document,
                societyId, documentId);
        await AccessAudit.RecordAsync(
            context, Actor(context), "Read", ResidentResourcePolicy.Document,
            AuditOutcome.Allowed, societyId, documentId);
        context.Response.Headers.CacheControl = "private, no-store";
        context.Response.Headers.ContentDisposition =
            $"attachment; filename=\"{document.FileName.Replace("\"", string.Empty, StringComparison.Ordinal)}\"";
        return Results.Stream(document.Content, document.MediaType);
    }

    private static async Task<IResult> ReadOperation(
        HttpContext context, Guid societyId, string resource, Guid resourceId,
        SocietyAuthorization authorization, ISocietyPermissionReader permissions,
        Func<IReadOnlyList<string>, Task<IResult>> operation, CancellationToken cancellationToken)
    {
        var request = AuthorizationRequest(context, societyId, resource, "Read", resourceId);
        if (!await authorization.IsAllowedAsync(request, cancellationToken))
            return await Denied(context, Actor(context), "Read", resource, societyId, resourceId);
        try
        {
            var roles = await permissions.GetGrantedRolesAsync(request, cancellationToken);
            var result = await operation(roles);
            if (result is not IStatusCodeHttpResult status || status.StatusCode is < 400 or null)
                await AccessAudit.RecordAsync(
                    context, Actor(context), "Read", resource, AuditOutcome.Allowed, societyId, resourceId);
            return result;
        }
        catch (ResidentValidationException exception)
        {
            return await Invalid(context, "Read", resource, societyId, resourceId, exception.Message);
        }
    }

    private static async Task<IResult> WriteOperation(
        HttpContext context, Guid societyId, string resource, Guid resourceId, string action,
        SocietyAuthorization authorization, Func<Task<IResult>> operation,
        CancellationToken cancellationToken)
    {
        if (!await Authorize(context, societyId, resource, action, resourceId, authorization, cancellationToken))
            return await Denied(context, Actor(context), action, resource, societyId, resourceId);
        try
        {
            var result = await operation();
            if (result is not IStatusCodeHttpResult status || status.StatusCode is < 400 or null)
                AccessAudit.MarkRecorded(context);
            return result;
        }
        catch (ResidentValidationException exception)
        {
            return await Invalid(context, action, resource, societyId, resourceId, exception.Message);
        }
    }

    private static Task<bool> Authorize(
        HttpContext context, Guid societyId, string resource, string action, Guid resourceId,
        SocietyAuthorization authorization, CancellationToken cancellationToken) =>
        authorization.IsAllowedAsync(
            AuthorizationRequest(context, societyId, resource, action, resourceId), cancellationToken);

    private static SocietyAuthorizationRequest AuthorizationRequest(
        HttpContext context, Guid societyId, string resource, string action, Guid resourceId) =>
        new(Actor(context), societyId, resource, action, resourceId);

    private static string Actor(HttpContext context) =>
        context.User.FindFirstValue("sub") ??
        throw new InvalidOperationException("An authenticated actor is required.");

    private static ResidentStatus? ParseStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return null;
        var normalized = status.Trim();
        if (normalized.Equals(nameof(ResidentStatus.Active), StringComparison.OrdinalIgnoreCase))
            return ResidentStatus.Active;
        if (normalized.Equals(nameof(ResidentStatus.Inactive), StringComparison.OrdinalIgnoreCase))
            return ResidentStatus.Inactive;
        throw new ResidentValidationException("The resident status is invalid.");
    }

    private static async Task<IResult> Denied(
        HttpContext context, string actor, string action, string resource,
        Guid societyId, Guid resourceId)
    {
        await AccessAudit.RecordAsync(
            context, actor, action, resource, AuditOutcome.Denied, societyId, resourceId);
        return Results.NotFound();
    }

    private static async Task<IResult> Invalid(
        HttpContext context, string action, string resource, Guid societyId, Guid resourceId,
        string detail)
    {
        await AccessAudit.RecordAsync(
            context, Actor(context), action, resource, AuditOutcome.Denied, societyId, resourceId);
        return Results.Problem(statusCode: 400, title: "Invalid request.", detail: detail);
    }
}

public sealed record ResidentRequest(
    string FullName, string? Email, string? Phone, string? EmergencyContact, string? UserId,
    string? Status = null);
public sealed record FamilyRequest(string Name, string Relationship);
public sealed record OwnershipRequest(Guid ResidentId, CivilDate EffectiveFrom, CivilDate? EffectiveUntil);
public sealed record OccupancyRequest(
    Guid ResidentId, string OccupantType, CivilDate MoveInDate, CivilDate? MoveOutDate);
public sealed record DirectoryRulesRequest(IReadOnlyList<DirectoryRule> Items);
public sealed class UploadDocumentRequest
{
    public required IFormFile File { get; init; }
    public required string OwnerType { get; init; }
    public Guid OwnerId { get; init; }
}
