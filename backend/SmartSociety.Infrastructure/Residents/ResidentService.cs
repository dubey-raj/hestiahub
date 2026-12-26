using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Identity;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Residents;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Residents;

public sealed class ResidentService(
    SocietyDbContext db, UserManager<IdentityUser> users, SmartSociety.Application.Auditing.IAuditWriter audit,
    IClock clock, ResidentWorkflows workflows, AccountWorkflows accounts, HouseholdWorkflows households)
    : IResidentService, ITenantApprovalService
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
        await db.HouseholdAssignments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId &&
                item.Kind == AssignmentKind.Owner)
            .OrderByDescending(item => item.EffectiveFrom).ThenBy(item => item.Id)
            .Select(item => new OwnershipRecord(
                item.Id, item.FlatId, item.PersonProfileId, item.EffectiveFrom, item.EffectiveUntil))
            .ToListAsync(cancellationToken);

    public async Task<OwnershipRecord> AddOwnershipAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid residentId,
        CivilDate effectiveFrom, CivilDate? effectiveUntil, CancellationToken cancellationToken)
    {
        var resident = await db.Residents.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == residentId && item.SocietyId == societyId, cancellationToken);
        if (resident?.UserId is null)
            throw new ResidentValidationException(
                "Ownership creation requires an onboarded primary resident account. Use primary-resident instead.");
        var username = (await users.FindByIdAsync(resident.UserId))?.UserName ??
            throw new ResidentValidationException("The resident account does not exist.");
        var result = await AssignExistingAsync(
            actorId, traceId, societyId, flatId, resident.Id, resident.UserId, username,
            AssignmentKind.Owner, effectiveFrom, effectiveUntil,
            "Compatibility ownership assignment", cancellationToken);
        return new OwnershipRecord(
            result.AssignmentId, flatId, residentId, effectiveFrom, effectiveUntil);
    }

    public async Task<IReadOnlyList<OccupancyRecord>> ListOccupanciesAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken) =>
        await db.HouseholdAssignments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId)
            .OrderByDescending(item => item.EffectiveFrom).ThenBy(item => item.Id)
            .Select(item => new OccupancyRecord(
                item.Id, item.FlatId, item.PersonProfileId,
                item.Kind == AssignmentKind.Owner ? "Owner" : "Tenant",
                item.EffectiveFrom, item.EffectiveUntil))
            .ToListAsync(cancellationToken);

    public async Task<OccupancyRecord> AddOccupancyAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid residentId,
        string occupantType, CivilDate moveInDate, CivilDate? moveOutDate,
        CancellationToken cancellationToken)
    {
        workflows.ValidateText(occupantType, 100, nameof(occupantType));
        if (!occupantType.Trim().Equals("Owner", StringComparison.OrdinalIgnoreCase))
            throw new ResidentValidationException(
                "Tenant occupancy requires an approved tenant request and cannot be created through the compatibility route.");
        var resident = await db.Residents.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == residentId && item.SocietyId == societyId, cancellationToken);
        if (resident?.UserId is null)
            throw new ResidentValidationException(
                "Occupancy creation requires an onboarded primary resident account.");
        var username = (await users.FindByIdAsync(resident.UserId))?.UserName ??
            throw new ResidentValidationException("The resident account does not exist.");
        var result = await AssignExistingAsync(
            actorId, traceId, societyId, flatId, resident.Id, resident.UserId, username,
            AssignmentKind.Owner, moveInDate, moveOutDate,
            "Compatibility occupancy assignment", cancellationToken);
        return new OccupancyRecord(
            result.AssignmentId, flatId, residentId, occupantType.Trim(), moveInDate, moveOutDate);
    }

    public async Task<FlatRelationshipView> GetFlatRelationshipsAsync(
        Guid societyId, CancellationToken cancellationToken)
    {
        var rows = await (
            from flat in db.Flats.AsNoTracking()
            join floor in db.Floors.AsNoTracking() on flat.FloorId equals floor.Id
            join wing in db.Wings.AsNoTracking() on floor.WingId equals wing.Id
            join building in db.Buildings.AsNoTracking() on wing.BuildingId equals building.Id
            join assignment in db.HouseholdAssignments.AsNoTracking()
                .Where(item => item.SocietyId == societyId)
                on flat.Id equals assignment.FlatId into assignmentGroup
            from assignment in assignmentGroup.DefaultIfEmpty()
            join resident in db.Residents.AsNoTracking().Where(item => item.SocietyId == societyId)
                on assignment.PersonProfileId equals resident.Id into residentGroup
            from resident in residentGroup.DefaultIfEmpty()
            where flat.SocietyId == societyId && floor.SocietyId == societyId &&
                wing.SocietyId == societyId && building.SocietyId == societyId
            orderby building.Name, wing.Name, flat.Identifier, assignment.EffectiveFrom
            select new FlatRelationshipRecord(
                assignment == null ? flat.Id : assignment.Id,
                flat.Id,
                building.Name,
                wing.Name,
                flat.Identifier,
                resident == null ? null : resident.FullName,
                assignment == null ? null : assignment.EffectiveFrom,
                assignment == null ? null : assignment.EffectiveUntil)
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

    public async Task<PrimaryResidentResult> AssignPrimaryAsync(
        string actorId, string traceId, Guid societyId, Guid flatId,
        PrimaryResidentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        workflows.ValidateProfile(request.FullName, request.Email, request.Phone, null);
        households.ValidatePeriod(request.EffectiveFrom, request.EffectiveUntil);
        households.ValidateReason(request.Reason);
        var kind = households.ParseAssignmentKind(request.Kind);
        if (kind == AssignmentKind.Tenant && request.ApprovalRequestId is null)
            throw new ResidentValidationException(
                "An approved tenant request is required for a tenant assignment.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        try
        {
            var result = await AssignPrimaryCoreAsync(
                actorId, traceId, societyId, flatId, request, kind, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<HouseholdView> GetHouseholdAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken)
    {
        var flat = await db.Flats.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == flatId && item.SocietyId == societyId, cancellationToken)
            ?? throw new ResidentValidationException("The unit does not belong to this society.");
        var today = clock.IndiaToday();
        var assignments = await db.HouseholdAssignments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId)
            .OrderByDescending(item => item.EffectiveFrom).ThenBy(item => item.Id)
            .Select(item => new
            {
                item.Id, item.FlatId, item.PersonProfileId, item.AccountId, item.Kind,
                item.EffectiveFrom, item.EffectiveUntil, item.EndReason,
                PersonName = db.Residents.Where(person => person.Id == item.PersonProfileId)
                    .Select(person => person.FullName).Single()
            })
            .ToListAsync(cancellationToken);
        var current = assignments.FirstOrDefault(item =>
            HouseholdWorkflows.IsEffective(item.EffectiveFrom, item.EffectiveUntil, today));
        var history = assignments.Select(item => new AssignmentSummary(
            item.Id, item.FlatId, item.PersonProfileId, item.AccountId, item.PersonName,
            item.Kind.ToString(), item.EffectiveFrom, item.EffectiveUntil,
            current is not null && item.Id == current.Id, item.EndReason)).ToList();
        var members = current is null
            ? []
            : await db.FamilyMembers.AsNoTracking()
                .Where(item => item.SocietyId == societyId &&
                    item.HouseholdAssignmentId == current.Id &&
                    (item.EffectiveUntil == null || item.EffectiveUntil > today))
                .OrderBy(item => item.Name).ThenBy(item => item.Id)
                .Select(item => new HouseholdMemberSummary(
                    item.Id, item.PersonProfileId ?? Guid.Empty, item.Name, item.Relationship,
                    db.Residents.Where(person => person.Id == item.PersonProfileId)
                        .Select(person => person.Email).FirstOrDefault(),
                    db.Residents.Where(person => person.Id == item.PersonProfileId)
                        .Select(person => person.Phone).FirstOrDefault(),
                    item.EffectiveFrom, item.EffectiveUntil))
                .ToListAsync(cancellationToken);
        var primary = history.FirstOrDefault(item => item.IsCurrent);
        string? username = null;
        bool? mustChange = null;
        if (primary is not null)
        {
            username = await db.Users.AsNoTracking()
                .Where(user => user.Id == primary.AccountId).Select(user => user.UserName)
                .SingleOrDefaultAsync(cancellationToken);
            mustChange = await db.AccountCredentialStates.AsNoTracking()
                .Where(state => state.UserId == primary.AccountId)
                .Select(state => state.MustChangePassword)
                .SingleOrDefaultAsync(cancellationToken);
        }
        return new HouseholdView(
            flatId, flat.Identifier, flat.OccupancyStatus.ToString(), primary, username,
            mustChange, members, history);
    }

    public async Task<HouseholdMemberSummary> AddHouseholdMemberAsync(
        string actorId, string traceId, Guid societyId, Guid flatId,
        HouseholdMemberRequest request, CancellationToken cancellationToken)
    {
        households.ValidateHouseholdMember(request);
        var assignment = await RequireCurrentAssignmentAsync(societyId, flatId, cancellationToken);
        var person = new Resident
        {
            Id = Guid.NewGuid(), SocietyId = societyId, FullName = request.Name.Trim(),
            Email = workflows.Normalize(request.ContactEmail),
            Phone = workflows.Normalize(request.ContactPhone),
            Status = ResidentStatus.Active
        };
        var member = new FamilyMember
        {
            Id = Guid.NewGuid(), SocietyId = societyId, ResidentId = assignment.PersonProfileId,
            HouseholdAssignmentId = assignment.Id, PersonProfileId = person.Id,
            Name = person.FullName, Relationship = request.Relationship.Trim(),
            EffectiveFrom = request.EffectiveFrom
        };
        db.Residents.Add(person);
        db.FamilyMembers.Add(member);
        await AuditAndSave(
            actorId, traceId, societyId, "Create", "HouseholdMember", member.Id, cancellationToken);
        return new HouseholdMemberSummary(
            member.Id, person.Id, person.FullName, member.Relationship, person.Email,
            person.Phone, member.EffectiveFrom, member.EffectiveUntil);
    }

    public async Task<HouseholdMemberSummary?> UpdateHouseholdMemberAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid memberId,
        HouseholdMemberRequest request, CancellationToken cancellationToken)
    {
        households.ValidateHouseholdMember(request);
        var member = await db.FamilyMembers.SingleOrDefaultAsync(item =>
            item.Id == memberId && item.SocietyId == societyId &&
            db.HouseholdAssignments.Any(assignment =>
                assignment.Id == item.HouseholdAssignmentId &&
                assignment.FlatId == flatId), cancellationToken);
        if (member?.PersonProfileId is null)
            return null;
        var person = await db.Residents.SingleAsync(
            item => item.Id == member.PersonProfileId && item.SocietyId == societyId,
            cancellationToken);
        person.FullName = request.Name.Trim();
        person.Email = workflows.Normalize(request.ContactEmail);
        person.Phone = workflows.Normalize(request.ContactPhone);
        member.Name = person.FullName;
        member.Relationship = request.Relationship.Trim();
        member.EffectiveFrom = request.EffectiveFrom;
        await AuditAndSave(
            actorId, traceId, societyId, "Update", "HouseholdMember", member.Id, cancellationToken);
        return new HouseholdMemberSummary(
            member.Id, person.Id, person.FullName, member.Relationship, person.Email,
            person.Phone, member.EffectiveFrom, member.EffectiveUntil);
    }

    public async Task<bool> RemoveHouseholdMemberAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid memberId,
        CancellationToken cancellationToken)
    {
        var member = await db.FamilyMembers.SingleOrDefaultAsync(item =>
            item.Id == memberId && item.SocietyId == societyId &&
            db.HouseholdAssignments.Any(assignment =>
                assignment.Id == item.HouseholdAssignmentId &&
                assignment.FlatId == flatId), cancellationToken);
        if (member is null)
            return false;
        var end = clock.IndiaToday();
        member.EffectiveUntil = member.EffectiveFrom <= end ? end : member.EffectiveFrom;
        await AuditAndSave(
            actorId, traceId, societyId, "Remove", "HouseholdMember", member.Id, cancellationToken);
        return true;
    }

    public async Task<TenantApprovalRequestSummary> SubmitTenantAsync(
        string actorId, string traceId, Guid societyId,
        TenantApprovalSubmission request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        workflows.ValidateProfile(request.FullName, request.Email, request.Phone, null);
        households.ValidatePeriod(request.EffectiveFrom, request.EffectiveUntil);
        households.ValidateReason(request.Reason);
        await RequireExpectedUsernameAsync(
            societyId, request.FlatId, request.Username, cancellationToken);
        if (await users.FindByNameAsync(request.Username.Trim()) is not null)
            throw new ResidentValidationException("An account with this username already exists.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        try
        {
            await ValidateTenantRequestNoOverlapAsync(
                societyId, request.FlatId, request.EffectiveFrom,
                request.EffectiveUntil, null, cancellationToken);
            var person = new Resident
            {
                Id = Guid.NewGuid(), SocietyId = societyId, FullName = request.FullName.Trim(),
                Email = workflows.Normalize(request.Email), Phone = workflows.Normalize(request.Phone),
                Status = ResidentStatus.Active
            };
            var approval = new TenantApprovalRequest
            {
                Id = Guid.NewGuid(), SocietyId = societyId, FlatId = request.FlatId,
                PersonProfileId = person.Id, Username = request.Username.Trim(),
                ProposedEffectiveFrom = request.EffectiveFrom,
                ProposedEffectiveUntil = request.EffectiveUntil, Status = TenantApprovalStatus.Pending,
                SubmittedBy = actorId, SubmittedAt = clock.UtcNow,
                DecisionReason = request.Reason.Trim()
            };
            db.Residents.Add(person);
            db.TenantApprovalRequests.Add(approval);
            StageAudit(actorId, traceId, societyId, "SubmitTenantApproval",
                "TenantApprovalRequest", approval.Id);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ProjectApproval(approval, person.FullName);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<TenantBulkResult> SubmitTenantBulkAsync(
        string actorId, string traceId, Guid societyId,
        TenantBulkSubmission request, CancellationToken cancellationToken)
    {
        if (request?.Items is null || request.Items.Count == 0)
            throw new ResidentValidationException("At least one tenant request is required.");
        var batchId = Guid.NewGuid();
        var results = new List<TenantBulkItemResult>(request.Items.Count);
        for (var index = 0; index < request.Items.Count; index++)
        {
            try
            {
                var result = await SubmitTenantAsync(
                    actorId, traceId, societyId, request.Items[index], cancellationToken);
                await db.TenantApprovalRequests.Where(item => item.Id == result.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.BatchId, batchId),
                        cancellationToken);
                results.Add(new TenantBulkItemResult(
                    index, result with { BatchId = batchId }, null));
            }
            catch (ResidentValidationException exception)
            {
                results.Add(new TenantBulkItemResult(index, null, exception.Message));
            }
        }
        return new TenantBulkResult(batchId, results);
    }

    public async Task<IReadOnlyList<TenantApprovalRequestSummary>> ListPendingAsync(
        Guid societyId, CancellationToken cancellationToken) =>
        await (
            from request in db.TenantApprovalRequests.AsNoTracking()
            join person in db.Residents.AsNoTracking()
                on new { request.PersonProfileId, request.SocietyId }
                equals new { PersonProfileId = person.Id, person.SocietyId }
            where request.SocietyId == societyId &&
                request.Status == TenantApprovalStatus.Pending
            orderby request.SubmittedAt, request.Id
            select new TenantApprovalRequestSummary(
                request.Id, request.SocietyId, request.FlatId, request.PersonProfileId,
                request.Username, person.FullName, request.ProposedEffectiveFrom,
                request.ProposedEffectiveUntil, request.Status.ToString(), request.BatchId,
                request.AssignmentId, request.DecisionReason!, request.SubmittedAt,
                null))
            .ToListAsync(cancellationToken);

    public async Task<TenantApprovalRequestSummary?> DecideAsync(
        string actorId, string traceId, Guid societyId, Guid requestId,
        TenantApprovalDecision decision, CancellationToken cancellationToken)
    {
        if (!await IsCommitteeMemberAsync(actorId, societyId, cancellationToken))
            throw new ResidentValidationException(
                "An active managing committee member is required to decide a tenant request.");
        var status = households.ParseTenantDecision(decision.Decision);
        households.ValidateTenantDecision(status, decision.Reason);
        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        try
        {
            var request = await db.TenantApprovalRequests.SingleOrDefaultAsync(item =>
                item.Id == requestId && item.SocietyId == societyId, cancellationToken);
            if (request is null)
                return null;
            if (request.Status != TenantApprovalStatus.Pending)
                throw new ResidentValidationException(
                    "Only a pending tenant request can be decided.");
            var person = await db.Residents.SingleAsync(
                item => item.Id == request.PersonProfileId && item.SocietyId == societyId,
                cancellationToken);
            await ValidateTenantRequestNoOverlapAsync(
                societyId, request.FlatId, request.ProposedEffectiveFrom,
                request.ProposedEffectiveUntil, request.Id, cancellationToken);
            request.Status = status;
            request.ReviewedBy = actorId;
            request.ReviewedAt = clock.UtcNow;
            PrimaryResidentResult? activated = null;
            if (status == TenantApprovalStatus.Rejected)
                request.DecisionReason = decision.Reason!.Trim();
            if (status == TenantApprovalStatus.Approved &&
                request.ProposedEffectiveFrom <= clock.IndiaToday())
            {
                activated = await AssignApprovedTenantCoreAsync(
                    actorId, traceId, request, person, cancellationToken);
                request.AssignmentId = activated.AssignmentId;
            }
            StageAudit(actorId, traceId, societyId, "DecideTenantApproval",
                "TenantApprovalRequest", request.Id);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            var result = ProjectApproval(request, person.FullName);
            return activated is null
                ? result
                : result with
                {
                    TemporaryPassword = activated.TemporaryPassword,
                    PasswordChangeRequired = true
                };
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<PrimaryResidentResult> AssignExistingAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid personId,
        string accountId, string username, AssignmentKind kind, CivilDate effectiveFrom,
        CivilDate? effectiveUntil, string reason, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        try
        {
            await RequireExpectedUsernameAsync(societyId, flatId, username, cancellationToken);
            var assignment = await CreateAssignmentCoreAsync(
                actorId, traceId, societyId, flatId, personId, accountId, kind,
                effectiveFrom, effectiveUntil, reason, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            var flat = await db.Flats.AsNoTracking().SingleAsync(
                item => item.Id == flatId, cancellationToken);
            return new PrimaryResidentResult(
                personId, accountId, username, assignment.Id, kind.ToString(),
                effectiveFrom, effectiveUntil, flat.OccupancyStatus.ToString(), null, false);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<PrimaryResidentResult> AssignPrimaryCoreAsync(
        string actorId, string traceId, Guid societyId, Guid flatId,
        PrimaryResidentRequest request, AssignmentKind kind,
        CancellationToken cancellationToken)
    {
        var expectedUsername = await RequireExpectedUsernameAsync(
            societyId, flatId, request.Username, cancellationToken);
        TenantApprovalRequest? approval = null;
        Resident? person = null;
        if (kind == AssignmentKind.Tenant)
        {
            approval = await db.TenantApprovalRequests.SingleOrDefaultAsync(item =>
                item.Id == request.ApprovalRequestId &&
                item.SocietyId == societyId && item.FlatId == flatId,
                cancellationToken);
            if (approval?.Status != TenantApprovalStatus.Approved ||
                approval.ProposedEffectiveFrom != request.EffectiveFrom)
                throw new ResidentValidationException(
                    "The tenant assignment requires its approved request and effective date.");
            if (!approval.Username.Equals(expectedUsername, StringComparison.OrdinalIgnoreCase))
                throw new ResidentValidationException(
                    "The approved tenant request username does not match the unit.");
            person = await db.Residents.SingleAsync(item =>
                item.Id == approval.PersonProfileId && item.SocietyId == societyId,
                cancellationToken);
            if (person.UserId is not null)
                throw new ResidentValidationException(
                    "The approved tenant profile already has an account.");
        }
        else if (await users.FindByNameAsync(expectedUsername) is not null)
        {
            throw new ResidentValidationException("An account with this username already exists.");
        }

        if (person is null)
        {
            if (await users.FindByNameAsync(expectedUsername) is not null)
                throw new ResidentValidationException("An account with this username already exists.");
            person = new Resident
            {
                Id = Guid.NewGuid(), SocietyId = societyId, FullName = request.FullName.Trim(),
                Email = workflows.Normalize(request.Email), Phone = workflows.Normalize(request.Phone),
                Status = ResidentStatus.Active
            };
            db.Residents.Add(person);
        }
        var temporaryPassword = accounts.GenerateTemporaryPassword();
        var user = new IdentityUser
        {
            UserName = expectedUsername, Email = workflows.Normalize(request.Email),
            LockoutEnabled = true
        };
        var created = await users.CreateAsync(user, temporaryPassword);
        if (!created.Succeeded)
            throw new ResidentValidationException(
                "The primary resident account could not be created.");
        person.UserId = user.Id;
        var membership = new SocietyMembership
        {
            Id = Guid.NewGuid(), SocietyId = societyId, UserId = user.Id,
            Status = SocietyMembershipStatus.Active
        };
        db.SocietyMemberships.Add(membership);
        db.SocietyRoleAssignments.Add(new SocietyRoleAssignment
        {
            Id = Guid.NewGuid(), MembershipId = membership.Id,
            Role = kind == AssignmentKind.Owner
                ? SocietyRoleNames.FlatOwner
                : SocietyRoleNames.Tenant,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveUntil = request.EffectiveUntil
        });
        db.AccountCredentialStates.Add(new SmartSociety.Domain.Identity.AccountCredentialState
        {
            UserId = user.Id, MustChangePassword = true,
            InitialPasswordIssuedAt = clock.UtcNow
        });
        var assignment = await CreateAssignmentCoreAsync(
            actorId, traceId, societyId, flatId, person.Id, user.Id, kind,
            request.EffectiveFrom, request.EffectiveUntil, request.Reason, cancellationToken);
        if (approval is not null)
        {
            approval.AssignmentId = assignment.Id;
        }
        await db.SaveChangesAsync(cancellationToken);
        var status = await db.Flats.AsNoTracking()
            .Where(item => item.Id == flatId)
            .Select(item => item.OccupancyStatus)
            .SingleAsync(cancellationToken);
        return new PrimaryResidentResult(
            person.Id, user.Id, expectedUsername, assignment.Id, kind.ToString(),
            request.EffectiveFrom, request.EffectiveUntil, status.ToString(),
            temporaryPassword, true);
    }

    private async Task<PrimaryResidentResult> AssignApprovedTenantCoreAsync(
        string actorId, string traceId, TenantApprovalRequest approval, Resident person,
        CancellationToken cancellationToken)
    {
        var result = await AssignPrimaryCoreAsync(
            actorId, traceId, approval.SocietyId, approval.FlatId,
            new PrimaryResidentRequest(
                approval.Username, person.FullName, person.Email, person.Phone,
                AssignmentKind.Tenant.ToString(), approval.ProposedEffectiveFrom,
                approval.ProposedEffectiveUntil, approval.DecisionReason ?? "Tenant approved",
                approval.Id),
            AssignmentKind.Tenant, cancellationToken);
        approval.AssignmentId = result.AssignmentId;
        return result;
    }

    private async Task<HouseholdAssignment> CreateAssignmentCoreAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid personId,
        string accountId, AssignmentKind kind, CivilDate effectiveFrom,
        CivilDate? effectiveUntil, string reason, CancellationToken cancellationToken)
    {
        households.ValidatePeriod(effectiveFrom, effectiveUntil);
        var flatAssignments = await db.HouseholdAssignments
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId)
            .ToListAsync(cancellationToken);
        households.ValidateAssignmentPeriods(
            flatAssignments.Select(item =>
                new HouseholdPeriod(item.Id, item.EffectiveFrom, item.EffectiveUntil)),
            effectiveFrom, effectiveUntil, true);
        var accountAssignments = await db.HouseholdAssignments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.AccountId == accountId)
            .Select(item => new HouseholdPeriod(
                item.Id, item.EffectiveFrom, item.EffectiveUntil))
            .ToListAsync(cancellationToken);
        households.ValidateAssignmentPeriods(
            accountAssignments, effectiveFrom, effectiveUntil, false);
        var replacement = flatAssignments
            .Where(item => item.EffectiveUntil is null)
            .OrderByDescending(item => item.EffectiveFrom)
            .FirstOrDefault();
        if (replacement is not null)
        {
            replacement.EffectiveUntil = effectiveFrom.AddDays(-1);
            replacement.EndedBy = actorId;
            replacement.EndedAt = clock.UtcNow;
            replacement.EndReason = reason.Trim();
            StageAudit(actorId, traceId, societyId, "EndAssignment",
                "HouseholdAssignment", replacement.Id);
        }
        var assignment = new HouseholdAssignment
        {
            Id = Guid.NewGuid(), SocietyId = societyId, FlatId = flatId,
            PersonProfileId = personId, AccountId = accountId, Kind = kind,
            EffectiveFrom = effectiveFrom, EffectiveUntil = effectiveUntil,
            IsPrimary = true, CreatedAt = clock.UtcNow, CreatedBy = actorId
        };
        db.HouseholdAssignments.Add(assignment);
        var flat = await db.Flats.SingleAsync(
            item => item.Id == flatId && item.SocietyId == societyId, cancellationToken);
        flat.OccupancyStatus = kind == AssignmentKind.Owner
            ? FlatOccupancyStatus.OccupiedOwner
            : FlatOccupancyStatus.OccupiedTenant;
        StageAudit(actorId, traceId, societyId, "CreateAssignment",
            "HouseholdAssignment", assignment.Id);
        await db.SaveChangesAsync(cancellationToken);
        return assignment;
    }

    private async Task<HouseholdAssignment> RequireCurrentAssignmentAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken)
    {
        var today = clock.IndiaToday();
        var assignments = await db.HouseholdAssignments
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId &&
                item.EffectiveFrom <= today &&
                (item.EffectiveUntil == null || item.EffectiveUntil >= today))
            .ToListAsync(cancellationToken);
        if (assignments.Count != 1)
            throw new ResidentValidationException(
                "The unit does not have exactly one current primary assignment.");
        return assignments[0];
    }

    private async Task<string> RequireExpectedUsernameAsync(
        Guid societyId, Guid flatId, string username, CancellationToken cancellationToken)
    {
        if (await db.LegacyAssignmentReconciliations.AnyAsync(
                item => item.SocietyId == societyId &&
                    item.FlatId == flatId &&
                    item.ResolvedAt == null,
                cancellationToken))
        {
            throw new ResidentValidationException(
                "The unit has ambiguous legacy assignments and must be reconciled first.");
        }
        var context = await (
            from flat in db.Flats.AsNoTracking()
            join floor in db.Floors.AsNoTracking() on flat.FloorId equals floor.Id
            join wing in db.Wings.AsNoTracking() on floor.WingId equals wing.Id
            join building in db.Buildings.AsNoTracking() on wing.BuildingId equals building.Id
            join society in db.Societies.AsNoTracking() on flat.SocietyId equals society.Id
            where flat.Id == flatId && flat.SocietyId == societyId
            select new
            {
                society.Prefix, BuildingPrefix = building.Prefix,
                WingPrefix = wing.Prefix, flat.Identifier
            }).SingleOrDefaultAsync(cancellationToken)
            ?? throw new ResidentValidationException(
                "The unit does not belong to this society.");
        var expected = accounts.ResidentUsername(
            context.Prefix, context.BuildingPrefix, context.WingPrefix, context.Identifier);
        var normalized = accounts.NormalizeUsername(username);
        if (!normalized.Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new ResidentValidationException(
                "The username does not match the society and unit prefix convention.");
        return expected;
    }

    private async Task ValidateTenantRequestNoOverlapAsync(
        Guid societyId, Guid flatId, CivilDate from, CivilDate? until,
        Guid? ignoredRequestId, CancellationToken cancellationToken)
    {
        var end = until ?? CivilDate.MaxValue;
        var assignmentPeriods = await db.HouseholdAssignments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId)
            .Select(item => new HouseholdPeriod(
                item.Id, item.EffectiveFrom, item.EffectiveUntil))
            .ToListAsync(cancellationToken);
        households.ValidateAssignmentPeriods(assignmentPeriods, from, until, true);
        if (await db.TenantApprovalRequests.AsNoTracking().AnyAsync(item =>
                item.SocietyId == societyId && item.FlatId == flatId &&
                item.Id != ignoredRequestId &&
                (item.Status == TenantApprovalStatus.Pending ||
                 item.Status == TenantApprovalStatus.Approved) &&
                item.ProposedEffectiveFrom <= end &&
                (item.ProposedEffectiveUntil == null ||
                 item.ProposedEffectiveUntil >= from), cancellationToken))
            throw new ResidentValidationException(
                "The proposed tenant period overlaps another tenant request.");
    }

    private async Task<bool> IsCommitteeMemberAsync(
        string actorId, Guid societyId, CancellationToken cancellationToken)
    {
        var today = clock.IndiaToday();
        return await (
            from membership in db.SocietyMemberships.AsNoTracking()
            join role in db.SocietyRoleAssignments.AsNoTracking()
                on membership.Id equals role.MembershipId
            where membership.SocietyId == societyId &&
                membership.UserId == actorId &&
                membership.Status == SocietyMembershipStatus.Active &&
                role.Role == SocietyRoleNames.CommitteeMember &&
                role.EffectiveFrom <= today &&
                (role.EffectiveUntil == null || role.EffectiveUntil >= today)
            select membership.Id).AnyAsync(cancellationToken);
    }

    private static TenantApprovalRequestSummary ProjectApproval(
        TenantApprovalRequest request, string fullName) =>
        new(
            request.Id, request.SocietyId, request.FlatId, request.PersonProfileId,
            request.Username, fullName, request.ProposedEffectiveFrom,
            request.ProposedEffectiveUntil, request.Status.ToString(), request.BatchId,
            request.AssignmentId, request.DecisionReason ?? string.Empty,
            request.SubmittedAt, request.Status == TenantApprovalStatus.Approved
                ? request.DecisionReason
                : null);

    private void StageAudit(
        string actorId, string traceId, Guid societyId, string action,
        string resource, Guid resourceId)
    {
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(), ActorId = actorId, SocietyId = societyId,
            Action = action, ResourceType = resource, ResourceId = resourceId,
            OccurredAt = clock.UtcNow, Outcome = AuditOutcome.Succeeded, TraceId = traceId
        });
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

