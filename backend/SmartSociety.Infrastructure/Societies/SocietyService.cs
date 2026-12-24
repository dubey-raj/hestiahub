using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Societies;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;
using SmartSociety.Infrastructure.Security;

namespace SmartSociety.Infrastructure.Societies;

public sealed class SocietyService(
    SocietyDbContext db, UserManager<IdentityUser> users, SmartSociety.Application.Auditing.IAuditWriter audit,
    IClock clock, SocietyWorkflows workflows)
    : ISocietyService
{
    public async Task<SocietyCreated> RegisterAsync(
        string actorId, SocietyRegistration request, CancellationToken cancellationToken)
    {
        request = workflows.NormalizeAndValidateRegistration(request);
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
        workflows.ValidateInitialAdministrator(email, password);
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
            EffectiveFrom = workflows.Today
        });
        var defaults = workflows.DefaultSocietyPermissions().Select(permission => new RolePermission
        {
            Id = Guid.NewGuid(), SocietyId = societyId, Role = permission.Role,
            Resource = permission.Resource, Action = permission.Action
        }).ToList();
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
        request = workflows.ValidateUserCreation(request, actorId);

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
        var today = workflows.Today;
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
                  EF.Functions.DataLength(permission.Resource) ==
                      EF.Functions.DataLength(SocietyManagementPolicy.Membership) &&
                  permission.Action == "Create" &&
                  EF.Functions.DataLength(permission.Action) == EF.Functions.DataLength("Create")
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
        workflows.ValidateText(name, nameof(name), 200);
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
        workflows.ValidateText(name, nameof(name), 200);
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
        workflows.ValidateText(name, nameof(name), 200);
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
        var input = workflows.ValidateFlat(
            identifier, type, area, parkingCount, usesSharedParking, occupancyStatus);
        if (!await db.Floors.AnyAsync(item =>
                item.Id == floorId && item.SocietyId == societyId, cancellationToken))
            throw new SocietyValidationException("The floor does not belong to this society.");
        var item = new Flat
        {
            Id = Guid.NewGuid(), SocietyId = societyId, FloorId = floorId,
            Identifier = input.Identifier, Type = input.Type, Area = input.Area,
            ParkingCount = input.ParkingCount, UsesSharedParking = input.UsesSharedParking,
            OccupancyStatus = input.OccupancyStatus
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
        var input = workflows.ValidateFlat(
            identifier, type, area, parkingCount, usesSharedParking, occupancyStatus);
        if (!await db.Floors.AnyAsync(item =>
                item.Id == floorId && item.SocietyId == societyId, cancellationToken))
            throw new SocietyValidationException("The floor does not belong to this society.");

        var item = await db.Flats.SingleOrDefaultAsync(
            item => item.Id == flatId && item.SocietyId == societyId, cancellationToken);
        if (item is null)
            return null;
        item.FloorId = floorId;
        item.Identifier = input.Identifier;
        item.Type = input.Type;
        item.Area = input.Area;
        item.ParkingCount = input.ParkingCount;
        item.UsesSharedParking = input.UsesSharedParking;
        item.OccupancyStatus = input.OccupancyStatus;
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
        CivilDate effectiveFrom, CivilDate? effectiveUntil, CancellationToken cancellationToken)
    {
        workflows.ValidateMembershipAssignment(
            actorId, userId, role, effectiveFrom, effectiveUntil);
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
        var today = workflows.Today;
        var actorGrants = await (
            from membership in db.SocietyMemberships
            join assignment in db.SocietyRoleAssignments on membership.Id equals assignment.MembershipId
            join permission in db.RolePermissions on new { membership.SocietyId, assignment.Role }
                equals new { permission.SocietyId, permission.Role }
            where membership.SocietyId == societyId && membership.UserId == actorId &&
                membership.Status == SocietyMembershipStatus.Active &&
                assignment.EffectiveFrom <= today &&
                (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= today)
            select new PermissionRecord(
                assignment.Role, permission.Resource, permission.Action))
            .ToListAsync(cancellationToken);

        var existing = await db.RolePermissions.Where(item => item.SocietyId == societyId).ToListAsync(cancellationToken);
        var actorRoles = await (
            from membership in db.SocietyMemberships
            join assignment in db.SocietyRoleAssignments on membership.Id equals assignment.MembershipId
            where membership.SocietyId == societyId && membership.UserId == actorId &&
                membership.Status == SocietyMembershipStatus.Active &&
                assignment.EffectiveFrom <= today &&
                (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= today)
            select assignment.Role).Distinct().ToListAsync(cancellationToken);
        var normalized = workflows.NormalizePermissions(
            actorId,
            permissions,
            actorGrants,
            existing.Select(item =>
                new PermissionRecord(item.Role, item.Resource, item.Action)).ToList(),
            actorRoles);

        db.RolePermissions.RemoveRange(existing);
        db.RolePermissions.AddRange(normalized.Select(item => new RolePermission
        {
            Id = Guid.NewGuid(), SocietyId = societyId, Role = item.Role,
            Resource = item.Resource, Action = item.Action
        }));
        await StageAndSave(actorId, traceId, "Update", "RolePermission", societyId,
            AuditOutcome.Succeeded, cancellationToken, societyId);
    }

    private async Task RequireSociety(Guid societyId, CancellationToken cancellationToken)
    {
        if (!await db.Societies.AnyAsync(item => item.Id == societyId, cancellationToken))
            throw new SocietyValidationException("The society does not exist.");
    }

    private async Task<SocietyPage<T>> PageAsync<T>(
        IQueryable<T> query, int page, int pageSize, CancellationToken cancellationToken)
    {
        var offset = workflows.CheckedOffset(page, pageSize);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip(offset).Take(pageSize).ToListAsync(cancellationToken);
        return new SocietyPage<T>(items, page, pageSize, total);
    }

    private async Task StageAndSave(
        string actorId, string? traceId, string action, string resourceType, Guid resourceId,
        AuditOutcome outcome, CancellationToken cancellationToken, Guid? societyId = null)
    {
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(), ActorId = actorId, SocietyId = societyId, Action = action,
            ResourceType = resourceType, ResourceId = resourceId, OccurredAt = clock.UtcNow,
            Outcome = outcome, TraceId = traceId
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}

