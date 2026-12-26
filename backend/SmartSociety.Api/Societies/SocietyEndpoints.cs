using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Api.Auth;
using SmartSociety.Application.Security;
using SmartSociety.Application.Societies;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Societies;
using SmartSociety.Domain.Residents;
using SmartSociety.Infrastructure.Security;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Api.Societies;

public static class SocietyEndpoints
{
    public static void MapSocietyEndpoints(this WebApplication app)
    {
        app.MapGet("/api/v1/platform/dashboard", PlatformDashboard)
            .RequireAuthorization()
            .WithMetadata(new AccessAuditMetadata("Read", "PlatformDashboard"));
        var societies = app.MapGroup("/api/v1/societies").RequireAuthorization();
        societies.MapGet("", ListRegistered)
            .Produces(StatusCodes.Status200OK).Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound)
            .WithMetadata(new AccessAuditMetadata("List", "Society"));
        societies.MapPost("", Register)
            .Produces(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status404NotFound)
            .WithMetadata(new AccessAuditMetadata("Register", "Society"));
        societies.MapPost("/{societyId:guid}/initial-administrator", CreateInitialAdministrator)
            .Produces(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status404NotFound)
            .WithMetadata(new AccessAuditMetadata("Create", "InitialSocietyAdministrator"));
        societies.MapPost("/{societyId:guid}/users", CreateUser)
            .Produces<SocietyUserCreated>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status404NotFound)
            .WithMetadata(new AccessAuditMetadata("Create", SocietyManagementPolicy.Membership));
        societies.MapGet("/{societyId:guid}/users/options", ListUserOptions)
            .WithMetadata(new AccessAuditMetadata("List", SocietyManagementPolicy.Membership));

        MapResource(societies, "buildings", SocietyManagementPolicy.Building,
            (group) =>
            {
                group.MapGet("", ListBuildings).WithMetadata(
                    new AccessAuditMetadata("Read", SocietyManagementPolicy.Building));
                group.MapPost("", CreateBuilding).WithMetadata(
                    new AccessAuditMetadata("Create", SocietyManagementPolicy.Building));
            });
        MapResource(societies, "wings", SocietyManagementPolicy.Wing,
            (group) =>
            {
                group.MapGet("", ListWings).WithMetadata(
                    new AccessAuditMetadata("Read", SocietyManagementPolicy.Wing));
                group.MapPost("", CreateWing).WithMetadata(
                    new AccessAuditMetadata("Create", SocietyManagementPolicy.Wing));
            });
        MapResource(societies, "floors", SocietyManagementPolicy.Floor,
            (group) =>
            {
                group.MapGet("", ListFloors).WithMetadata(
                    new AccessAuditMetadata("Read", SocietyManagementPolicy.Floor));
                group.MapPost("", CreateFloor).WithMetadata(
                    new AccessAuditMetadata("Create", SocietyManagementPolicy.Floor));
            });
        MapResource(societies, "flats", SocietyManagementPolicy.Flat,
            (group) =>
            {
                group.MapGet("", ListFlats).WithMetadata(
                    new AccessAuditMetadata("Read", SocietyManagementPolicy.Flat));
                group.MapPost("", CreateFlat).WithMetadata(
                    new AccessAuditMetadata("Create", SocietyManagementPolicy.Flat));
                group.MapGet("/{flatId:guid}", ReadFlat).WithMetadata(
                    new AccessAuditMetadata("Read", SocietyManagementPolicy.Flat));
                group.MapPatch("/{flatId:guid}", UpdateFlat).WithMetadata(
                    new AccessAuditMetadata("Update", SocietyManagementPolicy.Flat));
                group.MapPatch("/{flatId:guid}/status", UpdateFlatStatus).WithMetadata(
                    new AccessAuditMetadata("ChangeUnitStatus", SocietyManagementPolicy.Flat));
            });
        societies.MapGet("/{societyId:guid}/my-flats", ListMyFlats)
            .WithMetadata(new AccessAuditMetadata("Read", BillingResourcePolicy.MyFlat));

        var memberships = societies.MapGroup("/{societyId:guid}/memberships");
        memberships.MapGet("", ListMemberships).WithMetadata(
            new AccessAuditMetadata("Read", SocietyManagementPolicy.Membership));
        memberships.MapPost("", AssignMembership).WithMetadata(
            new AccessAuditMetadata("Create", SocietyManagementPolicy.Membership));
        memberships.MapPatch("/{membershipId:guid}", UpdateMembership).WithMetadata(
            new AccessAuditMetadata("Update", SocietyManagementPolicy.Membership));

        var permissions = societies.MapGroup("/{societyId:guid}/permissions");
        permissions.MapGet("", ListPermissions).WithMetadata(
            new AccessAuditMetadata("Read", SocietyManagementPolicy.Permission));
        permissions.MapPut("", ReplacePermissions).WithMetadata(
            new AccessAuditMetadata("Update", SocietyManagementPolicy.Permission));
    }

    private static async Task<IResult> PlatformDashboard(
        HttpContext context,
        UserManager<IdentityUser> users,
        SocietyDbContext db,
        CancellationToken cancellationToken)
    {
        var actorId = ActorId(context);
        var user = await users.FindByIdAsync(actorId);
        if (user is null || !await users.IsInRoleAsync(user, SocietyRoleNames.PlatformAdministrator))
            return await Denied(context, actorId, "Read", "PlatformDashboard");

        var result = new
        {
            totalSocieties = await db.Societies.CountAsync(cancellationToken),
            totalUsers = await users.Users.CountAsync(cancellationToken)
        };
        await AccessAudit.RecordAsync(
            context, actorId, "Read", "PlatformDashboard", AuditOutcome.Allowed);
        return Results.Ok(result);
    }

    private static async Task<IResult> ListMyFlats(
        Guid societyId,
        HttpContext context,
        SocietyAuthorization authorization,
        SocietyDbContext db,
        CancellationToken cancellationToken)
    {
        var actorId = ActorId(context);
        var request = new SocietyAuthorizationRequest(
            actorId, societyId, BillingResourcePolicy.MyFlat, "Read", societyId);
        if (!await authorization.IsAllowedAsync(request, cancellationToken))
            return await Denied(context, actorId, "Read", BillingResourcePolicy.MyFlat, societyId);

        var today = CivilDate.FromDateTime(
            DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5.5)).DateTime);
        var items = await (
            from resident in db.Residents.AsNoTracking()
            join assignment in db.HouseholdAssignments.AsNoTracking()
                on resident.Id equals assignment.PersonProfileId
            join flat in db.Flats.AsNoTracking()
                on assignment.FlatId equals flat.Id
            where resident.SocietyId == societyId &&
                resident.UserId == actorId &&
                resident.Status == ResidentStatus.Active &&
                assignment.SocietyId == societyId &&
                assignment.AccountId == actorId &&
                assignment.EffectiveFrom <= today &&
                (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= today) &&
                flat.SocietyId == societyId
            orderby flat.Identifier, flat.Id
            select new
            {
                flat.Id,
                flat.Identifier,
                flat.Type,
                flat.Area,
                OccupancyStatus = flat.OccupancyStatus.ToString(),
                OwnershipFrom = assignment.EffectiveFrom,
                OwnershipUntil = assignment.EffectiveUntil
            }).Distinct().ToListAsync(cancellationToken);

        await AccessAudit.RecordAsync(
            context, actorId, "Read", BillingResourcePolicy.MyFlat,
            AuditOutcome.Allowed, societyId, societyId);
        return Results.Ok(new { items, page = 1, pageSize = items.Count, total = items.Count });
    }

    private static async Task<IResult> ListUserOptions(
        Guid societyId,
        int? page,
        int? pageSize,
        string? role,
        HttpContext context,
        UserManager<IdentityUser> users,
        SocietyDbContext db,
        SocietyAuthorization authorization,
        CancellationToken cancellationToken)
    {
        if (!await authorization.IsAllowedAsync(
                new SocietyAuthorizationRequest(
                    ActorId(context), societyId, SocietyManagementPolicy.Membership, "Create", societyId),
                cancellationToken))
            return await Denied(context, ActorId(context), "List", SocietyManagementPolicy.Membership,
                societyId);

        var currentPage = page ?? 1;
        var currentPageSize = pageSize ?? 100;
        if (currentPage < 1 || currentPageSize is < 1 or > 100)
            return await Invalid(
                context, ActorId(context), "List", SocietyManagementPolicy.Membership,
                "Invalid pagination.", societyId);

        var actorId = ActorId(context);
        var eligible = users.Users.AsNoTracking()
            .Where(item => item.Id != actorId &&
                (item.Email != null || item.UserName != null))
            .OrderBy(item => item.Email ?? item.UserName)
            .ThenBy(item => item.Id)
            .ToList();
        if (!string.IsNullOrWhiteSpace(role))
        {
            if (!SocietyRoleNames.Assignable.Contains(role))
                return await Invalid(
                    context, actorId, "List", SocietyManagementPolicy.Membership,
                    "Invalid role filter.", societyId);
            var today = CivilDate.FromDateTime(
                DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5.5)).DateTime);
            var roleUserIds = await (
                from membership in db.SocietyMemberships.AsNoTracking()
                join assignment in db.SocietyRoleAssignments.AsNoTracking()
                    on membership.Id equals assignment.MembershipId
                where membership.SocietyId == societyId &&
                    membership.Status == SocietyMembershipStatus.Active &&
                    assignment.Role == role &&
                    assignment.EffectiveFrom <= today &&
                    (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= today)
                select membership.UserId).Distinct().ToListAsync(cancellationToken);
            var allowed = roleUserIds.ToHashSet(StringComparer.Ordinal);
            eligible = eligible.Where(item => allowed.Contains(item.Id)).ToList();
        }
        var offset = ((long)currentPage - 1) * currentPageSize;
        var items = eligible
            .Skip((int)Math.Min(offset, int.MaxValue))
            .Take(currentPageSize)
            .Select(item => new UserOptionRecord(item.Id, item.UserName!, item.Email))
            .ToList();
        await AccessAudit.RecordAsync(
            context, actorId, "List", SocietyManagementPolicy.Membership,
            AuditOutcome.Allowed, societyId, societyId);
        return Results.Ok(new
        {
            items,
            page = currentPage,
            pageSize = currentPageSize,
            total = eligible.Count
        });
    }

    private static void MapResource(
        RouteGroupBuilder group, string path, string resource, Action<RouteGroupBuilder> map)
    {
        var resourceGroup = group.MapGroup($"/{{societyId:guid}}/{path}");
        map(resourceGroup);
    }

    private static async Task<IResult> Register(
        SocietyRegistration request, HttpContext context,
        UserManager<IdentityUser> users, ISocietyService service, CancellationToken cancellationToken)
    {
        var actorId = ActorId(context);
        var user = await users.FindByIdAsync(actorId);
        if (user is null || !await users.IsInRoleAsync(user, SocietyRoleNames.PlatformAdministrator))
            return await Denied(context, actorId, "Register", "Society");

        try
        {
            var created = await service.RegisterAsync(actorId, request, cancellationToken);
            AccessAudit.MarkRecorded(context);
            return Results.Created($"/api/v1/societies/{created.Id}", created);
        }
        catch (SocietyValidationException exception)
        {
            return await Invalid(context, actorId, "Register", "Society", exception.Message);
        }
    }

    private static async Task<IResult> ListRegistered(
        int? page, int? pageSize, HttpContext context, UserManager<IdentityUser> users,
        ISocietyService service, CancellationToken cancellationToken)
    {
        var actorId = ActorId(context);
        var user = await users.FindByIdAsync(actorId);
        if (user is null || !await users.IsInRoleAsync(user, SocietyRoleNames.PlatformAdministrator))
            return await Denied(context, actorId, "List", "Society");
        try
        {
            var result = await service.ListRegisteredAsync(
                page ?? 1, pageSize ?? 20, cancellationToken);
            await AccessAudit.RecordAsync(
                context, actorId, "List", "Society", AuditOutcome.Allowed);
            return Results.Ok(result);
        }
        catch (SocietyValidationException exception)
        {
            return await Invalid(context, actorId, "List", "Society", exception.Message);
        }
    }

    private static async Task<IResult> CreateInitialAdministrator(
        Guid societyId, InitialAdministratorRequest request, HttpContext context,
        UserManager<IdentityUser> users, ISocietyService service, CancellationToken cancellationToken)
    {
        var actorId = ActorId(context);
        var user = await users.FindByIdAsync(actorId);
        if (user is null || !await users.IsInRoleAsync(user, SocietyRoleNames.PlatformAdministrator))
            return await Denied(
                context, actorId, "Create", "InitialSocietyAdministrator", societyId);
        try
        {
            var created = await service.CreateInitialAdministratorAsync(
                actorId, context.TraceIdentifier, societyId, request.Email,
                request.Password, cancellationToken);
            AccessAudit.MarkRecorded(context);
            return Results.Created(
                $"/api/v1/societies/{societyId}/memberships/{created.MembershipId}", created);
        }
        catch (SocietyValidationException exception)
        {
            return await Invalid(context, actorId, "Create", "InitialSocietyAdministrator",
                exception.Message, societyId);
        }
    }

    private static async Task<IResult> CreateUser(
        Guid societyId, CreateSocietyUserRequest request, HttpContext context,
        SocietyAuthorization authorization, ISocietyService service,
        CancellationToken cancellationToken)
    {
        const string action = "Create";
        if (!await Authorize(
                context,
                societyId,
                SocietyManagementPolicy.Membership,
                action,
                authorization,
                cancellationToken))
        {
            return await Denied(
                context,
                ActorId(context),
                action,
                SocietyManagementPolicy.Membership,
                societyId);
        }

        try
        {
            var created = await service.CreateUserAsync(
                ActorId(context),
                context.TraceIdentifier,
                societyId,
                new SocietyUserCreation(
                    request.Username,
                    request.Email,
                    request.Role,
                    request.EffectiveFrom,
                    request.EffectiveUntil),
                cancellationToken);
            AccessAudit.MarkRecorded(context);
            return Results.Created(
                $"/api/v1/societies/{societyId}/memberships/{created.MembershipId}",
                created);
        }
        catch (SocietyValidationException exception)
        {
            return await Invalid(
                context,
                ActorId(context),
                action,
                SocietyManagementPolicy.Membership,
                exception.Message,
                societyId);
        }
    }

    private static Task<IResult> ListBuildings(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, ISocietyService service, CancellationToken cancellationToken) =>
        List(context, societyId, SocietyManagementPolicy.Building,
            () => service.ListBuildingsAsync(societyId, page ?? 1, pageSize ?? 20, cancellationToken),
            authorization, cancellationToken);

    private static Task<IResult> CreateBuilding(
        Guid societyId, NameRequest request, HttpContext context, SocietyAuthorization authorization,
        ISocietyService service, CancellationToken cancellationToken) =>
        Create(context, societyId, SocietyManagementPolicy.Building,
            () => service.CreateBuildingAsync(
                ActorId(context), context.TraceIdentifier, societyId, request.Name, cancellationToken),
            authorization, cancellationToken);

    private static Task<IResult> ListWings(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, ISocietyService service, CancellationToken cancellationToken) =>
        List(context, societyId, SocietyManagementPolicy.Wing,
            () => service.ListWingsAsync(societyId, page ?? 1, pageSize ?? 20, cancellationToken),
            authorization, cancellationToken);

    private static Task<IResult> CreateWing(
        Guid societyId, WingRequest request, HttpContext context, SocietyAuthorization authorization,
        ISocietyService service, CancellationToken cancellationToken) =>
        Create(context, societyId, SocietyManagementPolicy.Wing,
            () => service.CreateWingAsync(
                ActorId(context), context.TraceIdentifier, societyId, request.BuildingId, request.Name,
                cancellationToken),
            authorization, cancellationToken);

    private static Task<IResult> ListFloors(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, ISocietyService service, CancellationToken cancellationToken) =>
        List(context, societyId, SocietyManagementPolicy.Floor,
            () => service.ListFloorsAsync(societyId, page ?? 1, pageSize ?? 20, cancellationToken),
            authorization, cancellationToken);

    private static Task<IResult> CreateFloor(
        Guid societyId, FloorRequest request, HttpContext context, SocietyAuthorization authorization,
        ISocietyService service, CancellationToken cancellationToken) =>
        Create(context, societyId, SocietyManagementPolicy.Floor,
            () => service.CreateFloorAsync(
                ActorId(context), context.TraceIdentifier, societyId, request.WingId, request.Name,
                cancellationToken),
            authorization, cancellationToken);

    private static Task<IResult> ListFlats(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, ISocietyService service, CancellationToken cancellationToken) =>
        List(context, societyId, SocietyManagementPolicy.Flat,
            () => service.ListFlatsAsync(societyId, page ?? 1, pageSize ?? 20, cancellationToken),
            authorization, cancellationToken);

    private static Task<IResult> CreateFlat(
        Guid societyId, FlatRequest request, HttpContext context, SocietyAuthorization authorization,
        ISocietyService service, CancellationToken cancellationToken) =>
        Create(context, societyId, SocietyManagementPolicy.Flat,
            () => service.CreateFlatAsync(
                ActorId(context), context.TraceIdentifier, societyId, request.FloorId, request.Identifier,
                request.Type, request.Area, request.ParkingCount, request.UsesSharedParking,
                request.OccupancyStatus, cancellationToken),
            authorization, cancellationToken);

    private static async Task<IResult> ReadFlat(
        Guid societyId, Guid flatId, HttpContext context, SocietyAuthorization authorization,
        ISocietyService service, CancellationToken cancellationToken)
    {
        if (!await Authorize(context, societyId, SocietyManagementPolicy.Flat, "Read",
                authorization, cancellationToken, flatId))
            return await Denied(context, ActorId(context), "Read", SocietyManagementPolicy.Flat, societyId, flatId);
        var flat = await service.GetFlatAsync(societyId, flatId, cancellationToken);
        if (flat is null)
            return await Denied(context, ActorId(context), "Read", SocietyManagementPolicy.Flat, societyId, flatId);
        await AccessAudit.RecordAsync(
            context, ActorId(context), "Read", SocietyManagementPolicy.Flat,
            AuditOutcome.Allowed, societyId, flatId);
        return Results.Ok(flat);
    }

    private static async Task<IResult> UpdateFlat(
        Guid societyId, Guid flatId, FlatRequest request, HttpContext context,
        SocietyAuthorization authorization, ISocietyService service, CancellationToken cancellationToken)
    {
        if (!await Authorize(context, societyId, SocietyManagementPolicy.Flat, "Update",
                authorization, cancellationToken, flatId))
            return await Denied(context, ActorId(context), "Update", SocietyManagementPolicy.Flat, societyId, flatId);
        try
        {
            var flat = await service.UpdateFlatAsync(
                ActorId(context), context.TraceIdentifier, societyId, flatId, request.FloorId,
                request.Identifier, request.Type, request.Area, request.ParkingCount,
                request.UsesSharedParking, request.OccupancyStatus, cancellationToken);
            if (flat is null)
                return await Denied(
                    context, ActorId(context), "Update", SocietyManagementPolicy.Flat, societyId, flatId);
            AccessAudit.MarkRecorded(context);
            return Results.Ok(flat);
        }
        catch (SocietyValidationException exception)
        {
            return await Invalid(context, ActorId(context), "Update", SocietyManagementPolicy.Flat,
                exception.Message, societyId, flatId);
        }
    }

    private static async Task<IResult> UpdateFlatStatus(
        Guid societyId,
        Guid flatId,
        FlatStatusRequest request,
        HttpContext context,
        SocietyAuthorization authorization,
        ISocietyService service,
        CancellationToken cancellationToken)
    {
        if (!await Authorize(
                context,
                societyId,
                SocietyManagementPolicy.Flat,
                "Update",
                authorization,
                cancellationToken,
                flatId))
        {
            return await Denied(
                context,
                ActorId(context),
                "ChangeUnitStatus",
                SocietyManagementPolicy.Flat,
                societyId,
                flatId);
        }
        try
        {
            var flat = await service.UpdateFlatStatusAsync(
                ActorId(context),
                context.TraceIdentifier,
                societyId,
                flatId,
                request.Status,
                request.Reason,
                cancellationToken);
            AccessAudit.MarkRecorded(context);
            return Results.Ok(flat);
        }
        catch (SocietyValidationException exception)
        {
            return await Invalid(
                context,
                ActorId(context),
                "ChangeUnitStatus",
                SocietyManagementPolicy.Flat,
                exception.Message,
                societyId,
                flatId);
        }
    }

    private static Task<IResult> ListMemberships(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, ISocietyService service, CancellationToken cancellationToken) =>
        List(context, societyId, SocietyManagementPolicy.Membership,
            () => service.ListMembershipsAsync(societyId, page ?? 1, pageSize ?? 20, cancellationToken),
            authorization, cancellationToken);

    private static async Task<IResult> AssignMembership(
        Guid societyId, MembershipRequest request, HttpContext context,
        SocietyAuthorization authorization, ISocietyService service, CancellationToken cancellationToken)
    {
        var action = "Create";
        if (!await Authorize(context, societyId, SocietyManagementPolicy.Membership, action,
                authorization, cancellationToken))
            return await Denied(context, ActorId(context), action, SocietyManagementPolicy.Membership, societyId);
        try
        {
            var created = await service.AssignMembershipAsync(
                ActorId(context), context.TraceIdentifier, societyId, request.UserId, request.Role,
                request.EffectiveFrom, request.EffectiveUntil, cancellationToken);
            AccessAudit.MarkRecorded(context);
            return Results.Created(
                $"/api/v1/societies/{societyId}/memberships/{created.MembershipId}", created);
        }
        catch (SocietyValidationException exception)
        {
            return await Invalid(context, ActorId(context), action, SocietyManagementPolicy.Membership,
                exception.Message, societyId);
        }
    }

    private static async Task<IResult> UpdateMembership(
        Guid societyId,
        Guid membershipId,
        MembershipUpdateRequest request,
        HttpContext context,
        SocietyAuthorization authorization,
        ISocietyService service,
        CancellationToken cancellationToken)
    {
        if (!await Authorize(
                context,
                societyId,
                SocietyManagementPolicy.Membership,
                "Update",
                authorization,
                cancellationToken,
                membershipId))
        {
            return await Denied(
                context,
                ActorId(context),
                "Update",
                SocietyManagementPolicy.Membership,
                societyId,
                membershipId);
        }
        try
        {
            var result = await service.UpdateMembershipAsync(
                ActorId(context),
                context.TraceIdentifier,
                societyId,
                membershipId,
                request.Role,
                request.EffectiveFrom,
                request.EffectiveUntil,
                cancellationToken);
            AccessAudit.MarkRecorded(context);
            return Results.Ok(result);
        }
        catch (SocietyValidationException exception)
        {
            return await Invalid(
                context,
                ActorId(context),
                "Update",
                SocietyManagementPolicy.Membership,
                exception.Message,
                societyId,
                membershipId);
        }
    }

    private static Task<IResult> ListPermissions(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, ISocietyService service, CancellationToken cancellationToken) =>
        List(context, societyId, SocietyManagementPolicy.Permission,
            () => service.ListPermissionsAsync(societyId, page ?? 1, pageSize ?? 20, cancellationToken),
            authorization, cancellationToken);

    private static async Task<IResult> ReplacePermissions(
        Guid societyId, PermissionRequest request, HttpContext context,
        SocietyAuthorization authorization, ISocietyService service, CancellationToken cancellationToken)
    {
        var action = "Update";
        if (!await Authorize(context, societyId, SocietyManagementPolicy.Permission, action,
                authorization, cancellationToken))
            return await Denied(context, ActorId(context), action, SocietyManagementPolicy.Permission, societyId);
        try
        {
            await service.ReplacePermissionsAsync(
                ActorId(context), context.TraceIdentifier, societyId, request.Items, cancellationToken);
            AccessAudit.MarkRecorded(context);
            return Results.NoContent();
        }
        catch (SocietyValidationException exception)
        {
            return await Invalid(context, ActorId(context), action, SocietyManagementPolicy.Permission,
                exception.Message, societyId);
        }
    }

    private static async Task<IResult> List<T>(
        HttpContext context, Guid societyId, string resource, Func<Task<T>> operation,
        SocietyAuthorization authorization, CancellationToken cancellationToken)
    {
        if (!await Authorize(context, societyId, resource, "Read", authorization, cancellationToken))
            return await Denied(context, ActorId(context), "Read", resource, societyId);
        try
        {
            var result = await operation();
            await AccessAudit.RecordAsync(
                context, ActorId(context), "Read", resource, AuditOutcome.Allowed, societyId, societyId);
            return Results.Ok(result);
        }
        catch (SocietyValidationException exception)
        {
            return await Invalid(context, ActorId(context), "Read", resource, exception.Message, societyId);
        }
    }

    private static async Task<IResult> Create<T>(
        HttpContext context, Guid societyId, string resource, Func<Task<T>> operation,
        SocietyAuthorization authorization, CancellationToken cancellationToken)
    {
        if (!await Authorize(context, societyId, resource, "Create", authorization, cancellationToken))
            return await Denied(context, ActorId(context), "Create", resource, societyId);
        try
        {
            var result = await operation();
            AccessAudit.MarkRecorded(context);
            return Results.Created($"/api/v1/societies/{societyId}/{resource.ToLowerInvariant()}", result);
        }
        catch (SocietyValidationException exception)
        {
            return await Invalid(context, ActorId(context), "Create", resource, exception.Message, societyId);
        }
    }

    private static Task<bool> Authorize(
        HttpContext context, Guid societyId, string resource, string action,
        SocietyAuthorization authorization, CancellationToken cancellationToken, Guid? resourceId = null) =>
        authorization.IsAllowedAsync(
            new SocietyAuthorizationRequest(
                ActorId(context), societyId, resource, action, resourceId ?? societyId), cancellationToken);

    private static async Task<IResult> Denied(
        HttpContext context, string actorId, string action, string resource,
        Guid? societyId = null, Guid? resourceId = null)
    {
        await AccessAudit.RecordAsync(
            context, actorId, action, resource, AuditOutcome.Denied, societyId, resourceId ?? societyId);
        return Results.NotFound();
    }

    private static async Task<IResult> Invalid(
        HttpContext context, string actorId, string action, string resource, string message,
        Guid? societyId = null, Guid? resourceId = null)
    {
        await AccessAudit.RecordAsync(
            context, actorId, action, resource, AuditOutcome.Denied, societyId, resourceId ?? societyId);
        return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid request.", detail: message);
    }

    private static string ActorId(HttpContext context) =>
        context.User.FindFirstValue("sub") ??
        throw new InvalidOperationException("An authenticated actor is required.");
}

public sealed record NameRequest(string Name);
public sealed record WingRequest(Guid BuildingId, string Name);
public sealed record FloorRequest(Guid WingId, string Name);
public sealed record FlatRequest(
    Guid FloorId, string Identifier, string Type, decimal Area, int ParkingCount, bool UsesSharedParking,
    string OccupancyStatus);
public sealed record FlatStatusRequest(string Status, string Reason);
public sealed record MembershipRequest(
    string UserId, string Role, CivilDate EffectiveFrom, CivilDate? EffectiveUntil);
public sealed record MembershipUpdateRequest(
    string Role, CivilDate EffectiveFrom, CivilDate? EffectiveUntil);
public sealed record PermissionRequest(IReadOnlyList<PermissionRecord> Items);
public sealed record InitialAdministratorRequest(string Email, string Password);
public sealed record CreateSocietyUserRequest(
    string Username,
    string? Email,
    string Role,
    CivilDate EffectiveFrom,
    CivilDate? EffectiveUntil);

public sealed record UserOptionRecord(string Id, string Username, string? Email = null);
