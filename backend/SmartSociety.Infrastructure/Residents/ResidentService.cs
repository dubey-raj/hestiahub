using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Residents;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Residents;

public sealed class ResidentService(
    SocietyDbContext db, UserManager<IdentityUser> users, IAuditWriter audit, TimeProvider timeProvider)
    : IResidentService
{
    private static readonly HashSet<string> DirectoryFields =
        ["FullName", "Email", "Phone"];

    public async Task<ResidentPage<ResidentSummary>> ListAsync(
        string actorId, Guid societyId, IReadOnlyList<string> roles, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        ValidatePage(page, pageSize);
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
                .Select(item => Project(item, own.Contains(item.Id), fields)).ToList(),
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
        return own || fields.Contains("FullName") ? Project(item, own, fields) : null;
    }

    public async Task<ResidentSummary> CreateAsync(
        string actorId, string traceId, Guid societyId, string fullName, string? email,
        string? phone, string? emergencyContact, string? userId, ResidentStatus? status,
        CancellationToken cancellationToken)
    {
        ValidateProfile(fullName, email, phone, emergencyContact);
        ValidateStatus(status);
        if (userId is not null && await users.FindByIdAsync(userId) is null)
            throw new ResidentValidationException("The linked user account does not exist.");
        var resident = new Resident
        {
            Id = Guid.NewGuid(), SocietyId = societyId, UserId = userId,
            FullName = fullName.Trim(), Email = Normalize(email), Phone = Normalize(phone),
            EmergencyContact = Normalize(emergencyContact), Status = status ?? ResidentStatus.Active
        };
        db.Residents.Add(resident);
        await AuditAndSave(actorId, traceId, societyId, "Create", "Resident", resident.Id, cancellationToken);
        return Project(resident, true, DirectoryFields);
    }

    public async Task<ResidentSummary?> UpdateAsync(
        string actorId, string traceId, Guid societyId, Guid residentId, string fullName,
        string? email, string? phone, string? emergencyContact, string? userId, ResidentStatus? status,
        CancellationToken cancellationToken)
    {
        ValidateProfile(fullName, email, phone, emergencyContact);
        ValidateStatus(status);
        if (userId is not null && await users.FindByIdAsync(userId) is null)
            throw new ResidentValidationException("The linked user account does not exist.");
        var resident = await db.Residents.SingleOrDefaultAsync(
            item => item.Id == residentId && item.SocietyId == societyId, cancellationToken);
        if (resident is null)
            return null;
        resident.UserId = userId;
        resident.FullName = fullName.Trim();
        resident.Email = Normalize(email);
        resident.Phone = Normalize(phone);
        resident.EmergencyContact = Normalize(emergencyContact);
        if (status is not null)
            resident.Status = status.Value;
        await AuditAndSave(actorId, traceId, societyId, "Update", "Resident", resident.Id, cancellationToken);
        return Project(resident, true, DirectoryFields);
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
        ValidateText(name, 200, nameof(name));
        ValidateText(relationship, 100, nameof(relationship));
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
        DateOnly effectiveFrom, DateOnly? effectiveUntil, CancellationToken cancellationToken)
    {
        ValidateDates(effectiveFrom, effectiveUntil, "Ownership");
        await RequireFlatAndResident(societyId, flatId, residentId, cancellationToken);
        var current = await db.Ownerships.Where(item =>
            item.SocietyId == societyId && item.FlatId == flatId && item.ResidentId == residentId &&
            item.EffectiveUntil == null && item.EffectiveFrom != effectiveFrom).OrderByDescending(item => item.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);
        if (current is not null && effectiveFrom <= current.EffectiveFrom)
            throw new ResidentValidationException("The new ownership period overlaps existing history.");
        if (await db.Ownerships.AnyAsync(item =>
                item.SocietyId == societyId && item.FlatId == flatId && item.ResidentId == residentId &&
                item.Id != (current == null ? Guid.Empty : current.Id) &&
                item.EffectiveFrom <= (effectiveUntil ?? DateOnly.MaxValue) &&
                (item.EffectiveUntil ?? DateOnly.MaxValue) >= effectiveFrom, cancellationToken))
            throw new ResidentValidationException("The ownership period overlaps existing history.");
        if (current is not null)
            current.EffectiveUntil = effectiveFrom.AddDays(-1);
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
        string occupantType, DateOnly moveInDate, DateOnly? moveOutDate,
        CancellationToken cancellationToken)
    {
        ValidateText(occupantType, 100, nameof(occupantType));
        ValidateDates(moveInDate, moveOutDate, "Occupancy");
        await RequireFlatAndResident(societyId, flatId, residentId, cancellationToken);
        var current = await db.Occupancies.Where(item =>
            item.SocietyId == societyId && item.FlatId == flatId && item.ResidentId == residentId &&
            item.MoveOutDate == null && item.MoveInDate != moveInDate).OrderByDescending(item => item.MoveInDate)
            .FirstOrDefaultAsync(cancellationToken);
        if (current is not null && moveInDate <= current.MoveInDate)
            throw new ResidentValidationException("The new occupancy period overlaps existing history.");
        if (await db.Occupancies.AnyAsync(item =>
                item.SocietyId == societyId && item.FlatId == flatId && item.ResidentId == residentId &&
                item.Id != (current == null ? Guid.Empty : current.Id) &&
                item.MoveInDate <= (moveOutDate ?? DateOnly.MaxValue) &&
                (item.MoveOutDate ?? DateOnly.MaxValue) >= moveInDate, cancellationToken))
            throw new ResidentValidationException("The occupancy period overlaps existing history.");
        if (current is not null)
            current.MoveOutDate = moveInDate.AddDays(-1);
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
        var normalized = rules.Select(rule =>
        {
            if (rule.Subject != "Resident" || !DirectoryFields.Contains(rule.PermittedField) ||
                !SocietyRoleNames.Assignable.Contains(rule.AudienceRole) ||
                rule.AudienceRole == SocietyRoleNames.SocietyAdministrator)
                throw new ResidentValidationException("The directory rule is invalid.");
            return rule;
        }).Distinct().ToList();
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
        if (roles.Contains(SocietyRoleNames.SocietyAdministrator))
            return new HashSet<string>(DirectoryFields) { "EmergencyContact" };
        var visible = await db.DirectoryVisibilities.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Subject == "Resident" &&
                roles.Contains(item.AudienceRole))
            .Select(item => item.PermittedField).Distinct().ToListAsync(cancellationToken);
        if (roles.Contains(SocietyRoleNames.Treasurer))
            visible.Add("FullName");
        return visible.ToHashSet();
    }

    private static ResidentSummary Project(
        Resident resident, bool own, IReadOnlySet<string> visible) => new(
        resident.Id, resident.FullName,
        own || visible.Contains("Email") ? resident.Email : null,
        own || visible.Contains("Phone") ? resident.Phone : null,
        own || visible.Contains("EmergencyContact") ? resident.EmergencyContact : null,
        own || visible.Contains("EmergencyContact") ? resident.UserId : null,
        resident.Status);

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
            ResourceType = resource, ResourceId = resourceId, OccurredAt = timeProvider.GetUtcNow(),
            Outcome = AuditOutcome.Succeeded, TraceId = traceId
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static void ValidateProfile(string fullName, string? email, string? phone, string? emergencyContact)
    {
        ValidateText(fullName, 200, nameof(fullName));
        ValidateOptional(email, 256, nameof(email));
        ValidateOptional(phone, 30, nameof(phone));
        ValidateOptional(emergencyContact, 300, nameof(emergencyContact));
    }

    private static void ValidateOptional(string? value, int maximum, string name)
    {
        if (value is not null)
            ValidateText(value, maximum, name);
    }

    private static void ValidateStatus(ResidentStatus? status)
    {
        if (status is not null && !Enum.IsDefined(status.Value))
            throw new ResidentValidationException("The resident status is invalid.");
    }

    private static void ValidateText(string value, int maximum, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maximum)
            throw new ResidentValidationException($"{name} is invalid.");
    }

    private static void ValidateDates(DateOnly from, DateOnly? until, string record)
    {
        if (until is not null && until < from)
            throw new ResidentValidationException($"{record} end date cannot precede its start date.");
    }

    private static void ValidatePage(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            throw new ResidentValidationException("Invalid pagination.");
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
