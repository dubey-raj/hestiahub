using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Societies;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;
using SmartSociety.Infrastructure.Security;

namespace SmartSociety.Infrastructure.Societies;

public sealed class SocietyService(
    SocietyDbContext db, UserManager<IdentityUser> users, IAuditWriter audit, TimeProvider timeProvider)
    : ISocietyService
{
    public async Task<SocietyCreated> RegisterAsync(
        string actorId, SocietyRegistration request, CancellationToken cancellationToken)
    {
        ValidateText(request.Name, nameof(request.Name), 200);
        ValidateText(request.Address, nameof(request.Address), 1000);
        ValidateText(request.FinancialYearDefinition, nameof(request.FinancialYearDefinition), 100);
        var society = new Society
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Address = request.Address.Trim(),
            FinancialYearDefinition = request.FinancialYearDefinition.Trim(),
            Status = "Active"
        };
        db.Societies.Add(society);
        await StageAndSave(actorId, null, "Register", "Society", society.Id, AuditOutcome.Succeeded,
            cancellationToken);
        return new SocietyCreated(society.Id, society.Name);
    }

    public Task<SocietyPage<SocietyCreated>> ListRegisteredAsync(
        int page, int pageSize, CancellationToken cancellationToken) =>
        PageAsync(
            db.Societies.AsNoTracking().OrderBy(item => item.Name).ThenBy(item => item.Id)
                .Select(item => new SocietyCreated(item.Id, item.Name)),
            page, pageSize, cancellationToken);

    public async Task<InitialAdministratorCreated> CreateInitialAdministratorAsync(
        string actorId, string traceId, Guid societyId, string email, string password,
        CancellationToken cancellationToken)
    {
        ValidateText(email, nameof(email), 256);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        await RequireSociety(societyId, cancellationToken);
        if (await db.SocietyRoleAssignments.AnyAsync(
                assignment => assignment.Role == SocietyRoleNames.SocietyAdministrator &&
                    db.SocietyMemberships.Any(membership =>
                        membership.Id == assignment.MembershipId && membership.SocietyId == societyId),
                cancellationToken))
        {
            throw new SocietyValidationException(
                "The society already has a society administrator. Add later users through memberships.");
        }
        if (await users.FindByEmailAsync(email.Trim()) is not null)
            throw new SocietyValidationException("An account with this email already exists.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = new IdentityUser
        {
            UserName = email.Trim(), Email = email.Trim(), LockoutEnabled = true
        };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
            throw new SocietyValidationException(
                "The password or account details are invalid: " +
                string.Join("; ", created.Errors.Select(error => error.Description)));

        var membership = new SocietyMembership
        {
            Id = Guid.NewGuid(), SocietyId = societyId, UserId = user.Id,
            Status = SocietyMembershipStatus.Active
        };
        db.SocietyMemberships.Add(membership);
        db.SocietyRoleAssignments.Add(new SocietyRoleAssignment
        {
            Id = Guid.NewGuid(),
            MembershipId = membership.Id,
            Role = SocietyRoleNames.SocietyAdministrator,
            EffectiveFrom = DateOnly.FromDateTime(
                timeProvider.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime)
        });
        var defaults = DefaultSocietyPermissions(societyId).ToList();
        var existing = await db.RolePermissions.Where(item => item.SocietyId == societyId)
            .Select(item => new { item.Role, item.Resource, item.Action }).ToListAsync(cancellationToken);
        db.RolePermissions.AddRange(defaults.Where(candidate =>
            !existing.Any(item => item.Role == candidate.Role &&
                item.Resource == candidate.Resource && item.Action == candidate.Action)));
        await StageAndSave(actorId, traceId, "Create", "InitialSocietyAdministrator", membership.Id,
            AuditOutcome.Succeeded, cancellationToken, societyId);
        await transaction.CommitAsync(cancellationToken);
        return new InitialAdministratorCreated(user.Id, user.Email!, membership.Id);
    }

    public async Task<SocietyUserCreated> CreateUserAsync(
        string actorId,
        string traceId,
        Guid societyId,
        SocietyUserCreation request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateText(request.Email, nameof(request.Email), 256);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Password);
        if (!SocietyRoleNames.Assignable.Contains(request.Role))
            throw new SocietyValidationException("The role cannot be assigned as a society role.");
        if (request.EffectiveUntil is not null &&
            request.EffectiveUntil < request.EffectiveFrom)
        {
            throw new SocietyValidationException(
                "The role end date cannot precede its start date.");
        }

        await RequireSociety(societyId, cancellationToken);
        var email = request.Email.Trim();
        var existingUser = await users.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            if (existingUser.Id == actorId)
                throw new SocietyValidationException(
                    "A user cannot assign or change their own society role.");
            throw new SocietyValidationException("An account with this email already exists.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        try
        {
            await RequireActorCanCreateUserAsync(actorId, societyId, cancellationToken);
            var user = new IdentityUser
            {
                UserName = email,
                Email = email,
                LockoutEnabled = true
            };
            IdentityResult created;
            try
            {
                created = await users.CreateAsync(user, request.Password);
            }
            catch (DbUpdateException)
            {
                throw new SocietyValidationException(
                    "An account with this email already exists.");
            }
            if (!created.Succeeded)
            {
                throw new SocietyValidationException(
                    "The password or account details are invalid: " +
                    string.Join("; ", created.Errors.Select(error => error.Description)));
            }
            if (user.Id == actorId)
                throw new SocietyValidationException(
                    "A user cannot assign or change their own society role.");

            var membership = new SocietyMembership
            {
                Id = Guid.NewGuid(),
                SocietyId = societyId,
                UserId = user.Id,
                Status = SocietyMembershipStatus.Active
            };
            db.SocietyMemberships.Add(membership);
            db.SocietyRoleAssignments.Add(new SocietyRoleAssignment
            {
                Id = Guid.NewGuid(),
                MembershipId = membership.Id,
                Role = request.Role,
                EffectiveFrom = request.EffectiveFrom,
                EffectiveUntil = request.EffectiveUntil
            });
            await StageAndSave(
                actorId,
                traceId,
                "Create",
                SocietyManagementPolicy.Membership,
                membership.Id,
                AuditOutcome.Succeeded,
                cancellationToken,
                societyId);
            await transaction.CommitAsync(cancellationToken);
            return new SocietyUserCreated(
                user.Id,
                membership.Id,
                request.Role,
                membership.Status.ToString(),
                request.EffectiveFrom,
                request.EffectiveUntil);
        }
        catch
        {
            try
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
            throw;
        }
    }

    private async Task RequireActorCanCreateUserAsync(
        string actorId,
        Guid societyId,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(
            timeProvider.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime);
        var allowed =
            from membership in db.SocietyMemberships.AsNoTracking()
            join assignment in db.SocietyRoleAssignments.AsNoTracking()
                on membership.Id equals assignment.MembershipId
            join permission in db.RolePermissions.AsNoTracking()
                on new { membership.SocietyId, assignment.Role }
                equals new { permission.SocietyId, permission.Role }
            where membership.SocietyId == societyId &&
                  membership.UserId == actorId &&
                  membership.Status == SocietyMembershipStatus.Active &&
                  assignment.Role == SocietyRoleNames.SocietyAdministrator &&
                  assignment.EffectiveFrom <= today &&
                  (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= today) &&
                  permission.Resource == SocietyManagementPolicy.Membership &&
                  permission.Action == "Create"
            select membership.Id;

        if (!await allowed.AnyAsync(cancellationToken))
            throw new SocietyValidationException(
                "An active, effective society administrator grant is required.");
    }

    public Task<SocietyPage<NamedRecord>> ListBuildingsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken) =>
        PageAsync(
            db.Buildings.AsNoTracking().Where(item => item.SocietyId == societyId)
                .OrderBy(item => item.Name).ThenBy(item => item.Id)
                .Select(item => new NamedRecord(item.Id, item.Name)),
            page, pageSize, cancellationToken);

    public async Task<NamedRecord> CreateBuildingAsync(
        string actorId, string traceId, Guid societyId, string name, CancellationToken cancellationToken)
    {
        ValidateText(name, nameof(name), 200);
        await RequireSociety(societyId, cancellationToken);
        var item = new Building { Id = Guid.NewGuid(), SocietyId = societyId, Name = name.Trim() };
        db.Buildings.Add(item);
        await StageAndSave(actorId, traceId, "Create", "Building", item.Id, AuditOutcome.Succeeded,
            cancellationToken, societyId);
        return new NamedRecord(item.Id, item.Name);
    }

    public Task<SocietyPage<WingRecord>> ListWingsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken) =>
        PageAsync(
            db.Wings.AsNoTracking().Where(item => item.SocietyId == societyId)
                .OrderBy(item => item.Name).ThenBy(item => item.Id)
                .Select(item => new WingRecord(item.Id, item.BuildingId, item.Name)),
            page, pageSize, cancellationToken);

    public async Task<WingRecord> CreateWingAsync(
        string actorId, string traceId, Guid societyId, Guid buildingId, string name,
        CancellationToken cancellationToken)
    {
        ValidateText(name, nameof(name), 200);
        if (!await db.Buildings.AnyAsync(item =>
                item.Id == buildingId && item.SocietyId == societyId, cancellationToken))
            throw new SocietyValidationException("The building does not belong to this society.");
        var item = new Wing
        {
            Id = Guid.NewGuid(), SocietyId = societyId, BuildingId = buildingId, Name = name.Trim()
        };
        db.Wings.Add(item);
        await StageAndSave(actorId, traceId, "Create", "Wing", item.Id, AuditOutcome.Succeeded,
            cancellationToken, societyId);
        return new WingRecord(item.Id, item.BuildingId, item.Name);
    }

    public Task<SocietyPage<FloorRecord>> ListFloorsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken) =>
        PageAsync(
            db.Floors.AsNoTracking().Where(item => item.SocietyId == societyId)
                .OrderBy(item => item.Name).ThenBy(item => item.Id)
                .Select(item => new FloorRecord(item.Id, item.WingId, item.Name)),
            page, pageSize, cancellationToken);

    public async Task<FloorRecord> CreateFloorAsync(
        string actorId, string traceId, Guid societyId, Guid wingId, string name,
        CancellationToken cancellationToken)
    {
        ValidateText(name, nameof(name), 200);
        if (!await db.Wings.AnyAsync(item =>
                item.Id == wingId && item.SocietyId == societyId, cancellationToken))
            throw new SocietyValidationException("The wing does not belong to this society.");
        var item = new Floor
        {
            Id = Guid.NewGuid(), SocietyId = societyId, WingId = wingId, Name = name.Trim()
        };
        db.Floors.Add(item);
        await StageAndSave(actorId, traceId, "Create", "Floor", item.Id, AuditOutcome.Succeeded,
            cancellationToken, societyId);
        return new FloorRecord(item.Id, item.WingId, item.Name);
    }

    public Task<SocietyPage<FlatRecord>> ListFlatsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken) =>
        PageAsync(
            db.Flats.AsNoTracking().Where(item => item.SocietyId == societyId)
                .OrderBy(item => item.Identifier).ThenBy(item => item.Id)
                .Select(item => new FlatRecord(
                    item.Id, item.FloorId, item.Identifier, item.Type, item.Area,
                    item.ParkingCount, item.UsesSharedParking, item.OccupancyStatus.ToString())),
            page, pageSize, cancellationToken);

    public async Task<FlatRecord> CreateFlatAsync(
        string actorId, string traceId, Guid societyId, Guid floorId, string identifier, string type,
        decimal area, int parkingCount, bool usesSharedParking, string occupancyStatus,
        CancellationToken cancellationToken)
    {
        ValidateText(identifier, nameof(identifier), 100);
        ValidateText(type, nameof(type), 100);
        if (area <= 0)
            throw new SocietyValidationException("Flat area must be greater than zero.");
        if (parkingCount < 0)
            throw new SocietyValidationException("Parking allocation cannot be negative.");
        if (!Enum.TryParse<FlatOccupancyStatus>(occupancyStatus, true, out var status) ||
            !Enum.IsDefined(status))
            throw new SocietyValidationException("The occupancy status is invalid.");
        if (!await db.Floors.AnyAsync(item =>
                item.Id == floorId && item.SocietyId == societyId, cancellationToken))
            throw new SocietyValidationException("The floor does not belong to this society.");
        var item = new Flat
        {
            Id = Guid.NewGuid(), SocietyId = societyId, FloorId = floorId,
            Identifier = identifier.Trim(), Type = type.Trim(), Area = decimal.Round(area, 2),
            ParkingCount = usesSharedParking ? Math.Max(1, parkingCount) : 0,
            UsesSharedParking = usesSharedParking, OccupancyStatus = status
        };
        db.Flats.Add(item);
        await StageAndSave(actorId, traceId, "Create", "Flat", item.Id, AuditOutcome.Succeeded,
            cancellationToken, societyId);
        return new FlatRecord(
            item.Id, item.FloorId, item.Identifier, item.Type, item.Area,
            item.ParkingCount, item.UsesSharedParking, item.OccupancyStatus.ToString());
    }

    public async Task<FlatRecord?> GetFlatAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken)
    {
        var item = await db.Flats.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == flatId && item.SocietyId == societyId, cancellationToken);
        return item is null
            ? null
            : new FlatRecord(
                item.Id, item.FloorId, item.Identifier, item.Type, item.Area,
                item.ParkingCount, item.UsesSharedParking, item.OccupancyStatus.ToString());
    }

    public async Task<FlatRecord?> UpdateFlatAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid floorId,
        string identifier, string type, decimal area, int parkingCount, bool usesSharedParking,
        string occupancyStatus, CancellationToken cancellationToken)
    {
        ValidateText(identifier, nameof(identifier), 100);
        ValidateText(type, nameof(type), 100);
        if (area <= 0)
            throw new SocietyValidationException("Flat area must be greater than zero.");
        if (parkingCount < 0)
            throw new SocietyValidationException("Parking allocation cannot be negative.");
        if (!Enum.TryParse<FlatOccupancyStatus>(occupancyStatus, true, out var status) ||
            !Enum.IsDefined(status))
            throw new SocietyValidationException("The occupancy status is invalid.");
        if (!await db.Floors.AnyAsync(item =>
                item.Id == floorId && item.SocietyId == societyId, cancellationToken))
            throw new SocietyValidationException("The floor does not belong to this society.");

        var item = await db.Flats.SingleOrDefaultAsync(
            item => item.Id == flatId && item.SocietyId == societyId, cancellationToken);
        if (item is null)
            return null;
        item.FloorId = floorId;
        item.Identifier = identifier.Trim();
        item.Type = type.Trim();
        item.Area = decimal.Round(area, 2);
        item.ParkingCount = usesSharedParking ? Math.Max(1, parkingCount) : 0;
        item.UsesSharedParking = usesSharedParking;
        item.OccupancyStatus = status;
        await StageAndSave(actorId, traceId, "Update", "Flat", item.Id, AuditOutcome.Succeeded,
            cancellationToken, societyId);
        return new FlatRecord(
            item.Id, item.FloorId, item.Identifier, item.Type, item.Area,
            item.ParkingCount, item.UsesSharedParking, item.OccupancyStatus.ToString());
    }

    public Task<SocietyPage<MembershipRecord>> ListMembershipsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken) =>
        PageAsync(
            from assignment in db.SocietyRoleAssignments.AsNoTracking()
            join membership in db.SocietyMemberships.AsNoTracking()
                on assignment.MembershipId equals membership.Id
            where membership.SocietyId == societyId
            orderby membership.UserId, assignment.Role
            select new MembershipRecord(
                membership.Id, membership.UserId, assignment.Role, membership.Status.ToString(),
                assignment.EffectiveFrom, assignment.EffectiveUntil),
            page, pageSize, cancellationToken);

    public async Task<MembershipRecord> AssignMembershipAsync(
        string actorId, string traceId, Guid societyId, string userId, string role,
        DateOnly effectiveFrom, DateOnly? effectiveUntil, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        if (!SocietyRoleNames.Assignable.Contains(role))
            throw new SocietyValidationException("The role cannot be assigned as a society role.");
        if (userId == actorId)
            throw new SocietyValidationException("A user cannot assign or change their own society role.");
        if (effectiveUntil is not null && effectiveUntil < effectiveFrom)
            throw new SocietyValidationException("The role end date cannot precede its start date.");
        if (await users.FindByIdAsync(userId) is null)
            throw new SocietyValidationException("The user account does not exist.");

        var membership = await db.SocietyMemberships.SingleOrDefaultAsync(item =>
            item.SocietyId == societyId && item.UserId == userId, cancellationToken);
        if (membership is null)
        {
            membership = new SocietyMembership
            {
                Id = Guid.NewGuid(), SocietyId = societyId, UserId = userId,
                Status = SocietyMembershipStatus.Active
            };
            db.SocietyMemberships.Add(membership);
        }
        else if (membership.Status != SocietyMembershipStatus.Active)
        {
            membership.Status = SocietyMembershipStatus.Active;
        }

        if (await db.SocietyRoleAssignments.AnyAsync(item =>
                item.MembershipId == membership.Id && item.Role == role &&
                item.EffectiveFrom == effectiveFrom, cancellationToken))
            throw new SocietyValidationException("This role assignment already exists.");

        var assignment = new SocietyRoleAssignment
        {
            Id = Guid.NewGuid(), MembershipId = membership.Id, Role = role,
            EffectiveFrom = effectiveFrom, EffectiveUntil = effectiveUntil
        };
        db.SocietyRoleAssignments.Add(assignment);
        await StageAndSave(actorId, traceId, "Assign", "SocietyMembership", membership.Id,
            AuditOutcome.Succeeded, cancellationToken, societyId);
        return new MembershipRecord(
            membership.Id, userId, role, membership.Status.ToString(), effectiveFrom, effectiveUntil);
    }

    public Task<SocietyPage<PermissionRecord>> ListPermissionsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken) =>
        PageAsync(
            db.RolePermissions.AsNoTracking().Where(item => item.SocietyId == societyId)
                .OrderBy(item => item.Role).ThenBy(item => item.Resource).ThenBy(item => item.Action)
                .Select(item => new PermissionRecord(item.Role, item.Resource, item.Action)),
            page, pageSize, cancellationToken);

    public async Task ReplacePermissionsAsync(
        string actorId, string traceId, Guid societyId,
        IReadOnlyList<PermissionRecord> permissions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        var unique = permissions
            .Select(item =>
            {
                if (!SocietyRoleNames.Assignable.Contains(item.Role))
                    throw new SocietyValidationException("The permission role is invalid.");
                ValidateText(item.Resource, nameof(item.Resource), 100);
                ValidateText(item.Action, nameof(item.Action), 50);
                return new PermissionRecord(item.Role, item.Resource.Trim(), item.Action.Trim());
            })
            .Distinct()
            .ToList();

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime);
        var actorGrants = await (
            from membership in db.SocietyMemberships
            join assignment in db.SocietyRoleAssignments on membership.Id equals assignment.MembershipId
            join permission in db.RolePermissions on new { membership.SocietyId, assignment.Role }
                equals new { permission.SocietyId, permission.Role }
            where membership.SocietyId == societyId && membership.UserId == actorId &&
                membership.Status == SocietyMembershipStatus.Active &&
                assignment.EffectiveFrom <= today &&
                (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= today)
            select new { permission.Resource, permission.Action }).ToListAsync(cancellationToken);
        var denied = unique.FirstOrDefault(item =>
            !actorGrants.Any(grant => grant.Resource == item.Resource && grant.Action == item.Action));
        if (denied is not null)
            throw new SocietyValidationException(
                "A society administrator cannot grant a permission they do not hold.");

        var existing = await db.RolePermissions.Where(item => item.SocietyId == societyId).ToListAsync(cancellationToken);
        var actorRoles = await (
            from membership in db.SocietyMemberships
            join assignment in db.SocietyRoleAssignments on membership.Id equals assignment.MembershipId
            where membership.SocietyId == societyId && membership.UserId == actorId &&
                membership.Status == SocietyMembershipStatus.Active &&
                assignment.EffectiveFrom <= today &&
                (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= today)
            select assignment.Role).Distinct().ToListAsync(cancellationToken);
        var expandedOwnRole = unique.FirstOrDefault(candidate =>
            actorRoles.Contains(candidate.Role) && !existing.Any(current =>
                current.Role == candidate.Role && current.Resource == candidate.Resource &&
                current.Action == candidate.Action));
        if (expandedOwnRole is not null)
            throw new SocietyValidationException("A user cannot expand a role they hold.");

        db.RolePermissions.RemoveRange(existing);
        db.RolePermissions.AddRange(unique.Select(item => new RolePermission
        {
            Id = Guid.NewGuid(), SocietyId = societyId, Role = item.Role,
            Resource = item.Resource, Action = item.Action
        }));
        await StageAndSave(actorId, traceId, "Update", "RolePermission", societyId,
            AuditOutcome.Succeeded, cancellationToken, societyId);
    }

    private static void ValidateText(string value, string name, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maxLength)
            throw new SocietyValidationException($"{name} is required and cannot exceed {maxLength} characters.");
    }

    private static IEnumerable<RolePermission> DefaultSocietyPermissions(Guid societyId)
    {
        var administratorActions = new (string Resource, string[] Actions)[]
        {
            ("SocietyProfile", ["Read", "Update"]),
            ("Building", ["Read", "Create"]),
            ("Wing", ["Read", "Create"]),
            ("Floor", ["Read", "Create"]),
            ("Flat", ["Read", "Create", "Update"]),
            ("SocietyMembership", ["Read", "Create"]),
            ("RolePermission", ["Read", "Update"])
            ,
            ("Resident", ["Read", "Create", "Update"]),
            ("FamilyMember", ["Read", "Create"]),
            ("Ownership", ["Read", "Create"]),
            ("Occupancy", ["Read", "Create"]),
            ("DirectoryVisibility", ["Read", "Update"]),
            ("Document", ["Read", "Create"]),
            ("ChargeRule", ["Read", "Create"]),
            ("BillingCycle", ["Read", "Create"]),
            ("Invoice", ["Read", "Create"]),
            ("Payment", ["Read"]),
            ("FlatBalance", ["Read"]),
            ("FinancialAdjustment", ["Read"]),
            ("Notification", ["Read"]),
            ("NotificationDeliveryFailure", ["Read"]),
            ("Dashboard", ["Read"]),
            ("Report", ["Read"])
        };
        var grants = new List<(string Role, string Resource, string Action)>();
        grants.AddRange(administratorActions.SelectMany(pair =>
            pair.Actions.Select(action => (SocietyRoleNames.SocietyAdministrator, pair.Resource, action))));
        grants.AddRange(new[]
        {
            (SocietyRoleNames.Treasurer, "Flat", "Read"),
            (SocietyRoleNames.Treasurer, "ChargeRule", "Read"),
            (SocietyRoleNames.Treasurer, "ChargeRule", "Create"),
            (SocietyRoleNames.Treasurer, "BillingCycle", "Read"),
            (SocietyRoleNames.Treasurer, "BillingCycle", "Create"),
            (SocietyRoleNames.Treasurer, "Invoice", "Read"),
            (SocietyRoleNames.Treasurer, "Invoice", "Create"),
            (SocietyRoleNames.Treasurer, "Payment", "Read"),
            (SocietyRoleNames.Treasurer, "Payment", "Create"),
            (SocietyRoleNames.Treasurer, "FlatBalance", "Read"),
            (SocietyRoleNames.Treasurer, "FinancialAdjustment", "Read"),
            (SocietyRoleNames.Treasurer, "FinancialAdjustment", "Create"),
            (SocietyRoleNames.Treasurer, "Notification", "Read"),
            (SocietyRoleNames.Treasurer, "Dashboard", "Read"),
            (SocietyRoleNames.Treasurer, "Report", "Read"),
            (SocietyRoleNames.FlatOwner, "Invoice", "Read"),
            (SocietyRoleNames.FlatOwner, "Payment", "Read"),
            (SocietyRoleNames.FlatOwner, "FlatBalance", "Read"),
            (SocietyRoleNames.FlatOwner, "MyFlat", "Read"),
            (SocietyRoleNames.FlatOwner, "Notification", "Read"),
            (SocietyRoleNames.FlatOwner, "Dashboard", "Read"),
            (SocietyRoleNames.Tenant, "Notification", "Read"),
            (SocietyRoleNames.CommitteeMember, "Notification", "Read"),
            (SocietyRoleNames.MaintenanceStaff, "Notification", "Read")
        });
        return grants.Select(grant => new RolePermission
        {
            Id = Guid.NewGuid(),
            SocietyId = societyId,
            Role = grant.Role,
            Resource = grant.Resource,
            Action = grant.Action
        });
    }

    private async Task RequireSociety(Guid societyId, CancellationToken cancellationToken)
    {
        if (!await db.Societies.AnyAsync(item => item.Id == societyId, cancellationToken))
            throw new SocietyValidationException("The society does not exist.");
    }

    private static async Task<SocietyPage<T>> PageAsync<T>(
        IQueryable<T> query, int page, int pageSize, CancellationToken cancellationToken)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            throw new SocietyValidationException("Invalid pagination.");
        var offset = ((long)page - 1) * pageSize;
        if (offset > int.MaxValue)
            throw new SocietyValidationException("The requested page is too large.");
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((int)offset).Take(pageSize).ToListAsync(cancellationToken);
        return new SocietyPage<T>(items, page, pageSize, total);
    }

    private async Task StageAndSave(
        string actorId, string? traceId, string action, string resourceType, Guid resourceId,
        AuditOutcome outcome, CancellationToken cancellationToken, Guid? societyId = null)
    {
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(), ActorId = actorId, SocietyId = societyId, Action = action,
            ResourceType = resourceType, ResourceId = resourceId, OccurredAt = timeProvider.GetUtcNow(),
            Outcome = outcome, TraceId = traceId
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}
