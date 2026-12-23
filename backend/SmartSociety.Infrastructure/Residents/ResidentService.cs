using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Residents;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Residents;

public sealed class ResidentService(
    SocietyDbContext db, UserManager<IdentityUser> users, SmartSociety.Application.Auditing.IAuditWriter audit,
    IClock clock, ResidentWorkflows workflows)
    : IResidentService
{
    public async Task<ResidentPage<ResidentSummary>> ListAsync(
        string actorId, Guid societyId, IReadOnlyList<string> roles, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        workflows.ValidatePage(page, pageSize);
        var admin = roles.Contains(SocietyRoleNames.SocietyAdministrator);
        var query = db.Residents.AsNoTracking()
            .Where(item => item.SocietyId == societyId &&
                (admin || item.Status == ResidentStatus.Active))
            .OrderBy(item => item.FullName).ThenBy(item => item.Id);
        var total = await query.CountAsync(cancellationToken);
        var records = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var own = records.Where(item => item.UserId == actorId).Select(item => item.Id).ToHashSet();
        var fields = await VisibleFieldsAsync(societyId, roles, cancellationToken);
        return new ResidentPage<ResidentSummary>(
            records.Where(item => own.Contains(item.Id) || fields.Contains("FullName"))
                .Select(item => workflows.Project(
                    item, own.Contains(item.Id), fields)).ToList(),
            page, pageSize, total);
    }

    public async Task<ResidentSummary?> GetAsync(
        string actorId, Guid societyId, Guid residentId, IReadOnlyList<string> roles,
        CancellationToken cancellationToken)
    {
        var item = await db.Residents.AsNoTracking().SingleOrDefaultAsync(
            resident => resident.Id == residentId && resident.SocietyId == societyId, cancellationToken);
        if (item is null)
            return null;
        if (item.Status == ResidentStatus.Inactive &&
            !roles.Contains(SocietyRoleNames.SocietyAdministrator))
            return null;
        var own = item.UserId == actorId;
        var fields = await VisibleFieldsAsync(societyId, roles, cancellationToken);
        return own || fields.Contains("FullName")
            ? workflows.Project(item, own, fields)
            : null;
    }

    public async Task<ResidentSummary> CreateAsync(
        string actorId, string traceId, Guid societyId, string fullName, string? email,
        string? phone, string? emergencyContact, string? userId, ResidentStatus? status,
        CancellationToken cancellationToken)
    {
        workflows.ValidateProfile(fullName, email, phone, emergencyContact);
        workflows.ValidateStatus(status);
        if (userId is not null && await users.FindByIdAsync(userId) is null)
            throw new ResidentValidationException("The linked user account does not exist.");
        var resident = new Resident
        {
            Id = Guid.NewGuid(), SocietyId = societyId, UserId = userId,
            FullName = fullName.Trim(), Email = workflows.Normalize(email),
            Phone = workflows.Normalize(phone),
            EmergencyContact = workflows.Normalize(emergencyContact),
            Status = status ?? ResidentStatus.Active
        };
        db.Residents.Add(resident);
        await AuditAndSave(actorId, traceId, societyId, "Create", "Resident", resident.Id, cancellationToken);
        return workflows.Project(
            resident, true, ResidentWorkflows.DirectoryFields);
    }

    public async Task<ResidentSummary?> UpdateAsync(
        string actorId, string traceId, Guid societyId, Guid residentId, string fullName,
        string? email, string? phone, string? emergencyContact, string? userId, ResidentStatus? status,
        CancellationToken cancellationToken)
    {
        workflows.ValidateProfile(fullName, email, phone, emergencyContact);
        workflows.ValidateStatus(status);
        if (userId is not null && await users.FindByIdAsync(userId) is null)
            throw new ResidentValidationException("The linked user account does not exist.");
        var resident = await db.Residents.SingleOrDefaultAsync(
            item => item.Id == residentId && item.SocietyId == societyId, cancellationToken);
        if (resident is null)
            return null;
        resident.UserId = userId;
        resident.FullName = fullName.Trim();
        resident.Email = workflows.Normalize(email);
        resident.Phone = workflows.Normalize(phone);
        resident.EmergencyContact = workflows.Normalize(emergencyContact);
        if (status is not null)
            resident.Status = status.Value;
        await AuditAndSave(actorId, traceId, societyId, "Update", "Resident", resident.Id, cancellationToken);
        return workflows.Project(
            resident, true, ResidentWorkflows.DirectoryFields);
    }

    public async Task<IReadOnlyList<FamilyContact>> ListFamilyAsync(
        Guid societyId, Guid residentId, CancellationToken cancellationToken) =>
        await db.FamilyMembers.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.ResidentId == residentId)
            .OrderBy(item => item.Name).ThenBy(item => item.Id)
            .Select(item => new FamilyContact(item.Id, item.Name, item.Relationship))
            .ToListAsync(cancellationToken);

    public async Task<FamilyContact> AddFamilyAsync(
        string actorId, string traceId, Guid societyId, Guid residentId, string name,
        string relationship, CancellationToken cancellationToken)
    {
        workflows.ValidateText(name, 200, nameof(name));
        workflows.ValidateText(relationship, 100, nameof(relationship));
        await RequireResident(societyId, residentId, cancellationToken);
        var member = new FamilyMember
        {
            Id = Guid.NewGuid(), SocietyId = societyId, ResidentId = residentId,
            Name = name.Trim(), Relationship = relationship.Trim()
        };
        db.FamilyMembers.Add(member);
        await AuditAndSave(actorId, traceId, societyId, "Create", "FamilyMember", member.Id, cancellationToken);
        return new FamilyContact(member.Id, member.Name, member.Relationship);
    }

    public async Task<IReadOnlyList<OwnershipRecord>> ListOwnershipsAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken) =>
        await db.Ownerships.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId)
            .OrderByDescending(item => item.EffectiveFrom).ThenBy(item => item.Id)
            .Select(item => new OwnershipRecord(
                item.Id, item.FlatId, item.ResidentId, item.EffectiveFrom, item.EffectiveUntil))
            .ToListAsync(cancellationToken);

    public async Task<OwnershipRecord> AddOwnershipAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid residentId,
        CivilDate effectiveFrom, CivilDate? effectiveUntil, CancellationToken cancellationToken)
    {
        workflows.ValidatePeriod(effectiveFrom, effectiveUntil, "Ownership");
        await RequireFlatAndResident(societyId, flatId, residentId, cancellationToken);
        var history = await db.Ownerships.Where(item =>
                item.SocietyId == societyId &&
                item.FlatId == flatId &&
                item.ResidentId == residentId)
            .ToListAsync(cancellationToken);
        var transition = workflows.PlanNewPeriod(
            history.Select(item => new CivilPeriod(
                item.Id, item.EffectiveFrom, item.EffectiveUntil)).ToList(),
            effectiveFrom,
            effectiveUntil,
            "Ownership");
        if (transition.ClosesExisting)
        {
            var current = history.Single(item => item.Id == transition.ExistingId);
            current.EffectiveUntil = effectiveFrom.AddDays(-1);
        }
        var item = new Ownership
        {
            Id = Guid.NewGuid(), SocietyId = societyId, FlatId = flatId, ResidentId = residentId,
            EffectiveFrom = effectiveFrom, EffectiveUntil = effectiveUntil
        };
        db.Ownerships.Add(item);
        await AuditAndSave(actorId, traceId, societyId, "Create", "Ownership", item.Id, cancellationToken);
        return new OwnershipRecord(item.Id, item.FlatId, item.ResidentId, item.EffectiveFrom, item.EffectiveUntil);
    }

    public async Task<IReadOnlyList<OccupancyRecord>> ListOccupanciesAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken) =>
        await db.Occupancies.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId)
            .OrderByDescending(item => item.MoveInDate).ThenBy(item => item.Id)
            .Select(item => new OccupancyRecord(
                item.Id, item.FlatId, item.ResidentId, item.OccupantType, item.MoveInDate, item.MoveOutDate))
            .ToListAsync(cancellationToken);

    public async Task<OccupancyRecord> AddOccupancyAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid residentId,
        string occupantType, CivilDate moveInDate, CivilDate? moveOutDate,
        CancellationToken cancellationToken)
    {
        workflows.ValidateText(occupantType, 100, nameof(occupantType));
        workflows.ValidatePeriod(moveInDate, moveOutDate, "Occupancy");
        await RequireFlatAndResident(societyId, flatId, residentId, cancellationToken);
        var history = await db.Occupancies.Where(item =>
                item.SocietyId == societyId &&
                item.FlatId == flatId &&
                item.ResidentId == residentId)
            .ToListAsync(cancellationToken);
        var transition = workflows.PlanNewPeriod(
            history.Select(item => new CivilPeriod(
                item.Id, item.MoveInDate, item.MoveOutDate)).ToList(),
            moveInDate,
            moveOutDate,
            "Occupancy");
        if (transition.ClosesExisting)
        {
            var current = history.Single(item => item.Id == transition.ExistingId);
            current.MoveOutDate = moveInDate.AddDays(-1);
        }
        var item = new Occupancy
        {
            Id = Guid.NewGuid(), SocietyId = societyId, FlatId = flatId, ResidentId = residentId,
            OccupantType = occupantType.Trim(), MoveInDate = moveInDate, MoveOutDate = moveOutDate
        };
        db.Occupancies.Add(item);
        await AuditAndSave(actorId, traceId, societyId, "Create", "Occupancy", item.Id, cancellationToken);
        return new OccupancyRecord(
            item.Id, item.FlatId, item.ResidentId, item.OccupantType, item.MoveInDate, item.MoveOutDate);
    }

    public async Task<FlatRelationshipView> GetFlatRelationshipsAsync(
        Guid societyId, CancellationToken cancellationToken)
    {
        var rows = await (
            from flat in db.Flats.AsNoTracking()
            join floor in db.Floors.AsNoTracking() on flat.FloorId equals floor.Id
            join wing in db.Wings.AsNoTracking() on floor.WingId equals wing.Id
            join building in db.Buildings.AsNoTracking() on wing.BuildingId equals building.Id
            join ownership in db.Ownerships.AsNoTracking().Where(item => item.SocietyId == societyId)
                on flat.Id equals ownership.FlatId into ownershipGroup
            from ownership in ownershipGroup.DefaultIfEmpty()
            join resident in db.Residents.AsNoTracking().Where(item => item.SocietyId == societyId)
                on ownership.ResidentId equals resident.Id into residentGroup
            from resident in residentGroup.DefaultIfEmpty()
            where flat.SocietyId == societyId && floor.SocietyId == societyId &&
                wing.SocietyId == societyId && building.SocietyId == societyId
            orderby building.Name, wing.Name, flat.Identifier, ownership.EffectiveFrom
            select new FlatRelationshipRecord(
                ownership == null ? flat.Id : ownership.Id,
                flat.Id,
                building.Name,
                wing.Name,
                flat.Identifier,
                resident == null ? null : resident.FullName,
                ownership == null ? null : ownership.EffectiveFrom,
                ownership == null ? null : ownership.EffectiveUntil)
        ).ToListAsync(cancellationToken);

        var residents = await db.Residents.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Status == ResidentStatus.Active)
            .OrderBy(item => item.FullName).ThenBy(item => item.Id)
            .Select(item => new FlatRelationshipOption(item.Id, item.FullName))
            .ToListAsync(cancellationToken);
        var flats = rows
            .GroupBy(item => item.FlatId)
            .Select(group => new FlatRelationshipOption(
                group.Key,
                group.First().Flat))
            .ToList();
        return new FlatRelationshipView(rows, flats, residents);
    }

    public async Task<IReadOnlyList<DirectoryRule>> ListDirectoryRulesAsync(
        Guid societyId, CancellationToken cancellationToken) =>
        await db.DirectoryVisibilities.AsNoTracking().Where(item => item.SocietyId == societyId)
            .OrderBy(item => item.Subject).ThenBy(item => item.PermittedField)
            .Select(item => new DirectoryRule(item.Subject, item.PermittedField, item.AudienceRole))
            .ToListAsync(cancellationToken);

    public async Task ReplaceDirectoryRulesAsync(
        string actorId, string traceId, Guid societyId, IReadOnlyList<DirectoryRule> rules,
        CancellationToken cancellationToken)
    {
        var normalized = workflows.NormalizeDirectoryRules(rules);
        var existing = await db.DirectoryVisibilities
            .Where(item => item.SocietyId == societyId).ToListAsync(cancellationToken);
        db.DirectoryVisibilities.RemoveRange(existing);
        db.DirectoryVisibilities.AddRange(normalized.Select(rule => new DirectoryVisibility
        {
            Id = Guid.NewGuid(), SocietyId = societyId, Subject = rule.Subject,
            PermittedField = rule.PermittedField, AudienceRole = rule.AudienceRole
        }));
        await AuditAndSave(
            actorId, traceId, societyId, "Update", "DirectoryVisibility", societyId, cancellationToken);
    }

    private async Task<HashSet<string>> VisibleFieldsAsync(
        Guid societyId, IReadOnlyList<string> roles, CancellationToken cancellationToken)
    {
        var rules = await db.DirectoryVisibilities.AsNoTracking()
            .Where(item => item.SocietyId == societyId)
            .Select(item => new DirectoryRule(
                item.Subject, item.PermittedField, item.AudienceRole))
            .ToListAsync(cancellationToken);
        return workflows.VisibleFields(roles, rules);
    }

    private async Task RequireFlatAndResident(
        Guid societyId, Guid flatId, Guid residentId, CancellationToken cancellationToken)
    {
        if (!await db.Flats.AnyAsync(item => item.Id == flatId && item.SocietyId == societyId, cancellationToken))
            throw new ResidentValidationException("The flat does not belong to this society.");
        await RequireResident(societyId, residentId, cancellationToken);
    }

    private async Task RequireResident(Guid societyId, Guid residentId, CancellationToken cancellationToken)
    {
        if (!await db.Residents.AnyAsync(
                item => item.Id == residentId && item.SocietyId == societyId, cancellationToken))
            throw new ResidentValidationException("The resident does not belong to this society.");
    }

    private async Task AuditAndSave(
        string actorId, string traceId, Guid societyId, string action, string resource,
        Guid resourceId, CancellationToken cancellationToken)
    {
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(), ActorId = actorId, SocietyId = societyId, Action = action,
            ResourceType = resource, ResourceId = resourceId, OccurredAt = clock.UtcNow,
            Outcome = AuditOutcome.Succeeded, TraceId = traceId
        });
        await db.SaveChangesAsync(cancellationToken);
    }

}

