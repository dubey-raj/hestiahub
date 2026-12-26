using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Identity;
using SmartSociety.Application.Residents;
using SmartSociety.Application.Stores;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;
using SmartSocietynet48.Infrastructure.Identity;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Residents
{
    public sealed class ResidentStore : IResidentStore, IResidentService, ITenantApprovalService
    {
        private readonly DatabaseScope _database;
        private readonly SmartSociety.Application.Auditing.IAuditWriter _audit;
        private readonly IClock _clock;
        private readonly ResidentWorkflows _workflows;
        private readonly AccountWorkflows _accounts;
        private readonly HouseholdWorkflows _households;

        public ResidentStore(
            DatabaseScope database,
            SmartSociety.Application.Auditing.IAuditWriter audit,
            IClock clock,
            ResidentWorkflows workflows,
            AccountWorkflows accounts,
            HouseholdWorkflows households)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _audit = audit ?? throw new ArgumentNullException(nameof(audit));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _workflows = workflows ?? throw new ArgumentNullException(nameof(workflows));
            _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
            _households = households ?? throw new ArgumentNullException(nameof(households));
        }

        public async Task<Resident> FindAsync(
            Guid societyId, Guid residentId, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleOrDefaultAsync<ResidentRow>(
                @"SELECT ""Id"", ""SocietyId"", LOWER(CONVERT(nvarchar(36), ""UserId"")) AS ""UserId"", ""FullName"", ""Email"", ""Phone"",
                         ""EmergencyContact"", ""Status""
                  FROM ""Residents"" WHERE ""SocietyId"" = @SocietyId AND ""Id"" = @ResidentId",
                new { SocietyId = societyId, ResidentId = residentId }, cancellationToken);
            return ToResident(row);
        }

        public async Task<IReadOnlyList<Ownership>> ListOwnershipsAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<OwnershipRow>(
                @"SELECT ""Id"", ""SocietyId"", ""FlatId"", ""ResidentId"",
                         ""EffectiveFrom"", ""EffectiveUntil""
                  FROM ""Ownerships""
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                  ORDER BY ""EffectiveFrom"" DESC, ""Id""",
                new { SocietyId = societyId, FlatId = flatId }, cancellationToken);
            return rows.Select(row => new Ownership
            {
                Id = row.Id,
                SocietyId = row.SocietyId,
                FlatId = row.FlatId,
                ResidentId = row.ResidentId,
                EffectiveFrom = CivilDate.FromDateTime(row.EffectiveFrom),
                EffectiveUntil = row.EffectiveUntil.HasValue
                    ? CivilDate.FromDateTime(row.EffectiveUntil.Value)
                    : (CivilDate?)null
            }).ToList();
        }

        public async Task<IReadOnlyList<Occupancy>> ListOccupanciesAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<OccupancyRow>(
                @"SELECT ""Id"", ""SocietyId"", ""FlatId"", ""ResidentId"", ""OccupantType"",
                         ""MoveInDate"", ""MoveOutDate""
                  FROM ""Occupancies""
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                  ORDER BY ""MoveInDate"" DESC, ""Id""",
                new { SocietyId = societyId, FlatId = flatId }, cancellationToken);
            return rows.Select(row => new Occupancy
            {
                Id = row.Id,
                SocietyId = row.SocietyId,
                FlatId = row.FlatId,
                ResidentId = row.ResidentId,
                OccupantType = row.OccupantType,
                MoveInDate = CivilDate.FromDateTime(row.MoveInDate),
                MoveOutDate = row.MoveOutDate.HasValue
                    ? CivilDate.FromDateTime(row.MoveOutDate.Value)
                    : (CivilDate?)null
            }).ToList();
        }

        public async Task<bool> ContainsResidentAsync(
            Guid societyId, Guid residentId, CancellationToken cancellationToken)
        {
            return await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""Residents""
                  WHERE ""SocietyId"" = @SocietyId AND ""Id"" = @ResidentId",
                new { SocietyId = societyId, ResidentId = residentId },
                cancellationToken) != 0;
        }

        public async Task AddResidentAsync(
            Resident resident, CancellationToken cancellationToken)
        {
            await ExecuteAsync(
                @"INSERT INTO ""Residents""
                  (""Id"", ""SocietyId"", ""UserId"", ""FullName"", ""Email"", ""Phone"",
                   ""EmergencyContact"", ""Status"")
                  VALUES (@Id, @SocietyId, @UserId, @FullName, @Email, @Phone,
                          @EmergencyContact, @Status)",
                new
                {
                    resident.Id,
                    resident.SocietyId,
                    UserId = resident.UserId == null ? (Guid?)null : Guid.Parse(resident.UserId),
                    resident.FullName,
                    resident.Email,
                    resident.Phone,
                    resident.EmergencyContact,
                    Status = resident.Status.ToString()
                }, cancellationToken);
        }

        public async Task AddOwnershipAsync(
            Ownership ownership, CancellationToken cancellationToken)
        {
            await ExecuteAsync(
                @"INSERT INTO ""Ownerships""
                  (""Id"", ""SocietyId"", ""FlatId"", ""ResidentId"",
                   ""EffectiveFrom"", ""EffectiveUntil"")
                  VALUES (@Id, @SocietyId, @FlatId, @ResidentId,
                          @EffectiveFrom, @EffectiveUntil)",
                ownership, cancellationToken);
        }

        public async Task AddOccupancyAsync(
            Occupancy occupancy, CancellationToken cancellationToken)
        {
            await ExecuteAsync(
                @"INSERT INTO ""Occupancies""
                  (""Id"", ""SocietyId"", ""FlatId"", ""ResidentId"", ""OccupantType"",
                   ""MoveInDate"", ""MoveOutDate"")
                  VALUES (@Id, @SocietyId, @FlatId, @ResidentId, @OccupantType,
                          @MoveInDate, @MoveOutDate)",
                occupancy, cancellationToken);
        }

        public async Task<ResidentPage<ResidentSummary>> ListAsync(
            string actorId, Guid societyId, IReadOnlyList<string> roles,
            int page, int pageSize, CancellationToken cancellationToken)
        {
            _workflows.ValidatePage(page, pageSize);
            var admin = roles.Contains(SocietyRoleNames.SocietyAdministrator);
            var offset = (page - 1) * pageSize;
            var whereStatus = admin ? "" : @" AND ""Status"" = 'Active'";
            var rows = await _database.QueryAsync<ResidentRow>(
                @"SELECT ""Id"", ""SocietyId"", LOWER(CONVERT(nvarchar(36), ""UserId"")) AS ""UserId"", ""FullName"", ""Email"", ""Phone"",
                         ""EmergencyContact"", ""Status""
                  FROM ""Residents"" WHERE ""SocietyId"" = @SocietyId" + whereStatus +
                @" ORDER BY ""FullName"", ""Id"" OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                new { SocietyId = societyId, Offset = offset, PageSize = pageSize },
                cancellationToken);
            var fields = await VisibleFieldsAsync(societyId, roles, cancellationToken);
            var records = rows.Select(ToResident).Where(item => item != null).ToList();
            var visible = records.Where(item =>
                    item.UserId == actorId || fields.Contains("FullName"))
                .Select(item => _workflows.Project(
                    item, item.UserId == actorId, fields)).ToList();
            var total = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""Residents""
                  WHERE ""SocietyId"" = @SocietyId" + whereStatus,
                new { SocietyId = societyId }, cancellationToken);
            return new ResidentPage<ResidentSummary>(
                visible, page, pageSize, total);
        }

        public async Task<ResidentSummary> GetAsync(
            string actorId, Guid societyId, Guid residentId, IReadOnlyList<string> roles,
            CancellationToken cancellationToken)
        {
            var resident = await FindAsync(societyId, residentId, cancellationToken);
            if (resident == null ||
                resident.Status == ResidentStatus.Inactive &&
                !roles.Contains(SocietyRoleNames.SocietyAdministrator))
                return null;
            var own = resident.UserId == actorId;
            var fields = await VisibleFieldsAsync(societyId, roles, cancellationToken);
            return own || fields.Contains("FullName")
                ? _workflows.Project(resident, own, fields)
                : null;
        }

        public async Task<ResidentSummary> CreateAsync(
            string actorId, string traceId, Guid societyId, string fullName,
            string email, string phone, string emergencyContact, string userId,
            ResidentStatus? status, CancellationToken cancellationToken)
        {
            _workflows.ValidateProfile(fullName, email, phone, emergencyContact);
            _workflows.ValidateStatus(status);
            if (userId != null)
                await RequireIdentityAsync(userId, cancellationToken);
            var resident = new Resident
            {
                Id = Guid.NewGuid(),
                SocietyId = societyId,
                UserId = userId,
                FullName = fullName.Trim(),
                Email = _workflows.Normalize(email),
                Phone = _workflows.Normalize(phone),
                EmergencyContact = _workflows.Normalize(emergencyContact),
                Status = status ?? ResidentStatus.Active
            };
            await AddResidentAsync(resident, cancellationToken);
            await AuditAsync(
                actorId, traceId, societyId, "Create", "Resident", resident.Id,
                cancellationToken);
            return _workflows.Project(
                resident, true, ResidentWorkflows.DirectoryFields);
        }

        public async Task<ResidentSummary> UpdateAsync(
            string actorId, string traceId, Guid societyId, Guid residentId,
            string fullName, string email, string phone, string emergencyContact,
            string userId, ResidentStatus? status, CancellationToken cancellationToken)
        {
            _workflows.ValidateProfile(fullName, email, phone, emergencyContact);
            _workflows.ValidateStatus(status);
            if (userId != null)
                await RequireIdentityAsync(userId, cancellationToken);
            var updated = await _database.ExecuteAsync(
                @"UPDATE ""Residents""
                  SET ""UserId"" = @UserId, ""FullName"" = @FullName, ""Email"" = @Email,
                      ""Phone"" = @Phone, ""EmergencyContact"" = @EmergencyContact,
                      ""Status"" = COALESCE(@Status, ""Status"")
                  WHERE ""SocietyId"" = @SocietyId AND ""Id"" = @ResidentId",
                new
                {
                    SocietyId = societyId,
                    ResidentId = residentId,
                    UserId = userId == null ? (Guid?)null : Guid.Parse(userId),
                    FullName = fullName.Trim(),
                    Email = _workflows.Normalize(email),
                    Phone = _workflows.Normalize(phone),
                    EmergencyContact = _workflows.Normalize(emergencyContact),
                    Status = status.HasValue ? status.Value.ToString() : null
                }, cancellationToken);
            if (updated == 0)
                return null;
            await AuditAsync(
                actorId, traceId, societyId, "Update", "Resident", residentId,
                cancellationToken);
            return await GetAsync(actorId, societyId, residentId,
                new[] { SocietyRoleNames.SocietyAdministrator }, cancellationToken);
        }

        public async Task<IReadOnlyList<FamilyContact>> ListFamilyAsync(
            Guid societyId, Guid residentId, CancellationToken cancellationToken)
        {
            return await _database.QueryAsync<FamilyContact>(
                @"SELECT ""Id"", ""Name"", ""Relationship"" FROM ""FamilyMembers""
                  WHERE ""SocietyId"" = @SocietyId AND ""ResidentId"" = @ResidentId
                  ORDER BY ""Name"", ""Id""",
                new { SocietyId = societyId, ResidentId = residentId }, cancellationToken);
        }

        public async Task<FamilyContact> AddFamilyAsync(
            string actorId, string traceId, Guid societyId, Guid residentId,
            string name, string relationship, CancellationToken cancellationToken)
        {
            _workflows.ValidateText(name, 200, "name");
            _workflows.ValidateText(relationship, 100, "relationship");
            await RequireResidentAsync(societyId, residentId, cancellationToken);
            var result = new FamilyContact(Guid.NewGuid(), name.Trim(), relationship.Trim());
            await ExecuteAsync(
                @"INSERT INTO ""FamilyMembers""
                  (""Id"", ""SocietyId"", ""ResidentId"", ""Name"", ""Relationship"")
                  VALUES (@Id, @SocietyId, @ResidentId, @Name, @Relationship)",
                new
                {
                    result.Id,
                    SocietyId = societyId,
                    ResidentId = residentId,
                    result.Name,
                    result.Relationship
                }, cancellationToken);
            await AuditAsync(
                actorId, traceId, societyId, "Create", "FamilyMember", result.Id,
                cancellationToken);
            return result;
        }

        async Task<IReadOnlyList<OwnershipRecord>> IResidentService.ListOwnershipsAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            return (await _database.QueryAsync<AssignmentHistoryRow>(
                @"SELECT ""Id"", ""FlatId"", ""PersonProfileId"", ""Kind"",
                         ""EffectiveFrom"", ""EffectiveUntil""
                  FROM ""HouseholdAssignments""
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                    AND ""Kind"" = 'Owner'
                  ORDER BY ""EffectiveFrom"" DESC, ""Id""",
                new { SocietyId = societyId, FlatId = flatId }, cancellationToken))
                .Select(row => new OwnershipRecord(
                    row.Id, row.FlatId, row.PersonProfileId,
                    CivilDate.FromDateTime(row.EffectiveFrom), ToNullableDate(row.EffectiveUntil)))
                .ToList();
        }

        public async Task<OwnershipRecord> AddOwnershipAsync(
            string actorId, string traceId, Guid societyId, Guid flatId,
            Guid residentId, CivilDate effectiveFrom, CivilDate? effectiveUntil,
            CancellationToken cancellationToken)
        {
            var resident = await QueryResidentAsync(
                societyId, residentId, cancellationToken);
            if (resident == null || resident.UserId == null)
                throw new ResidentValidationException(
                    "Ownership creation requires an onboarded primary resident account. Use primary-resident instead.");
            var username = await _database.ExecuteScalarAsync<string>(
                @"SELECT ""UserName"" FROM ""AspNetUsers"" WHERE ""Id"" = @UserId",
                new { UserId = Guid.Parse(resident.UserId) }, cancellationToken);
            return await AssignExistingAsync(
                actorId, traceId, societyId, flatId, resident, username,
                AssignmentKind.Owner, effectiveFrom, effectiveUntil,
                "Compatibility ownership assignment", cancellationToken);
        }

        async Task<IReadOnlyList<OccupancyRecord>> IResidentService.ListOccupanciesAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            return (await _database.QueryAsync<AssignmentHistoryRow>(
                @"SELECT ""Id"", ""FlatId"", ""PersonProfileId"", ""Kind"",
                         ""EffectiveFrom"", ""EffectiveUntil""
                  FROM ""HouseholdAssignments""
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                  ORDER BY ""EffectiveFrom"" DESC, ""Id""",
                new { SocietyId = societyId, FlatId = flatId }, cancellationToken))
                .Select(row => new OccupancyRecord(
                    row.Id, row.FlatId, row.PersonProfileId, row.Kind,
                    CivilDate.FromDateTime(row.EffectiveFrom),
                    ToNullableDate(row.EffectiveUntil))).ToList();
        }

        public async Task<OccupancyRecord> AddOccupancyAsync(
            string actorId, string traceId, Guid societyId, Guid flatId,
            Guid residentId, string occupantType, CivilDate moveInDate,
            CivilDate? moveOutDate, CancellationToken cancellationToken)
        {
            _workflows.ValidateText(occupantType, 100, "occupantType");
            if (!occupantType.Trim().Equals("Owner", StringComparison.OrdinalIgnoreCase))
                throw new ResidentValidationException(
                    "Tenant occupancy requires an approved tenant request and cannot be created through the compatibility route.");
            var resident = await QueryResidentAsync(
                societyId, residentId, cancellationToken);
            if (resident == null || resident.UserId == null)
                throw new ResidentValidationException(
                    "Occupancy creation requires an onboarded primary resident account.");
            var username = await _database.ExecuteScalarAsync<string>(
                @"SELECT ""UserName"" FROM ""AspNetUsers"" WHERE ""Id"" = @UserId",
                new { UserId = Guid.Parse(resident.UserId) }, cancellationToken);
            var ownership = await AssignExistingAsync(
                actorId, traceId, societyId, flatId, resident, username,
                AssignmentKind.Owner, moveInDate, moveOutDate,
                "Compatibility occupancy assignment", cancellationToken);
            return new OccupancyRecord(
                ownership.Id, flatId, residentId, occupantType.Trim(), moveInDate, moveOutDate);
        }

        public async Task<FlatRelationshipView> GetFlatRelationshipsAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<FlatRelationshipRow>(
                @"SELECT COALESCE(o.""Id"", f.""Id"") AS ""Id"", f.""Id"" AS ""FlatId"",
                         b.""Name"" AS ""BuildingName"", w.""Name"" AS ""WingName"",
                         f.""Identifier"" AS ""Flat"", r.""FullName"" AS ""Owner"",
                         o.""EffectiveFrom"" AS ""OccupiedDate"",
                         o.""EffectiveUntil"" AS ""OccupationEndDate""
                  FROM ""Flats"" f
                  JOIN ""Floors"" fl ON fl.""Id"" = f.""FloorId"" AND fl.""SocietyId"" = f.""SocietyId""
                  JOIN ""Wings"" w ON w.""Id"" = fl.""WingId"" AND w.""SocietyId"" = f.""SocietyId""
                  JOIN ""Buildings"" b ON b.""Id"" = w.""BuildingId"" AND b.""SocietyId"" = f.""SocietyId""
                  LEFT JOIN ""HouseholdAssignments"" o ON o.""FlatId"" = f.""Id"" AND o.""SocietyId"" = f.""SocietyId""
                  LEFT JOIN ""Residents"" r ON r.""Id"" = o.""PersonProfileId"" AND r.""SocietyId"" = f.""SocietyId""
                  WHERE f.""SocietyId"" = @SocietyId
                  ORDER BY b.""Name"", w.""Name"", f.""Identifier"", o.""EffectiveFrom""",
                new { SocietyId = societyId }, cancellationToken);
            var records = rows.Select(row => new FlatRelationshipRecord(
                row.Id, row.FlatId, row.BuildingName, row.WingName, row.Flat, row.Owner,
                ToDate(row.OccupiedDate), ToNullableDate(row.OccupationEndDate))).ToList();
            var residents = await _database.QueryAsync<FlatRelationshipOption>(
                @"SELECT ""Id"", ""FullName"" AS ""Label"" FROM ""Residents""
                  WHERE ""SocietyId"" = @SocietyId AND ""Status"" = 'Active'
                  ORDER BY ""FullName"", ""Id""",
                new { SocietyId = societyId }, cancellationToken);
            var flats = records.GroupBy(item => item.FlatId)
                .Select(group => new FlatRelationshipOption(
                    group.Key, group.First().Flat)).ToList();
            return new FlatRelationshipView(records, flats, residents);
        }

        public async Task<IReadOnlyList<DirectoryRule>> ListDirectoryRulesAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            return await _database.QueryAsync<DirectoryRule>(
                    @"SELECT ""Subject"", ""PermittedField"", ""AudienceRole""
                      FROM ""DirectoryVisibilities"" WHERE ""SocietyId"" = @SocietyId
                      ORDER BY ""Subject"", ""PermittedField"", ""AudienceRole""",
                    new { SocietyId = societyId }, cancellationToken);
        }

        public async Task ReplaceDirectoryRulesAsync(
            string actorId, string traceId, Guid societyId,
            IReadOnlyList<DirectoryRule> rules, CancellationToken cancellationToken)
        {
            var normalized = _workflows.NormalizeDirectoryRules(rules);
            await _database.BeginAsync(cancellationToken);
            try
            {
                await _database.ExecuteAsync(
                    @"DELETE FROM ""DirectoryVisibilities"" WHERE ""SocietyId"" = @SocietyId",
                    new { SocietyId = societyId }, cancellationToken);
                foreach (var rule in normalized)
                    await _database.ExecuteAsync(
                        @"INSERT INTO ""DirectoryVisibilities""
                          (""Id"", ""SocietyId"", ""Subject"", ""PermittedField"", ""AudienceRole"")
                          VALUES (@Id, @SocietyId, @Subject, @PermittedField, @AudienceRole)",
                        new
                        {
                            Id = Guid.NewGuid(),
                            SocietyId = societyId,
                            rule.Subject,
                            rule.PermittedField,
                            rule.AudienceRole
                        }, cancellationToken);
                StageAudit(actorId, traceId, societyId, "Update",
                    "DirectoryVisibility", societyId);
                await _database.CommitAsync(cancellationToken);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task<PrimaryResidentResult> AssignPrimaryAsync(
            string actorId, string traceId, Guid societyId, Guid flatId,
            PrimaryResidentRequest request, CancellationToken cancellationToken)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            _workflows.ValidateProfile(
                request.FullName, request.Email, request.Phone, null);
            _households.ValidatePeriod(request.EffectiveFrom, request.EffectiveUntil);
            _households.ValidateReason(request.Reason);
            var kind = _households.ParseAssignmentKind(request.Kind);
            if (kind == AssignmentKind.Tenant && !request.ApprovalRequestId.HasValue)
                throw new ResidentValidationException(
                    "An approved tenant request is required for a tenant assignment.");
            await _database.BeginAsync(cancellationToken);
            try
            {
                var result = await AssignPrimaryCoreAsync(
                    actorId, traceId, societyId, flatId, request, kind,
                    cancellationToken);
                await _database.CommitAsync(cancellationToken);
                return result;
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task<HouseholdView> GetHouseholdAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            var flat = await _database.QuerySingleOrDefaultAsync<HouseholdFlatRow>(
                @"SELECT ""Identifier"", ""OccupancyStatus"" FROM ""Flats""
                  WHERE ""Id"" = @FlatId AND ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId, FlatId = flatId }, cancellationToken);
            if (flat == null)
                throw new ResidentValidationException(
                    "The unit does not belong to this society.");
            var rows = await _database.QueryAsync<HouseholdAssignmentRow>(
                @"SELECT h.""Id"", h.""FlatId"", h.""PersonProfileId"", LOWER(CONVERT(nvarchar(36), h.""AccountId"")) AS ""AccountId"",
                         h.""Kind"", h.""EffectiveFrom"", h.""EffectiveUntil"", h.""EndReason"",
                         r.""FullName"" AS ""PersonName"", u.""UserName""
                  FROM ""HouseholdAssignments"" h
                  JOIN ""Residents"" r ON r.""Id"" = h.""PersonProfileId"" AND r.""SocietyId"" = h.""SocietyId""
                  JOIN ""AspNetUsers"" u ON u.""Id"" = h.""AccountId""
                  WHERE h.""SocietyId"" = @SocietyId AND h.""FlatId"" = @FlatId
                  ORDER BY h.""EffectiveFrom"" DESC, h.""Id""",
                new { SocietyId = societyId, FlatId = flatId }, cancellationToken);
            var today = _clock.IndiaToday();
            var current = rows.FirstOrDefault(row =>
                HouseholdWorkflows.IsEffective(
                    CivilDate.FromDateTime(row.EffectiveFrom),
                    ToNullableDate(row.EffectiveUntil), today));
            var history = rows.Select(row => new AssignmentSummary(
                row.Id, row.FlatId, row.PersonProfileId, row.AccountId, row.PersonName,
                row.Kind, CivilDate.FromDateTime(row.EffectiveFrom),
                ToNullableDate(row.EffectiveUntil), current != null && row.Id == current.Id,
                row.EndReason)).ToList();
            var members = current == null
                ? new List<HouseholdMemberSummary>()
                : (await _database.QueryAsync<HouseholdMemberRow>(
                    @"SELECT m.""Id"", m.""PersonProfileId"", m.""Name"", m.""Relationship"",
                             r.""Email"" AS ""ContactEmail"", r.""Phone"" AS ""ContactPhone"",
                             m.""EffectiveFrom"", m.""EffectiveUntil""
                      FROM ""FamilyMembers"" m
                      JOIN ""Residents"" r ON r.""Id"" = m.""PersonProfileId""
                        AND r.""SocietyId"" = m.""SocietyId""
                      WHERE m.""SocietyId"" = @SocietyId
                        AND m.""HouseholdAssignmentId"" = @AssignmentId
                        AND (m.""EffectiveUntil"" IS NULL OR m.""EffectiveUntil"" > @Today)
                      ORDER BY m.""Name"", m.""Id""",
                    new { SocietyId = societyId, AssignmentId = current.Id, Today = today },
                    cancellationToken)).Select(row => new HouseholdMemberSummary(
                        row.Id, row.PersonProfileId ?? Guid.Empty, row.Name, row.Relationship,
                        row.ContactEmail, row.ContactPhone,
                        CivilDate.FromDateTime(row.EffectiveFrom),
                        ToNullableDate(row.EffectiveUntil))).ToList();
            var primary = history.FirstOrDefault(item => item.IsCurrent);
            bool? mustChange = null;
            if (primary != null)
                mustChange = await _database.ExecuteScalarAsync<bool?>(
                    @"SELECT ""MustChangePassword"" FROM ""AccountCredentialStates""
                      WHERE ""UserId"" = @UserId",
                    new { UserId = Guid.Parse(primary.AccountId) }, cancellationToken);
            return new HouseholdView(
                flatId, flat.Identifier, flat.OccupancyStatus, primary,
                current == null ? null : current.UserName, mustChange, members, history);
        }

        public async Task<HouseholdMemberSummary> AddHouseholdMemberAsync(
            string actorId, string traceId, Guid societyId, Guid flatId,
            HouseholdMemberRequest request, CancellationToken cancellationToken)
        {
            _households.ValidateHouseholdMember(request);
            var assignment = await RequireCurrentAssignmentAsync(
                societyId, flatId, cancellationToken);
            var personId = Guid.NewGuid();
            var memberId = Guid.NewGuid();
            await _database.BeginAsync(cancellationToken);
            try
            {
                await ExecuteAsync(
                    @"INSERT INTO ""Residents""
                      (""Id"", ""SocietyId"", ""UserId"", ""FullName"", ""Email"", ""Phone"",
                       ""EmergencyContact"", ""Status"")
                      VALUES (@Id, @SocietyId, NULL, @Name, @Email, @Phone, NULL, 'Active')",
                    new
                    {
                        Id = personId,
                        SocietyId = societyId,
                        Name = request.Name.Trim(),
                        Email = _workflows.Normalize(request.ContactEmail),
                        Phone = _workflows.Normalize(request.ContactPhone)
                    }, cancellationToken);
                await ExecuteAsync(
                    @"INSERT INTO ""FamilyMembers""
                      (""Id"", ""SocietyId"", ""ResidentId"", ""HouseholdAssignmentId"",
                       ""PersonProfileId"", ""Name"", ""Relationship"", ""EffectiveFrom"", ""EffectiveUntil"")
                      VALUES (@Id, @SocietyId, @ResidentId, @AssignmentId, @PersonProfileId,
                              @Name, @Relationship, @EffectiveFrom, NULL)",
                    new
                    {
                        Id = memberId,
                        SocietyId = societyId,
                        ResidentId = assignment.PersonProfileId,
                        AssignmentId = assignment.Id,
                        PersonProfileId = personId,
                        Name = request.Name.Trim(),
                        Relationship = request.Relationship.Trim(),
                        request.EffectiveFrom
                    }, cancellationToken);
                StageAudit(actorId, traceId, societyId, "Create",
                    "HouseholdMember", memberId);
                await _database.CommitAsync(cancellationToken);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
            return new HouseholdMemberSummary(
                memberId, personId, request.Name.Trim(), request.Relationship.Trim(),
                _workflows.Normalize(request.ContactEmail),
                _workflows.Normalize(request.ContactPhone), request.EffectiveFrom, null);
        }

        public async Task<HouseholdMemberSummary> UpdateHouseholdMemberAsync(
            string actorId, string traceId, Guid societyId, Guid flatId, Guid memberId,
            HouseholdMemberRequest request, CancellationToken cancellationToken)
        {
            _households.ValidateHouseholdMember(request);
            var member = await _database.QuerySingleOrDefaultAsync<HouseholdMemberRow>(
                @"SELECT m.""Id"", m.""PersonProfileId"", m.""Name"", m.""Relationship"",
                         r.""Email"" AS ""ContactEmail"", r.""Phone"" AS ""ContactPhone"",
                         m.""EffectiveFrom"", m.""EffectiveUntil""
                  FROM ""FamilyMembers"" m
                  JOIN ""Residents"" r ON r.""Id"" = m.""PersonProfileId""
                    AND r.""SocietyId"" = m.""SocietyId""
                  JOIN ""HouseholdAssignments"" h ON h.""Id"" = m.""HouseholdAssignmentId""
                    AND h.""SocietyId"" = m.""SocietyId""
                  WHERE m.""Id"" = @MemberId AND m.""SocietyId"" = @SocietyId
                    AND h.""FlatId"" = @FlatId",
                new { MemberId = memberId, SocietyId = societyId, FlatId = flatId },
                cancellationToken);
            if (member == null || !member.PersonProfileId.HasValue)
                return null;
            await _database.BeginAsync(cancellationToken);
            try
            {
                await ExecuteAsync(
                    @"UPDATE ""Residents"" SET ""FullName"" = @Name, ""Email"" = @Email,
                        ""Phone"" = @Phone
                      WHERE ""Id"" = @PersonProfileId AND ""SocietyId"" = @SocietyId",
                    new
                    {
                        PersonProfileId = member.PersonProfileId.Value,
                        SocietyId = societyId,
                        Name = request.Name.Trim(),
                        Email = _workflows.Normalize(request.ContactEmail),
                        Phone = _workflows.Normalize(request.ContactPhone)
                    }, cancellationToken);
                await ExecuteAsync(
                    @"UPDATE ""FamilyMembers"" SET ""Name"" = @Name,
                        ""Relationship"" = @Relationship, ""EffectiveFrom"" = @EffectiveFrom
                      WHERE ""Id"" = @MemberId AND ""SocietyId"" = @SocietyId",
                    new
                    {
                        MemberId = memberId,
                        SocietyId = societyId,
                        Name = request.Name.Trim(),
                        Relationship = request.Relationship.Trim(),
                        request.EffectiveFrom
                    }, cancellationToken);
                StageAudit(actorId, traceId, societyId, "Update",
                    "HouseholdMember", memberId);
                await _database.CommitAsync(cancellationToken);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
            return new HouseholdMemberSummary(
                memberId, member.PersonProfileId.Value, request.Name.Trim(),
                request.Relationship.Trim(), _workflows.Normalize(request.ContactEmail),
                _workflows.Normalize(request.ContactPhone), request.EffectiveFrom,
                ToNullableDate(member.EffectiveUntil));
        }

        public async Task<bool> RemoveHouseholdMemberAsync(
            string actorId, string traceId, Guid societyId, Guid flatId,
            Guid memberId, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleOrDefaultAsync<HouseholdMemberRow>(
                @"SELECT m.""Id"", m.""PersonProfileId"", m.""Name"", m.""Relationship"",
                         NULL AS ""ContactEmail"", NULL AS ""ContactPhone"",
                         m.""EffectiveFrom"", m.""EffectiveUntil""
                  FROM ""FamilyMembers"" m
                  JOIN ""HouseholdAssignments"" h ON h.""Id"" = m.""HouseholdAssignmentId""
                    AND h.""SocietyId"" = m.""SocietyId""
                  WHERE m.""Id"" = @MemberId AND m.""SocietyId"" = @SocietyId
                    AND h.""FlatId"" = @FlatId",
                new { MemberId = memberId, SocietyId = societyId, FlatId = flatId },
                cancellationToken);
            if (row == null)
                return false;
            var today = _clock.IndiaToday();
            var end = CivilDate.FromDateTime(row.EffectiveFrom) <= today
                ? today
                : CivilDate.FromDateTime(row.EffectiveFrom);
            var updated = await _database.ExecuteAsync(
                @"UPDATE ""FamilyMembers"" SET ""EffectiveUntil"" = @End
                  WHERE ""Id"" = @MemberId AND ""SocietyId"" = @SocietyId",
                new { End = end, MemberId = memberId, SocietyId = societyId },
                cancellationToken);
            if (updated == 0)
                return false;
            await AuditAsync(actorId, traceId, societyId, "Remove",
                "HouseholdMember", memberId, cancellationToken);
            return true;
        }

        public async Task<TenantApprovalRequestSummary> SubmitTenantAsync(
            string actorId, string traceId, Guid societyId,
            TenantApprovalSubmission request, CancellationToken cancellationToken)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            _workflows.ValidateProfile(request.FullName, request.Email, request.Phone, null);
            _households.ValidatePeriod(request.EffectiveFrom, request.EffectiveUntil);
            _households.ValidateReason(request.Reason);
            var username = await RequireExpectedUsernameAsync(
                societyId, request.FlatId, request.Username, cancellationToken);
            if (await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""AspNetUsers""
                      WHERE ""NormalizedUserName"" = @Username",
                    new { Username = IdentityStore.Normalize(username) },
                    cancellationToken) != 0)
                throw new ResidentValidationException(
                    "An account with this username already exists.");
            await _database.BeginAsync(cancellationToken);
            try
            {
                await ValidateNoTenantOverlapAsync(
                    societyId, request.FlatId, request.EffectiveFrom,
                    request.EffectiveUntil, null, cancellationToken);
                var personId = Guid.NewGuid();
                var requestId = Guid.NewGuid();
                await AddAccountlessPersonAsync(
                    personId, societyId, request.FullName, request.Email, request.Phone,
                    cancellationToken);
                await ExecuteAsync(
                    @"INSERT INTO ""TenantApprovalRequests""
                      (""Id"", ""SocietyId"", ""FlatId"", ""PersonProfileId"", ""Username"",
                       ""ProposedEffectiveFrom"", ""ProposedEffectiveUntil"", ""Status"",
                       ""SubmittedBy"", ""SubmittedAt"", ""ReviewedBy"", ""ReviewedAt"",
                       ""DecisionReason"", ""BatchId"", ""AssignmentId"")
                      VALUES (@Id, @SocietyId, @FlatId, @PersonProfileId, @Username,
                              @EffectiveFrom, @EffectiveUntil, 'Pending',
                              @SubmittedBy, @SubmittedAt, NULL, NULL, @Reason, NULL, NULL)",
                    new
                    {
                        Id = requestId,
                        SocietyId = societyId,
                        FlatId = request.FlatId,
                        PersonProfileId = personId,
                        Username = username,
                        EffectiveFrom = request.EffectiveFrom,
                        EffectiveUntil = request.EffectiveUntil,
                        SubmittedBy = Guid.Parse(actorId),
                        SubmittedAt = _clock.UtcNow,
                        Reason = request.Reason.Trim()
                    }, cancellationToken);
                StageAudit(actorId, traceId, societyId, "SubmitTenantApproval",
                    "TenantApprovalRequest", requestId);
                var result = new TenantApprovalRequestSummary(
                    requestId, societyId, request.FlatId, personId, username,
                    request.FullName.Trim(), request.EffectiveFrom, request.EffectiveUntil,
                    TenantApprovalStatus.Pending.ToString(), null, null,
                    request.Reason.Trim(), _clock.UtcNow, null);
                await _database.CommitAsync(cancellationToken);
                return result;
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task<TenantBulkResult> SubmitTenantBulkAsync(
            string actorId, string traceId, Guid societyId,
            TenantBulkSubmission request, CancellationToken cancellationToken)
        {
            if (request == null || request.Items == null || request.Items.Count == 0)
                throw new ResidentValidationException(
                    "At least one tenant request is required.");
            var batchId = Guid.NewGuid();
            var results = new List<TenantBulkItemResult>();
            for (var index = 0; index < request.Items.Count; index++)
            {
                try
                {
                    var item = await SubmitTenantAsync(
                        actorId, traceId, societyId, request.Items[index],
                        cancellationToken);
                    await _database.ExecuteAsync(
                        @"UPDATE ""TenantApprovalRequests"" SET ""BatchId"" = @BatchId
                          WHERE ""Id"" = @Id AND ""SocietyId"" = @SocietyId",
                        new { BatchId = batchId, item.Id, SocietyId = societyId },
                        cancellationToken);
                    results.Add(new TenantBulkItemResult(
                        index,
                        item with { BatchId = batchId },
                        null));
                }
                catch (ResidentValidationException exception)
                {
                    results.Add(new TenantBulkItemResult(index, null, exception.Message));
                }
            }
            return new TenantBulkResult(batchId, results);
        }

        public async Task<IReadOnlyList<TenantApprovalRequestSummary>> ListPendingAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<TenantApprovalRow>(
                @"SELECT r.""Id"", r.""SocietyId"", r.""FlatId"", r.""PersonProfileId"",
                         r.""Username"", p.""FullName"", r.""ProposedEffectiveFrom"",
                         r.""ProposedEffectiveUntil"", r.""Status"", r.""BatchId"",
                         r.""AssignmentId"", r.""DecisionReason"", r.""SubmittedAt""
                  FROM ""TenantApprovalRequests"" r
                  JOIN ""Residents"" p ON p.""Id"" = r.""PersonProfileId""
                    AND p.""SocietyId"" = r.""SocietyId""
                  WHERE r.""SocietyId"" = @SocietyId AND r.""Status"" = 'Pending'
                  ORDER BY r.""SubmittedAt"", r.""Id""",
                new { SocietyId = societyId }, cancellationToken);
            return rows.Select(ProjectApproval).ToList();
        }

        public async Task<TenantApprovalRequestSummary> DecideAsync(
            string actorId, string traceId, Guid societyId, Guid requestId,
            TenantApprovalDecision decision, CancellationToken cancellationToken)
        {
            if (!await IsCommitteeMemberAsync(actorId, societyId, cancellationToken))
                throw new ResidentValidationException(
                    "An active managing committee member is required to decide a tenant request.");
            var status = _households.ParseTenantDecision(decision.Decision);
            _households.ValidateTenantDecision(status, decision.Reason);
            await _database.BeginAsync(cancellationToken);
            try
            {
                var request = await _database.QuerySingleOrDefaultAsync<TenantApprovalRow>(
                    @"SELECT r.""Id"", r.""SocietyId"", r.""FlatId"", r.""PersonProfileId"",
                             r.""Username"", p.""FullName"", r.""ProposedEffectiveFrom"",
                             r.""ProposedEffectiveUntil"", r.""Status"", r.""BatchId"",
                             r.""AssignmentId"", r.""DecisionReason"", r.""SubmittedAt""
                      FROM ""TenantApprovalRequests"" r WITH (UPDLOCK, HOLDLOCK)
                      JOIN ""Residents"" p ON p.""Id"" = r.""PersonProfileId""
                        AND p.""SocietyId"" = r.""SocietyId""
                      WHERE r.""Id"" = @RequestId AND r.""SocietyId"" = @SocietyId",
                    new { RequestId = requestId, SocietyId = societyId },
                    cancellationToken);
                if (request == null)
                {
                    await _database.CommitAsync(cancellationToken);
                    return null;
                }
                if (request.Status != TenantApprovalStatus.Pending.ToString())
                    throw new ResidentValidationException(
                        "Only a pending tenant request can be decided.");
                var from = CivilDate.FromDateTime(request.ProposedEffectiveFrom);
                var until = ToNullableDate(request.ProposedEffectiveUntil);
                await ValidateNoTenantOverlapAsync(
                    societyId, request.FlatId, from, until, requestId, cancellationToken);
                Guid? assignmentId = null;
                string temporaryPassword = null;
                if (status == TenantApprovalStatus.Approved &&
                    from <= _clock.IndiaToday())
                {
                    var resident = await QueryResidentAsync(
                        societyId, request.PersonProfileId, cancellationToken);
                    var activated = await AssignOnboardedCoreAsync(
                        actorId, traceId, societyId, request.FlatId, resident,
                        request.Username, AssignmentKind.Tenant, from, until,
                        request.DecisionReason ?? "Tenant approved", cancellationToken);
                    assignmentId = activated.Id;
                    temporaryPassword = activated.TemporaryPassword;
                }
                await ExecuteAsync(
                    @"UPDATE ""TenantApprovalRequests""
                      SET ""Status"" = @Status, ""ReviewedBy"" = @ReviewedBy,
                          ""ReviewedAt"" = @ReviewedAt, ""DecisionReason"" =
                            CASE WHEN @Status = 'Rejected' THEN @Reason ELSE ""DecisionReason"" END,
                          ""AssignmentId"" = @AssignmentId
                      WHERE ""Id"" = @Id AND ""SocietyId"" = @SocietyId",
                    new
                    {
                        Status = status.ToString(),
                        ReviewedBy = Guid.Parse(actorId),
                        ReviewedAt = _clock.UtcNow,
                        Reason = decision.Reason,
                        AssignmentId = assignmentId,
                        Id = requestId,
                        SocietyId = societyId
                    }, cancellationToken);
                StageAudit(actorId, traceId, societyId, "DecideTenantApproval",
                    "TenantApprovalRequest", requestId);
                var updated = request;
                updated.Status = status.ToString();
                updated.AssignmentId = assignmentId;
                updated.DecisionReason = status == TenantApprovalStatus.Rejected
                    ? decision.Reason
                    : request.DecisionReason;
                await _database.CommitAsync(cancellationToken);
                var result = ProjectApproval(updated);
                return temporaryPassword == null
                    ? result
                    : result with
                    {
                        TemporaryPassword = temporaryPassword,
                        PasswordChangeRequired = true
                    };
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        private async Task<PrimaryResidentResult> AssignPrimaryCoreAsync(
            string actorId, string traceId, Guid societyId, Guid flatId,
            PrimaryResidentRequest request, AssignmentKind kind,
            CancellationToken cancellationToken)
        {
            var username = await RequireExpectedUsernameAsync(
                societyId, flatId, request.Username, cancellationToken);
            Resident person;
            TenantApprovalRow approval = null;
            if (kind == AssignmentKind.Tenant)
            {
                approval = await _database.QuerySingleOrDefaultAsync<TenantApprovalRow>(
                    @"SELECT r.""Id"", r.""SocietyId"", r.""FlatId"", r.""PersonProfileId"",
                             r.""Username"", p.""FullName"", r.""ProposedEffectiveFrom"",
                             r.""ProposedEffectiveUntil"", r.""Status"", r.""BatchId"",
                             r.""AssignmentId"", r.""DecisionReason"", r.""SubmittedAt""
                      FROM ""TenantApprovalRequests"" r
                      JOIN ""Residents"" p ON p.""Id"" = r.""PersonProfileId""
                        AND p.""SocietyId"" = r.""SocietyId""
                      WHERE r.""Id"" = @Id AND r.""SocietyId"" = @SocietyId
                        AND r.""FlatId"" = @FlatId",
                    new
                    {
                        Id = request.ApprovalRequestId,
                        SocietyId = societyId,
                        FlatId = flatId
                    }, cancellationToken);
                if (approval == null ||
                    approval.Status != TenantApprovalStatus.Approved.ToString() ||
                    CivilDate.FromDateTime(approval.ProposedEffectiveFrom) != request.EffectiveFrom ||
                    !approval.Username.Equals(username, StringComparison.OrdinalIgnoreCase))
                    throw new ResidentValidationException(
                        "The tenant assignment requires its matching approved request.");
                person = await QueryResidentAsync(
                    societyId, approval.PersonProfileId, cancellationToken);
            }
            else
            {
                var personId = Guid.NewGuid();
                await AddAccountlessPersonAsync(
                    personId, societyId, request.FullName, request.Email, request.Phone,
                    cancellationToken);
                person = new Resident
                {
                    Id = personId,
                    SocietyId = societyId,
                    FullName = request.FullName.Trim(),
                    Email = _workflows.Normalize(request.Email),
                    Phone = _workflows.Normalize(request.Phone),
                    Status = ResidentStatus.Active
                };
            }
            var assignment = await AssignOnboardedCoreAsync(
                actorId, traceId, societyId, flatId, person, username, kind,
                request.EffectiveFrom, request.EffectiveUntil, request.Reason,
                cancellationToken);
            if (approval != null)
                await _database.ExecuteAsync(
                    @"UPDATE ""TenantApprovalRequests"" SET ""AssignmentId"" = @AssignmentId
                      WHERE ""Id"" = @Id AND ""SocietyId"" = @SocietyId",
                    new
                    {
                        AssignmentId = assignment.Id,
                        approval.Id,
                        SocietyId = societyId
                    }, cancellationToken);
            var status = await _database.ExecuteScalarAsync<string>(
                @"SELECT ""OccupancyStatus"" FROM ""Flats"" WHERE ""Id"" = @FlatId",
                new { FlatId = flatId }, cancellationToken);
            return new PrimaryResidentResult(
                person.Id, assignment.AccountId, username, assignment.Id, kind.ToString(),
                request.EffectiveFrom, request.EffectiveUntil, status,
                assignment.TemporaryPassword, true);
        }

        private async Task<OnboardedAssignment> AssignOnboardedCoreAsync(
            string actorId, string traceId, Guid societyId, Guid flatId, Resident person,
            string username, AssignmentKind kind, CivilDate from, CivilDate? until,
            string reason, CancellationToken cancellationToken)
        {
            if (person == null)
                throw new ResidentValidationException("The person profile does not exist.");
            if (person.UserId != null)
                throw new ResidentValidationException(
                    "The proposed tenant profile already has an account.");
            var duplicate = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""AspNetUsers""
                  WHERE ""NormalizedUserName"" = @Username",
                new { Username = IdentityStore.Normalize(username) }, cancellationToken);
            if (duplicate != 0)
                throw new ResidentValidationException(
                    "An account with this username already exists.");
            var temporaryPassword = _accounts.GenerateTemporaryPassword();
            var accountId = Guid.NewGuid();
            await InsertIdentityAndCredentialAsync(
                accountId, username, person.Email, temporaryPassword,
                cancellationToken);
            await ExecuteAsync(
                @"UPDATE ""Residents"" SET ""UserId"" = @UserId
                  WHERE ""Id"" = @PersonId AND ""SocietyId"" = @SocietyId",
                new
                {
                    UserId = accountId,
                    PersonId = person.Id,
                    SocietyId = societyId
                }, cancellationToken);
            var membershipId = Guid.NewGuid();
            await ExecuteAsync(
                @"INSERT INTO ""SocietyMemberships"" (""Id"", ""SocietyId"", ""UserId"", ""Status"")
                  VALUES (@Id, @SocietyId, @UserId, 'Active')",
                new
                {
                    Id = membershipId,
                    SocietyId = societyId,
                    UserId = accountId
                }, cancellationToken);
            await ExecuteAsync(
                @"INSERT INTO ""SocietyRoleAssignments""
                  (""Id"", ""MembershipId"", ""Role"", ""EffectiveFrom"", ""EffectiveUntil"")
                  VALUES (@Id, @MembershipId, @Role, @EffectiveFrom, @EffectiveUntil)",
                new
                {
                    Id = Guid.NewGuid(),
                    MembershipId = membershipId,
                    Role = kind == AssignmentKind.Owner
                        ? SocietyRoleNames.FlatOwner
                        : SocietyRoleNames.Tenant,
                    EffectiveFrom = from,
                    EffectiveUntil = until
                }, cancellationToken);
            var assignment = await CreateAssignmentCoreAsync(
                actorId, traceId, societyId, flatId, person.Id,
                accountId.ToString("D"), kind, from, until, reason,
                cancellationToken);
            return new OnboardedAssignment(
                assignment.Id, accountId.ToString("D"), temporaryPassword);
        }

        private async Task<OwnershipRecord> AssignExistingAsync(
            string actorId, string traceId, Guid societyId, Guid flatId,
            Resident resident, string username, AssignmentKind kind,
            CivilDate from, CivilDate? until, string reason,
            CancellationToken cancellationToken)
        {
            await RequireExpectedUsernameAsync(
                societyId, flatId, username, cancellationToken);
            await _database.BeginAsync(cancellationToken);
            try
            {
                var assignment = await CreateAssignmentCoreAsync(
                    actorId, traceId, societyId, flatId, resident.Id, resident.UserId,
                    kind, from, until, reason, cancellationToken);
                await _database.CommitAsync(cancellationToken);
                return new OwnershipRecord(
                    assignment.Id, flatId, resident.Id, from, until);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        private async Task<OnboardedAssignment> CreateAssignmentCoreAsync(
            string actorId, string traceId, Guid societyId, Guid flatId,
            Guid personId, string accountId, AssignmentKind kind, CivilDate from,
            CivilDate? until, string reason, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<AssignmentHistoryRow>(
                @"SELECT ""Id"", ""FlatId"", ""PersonProfileId"", ""Kind"",
                         ""EffectiveFrom"", ""EffectiveUntil""
                  FROM ""HouseholdAssignments"" WITH (UPDLOCK, HOLDLOCK)
                  WHERE ""SocietyId"" = @SocietyId
                    AND (""FlatId"" = @FlatId OR ""AccountId"" = @AccountId)",
                new
                {
                    SocietyId = societyId,
                    FlatId = flatId,
                    AccountId = Guid.Parse(accountId)
                }, cancellationToken);
            var flatRows = rows.Where(item => item.FlatId == flatId).ToList();
            _households.ValidateAssignmentPeriods(
                flatRows.Select(item => new HouseholdPeriod(
                    item.Id, CivilDate.FromDateTime(item.EffectiveFrom),
                    ToNullableDate(item.EffectiveUntil))),
                from, until, true);
            _households.ValidateAssignmentPeriods(
                rows.Where(item => item.FlatId != flatId).Select(item => new HouseholdPeriod(
                    item.Id, CivilDate.FromDateTime(item.EffectiveFrom),
                    ToNullableDate(item.EffectiveUntil))),
                from, until, false);
            var replacement = flatRows
                .Where(item => item.EffectiveUntil == null)
                .OrderByDescending(item => item.EffectiveFrom)
                .FirstOrDefault();
            if (replacement != null)
            {
                await ExecuteAsync(
                    @"UPDATE ""HouseholdAssignments""
                      SET ""EffectiveUntil"" = @EffectiveUntil, ""EndedBy"" = @ActorId,
                          ""EndedAt"" = @EndedAt, ""EndReason"" = @Reason
                      WHERE ""Id"" = @Id AND ""SocietyId"" = @SocietyId",
                    new
                    {
                        EffectiveUntil = from.AddDays(-1),
                        ActorId = Guid.Parse(actorId),
                        EndedAt = _clock.UtcNow,
                        Reason = reason.Trim(),
                        replacement.Id,
                        SocietyId = societyId
                    }, cancellationToken);
                StageAudit(actorId, traceId, societyId, "EndAssignment",
                    "HouseholdAssignment", replacement.Id);
            }
            var assignmentId = Guid.NewGuid();
            await ExecuteAsync(
                @"INSERT INTO ""HouseholdAssignments""
                  (""Id"", ""SocietyId"", ""FlatId"", ""PersonProfileId"", ""AccountId"",
                   ""Kind"", ""EffectiveFrom"", ""EffectiveUntil"", ""IsPrimary"",
                   ""CreatedAt"", ""CreatedBy"", ""EndedBy"", ""EndedAt"", ""EndReason"")
                  VALUES (@Id, @SocietyId, @FlatId, @PersonProfileId, @AccountId, @Kind,
                          @EffectiveFrom, @EffectiveUntil, 1, @CreatedAt, @CreatedBy,
                          NULL, NULL, NULL)",
                new
                {
                    Id = assignmentId,
                    SocietyId = societyId,
                    FlatId = flatId,
                    PersonProfileId = personId,
                    AccountId = Guid.Parse(accountId),
                    Kind = kind.ToString(),
                    EffectiveFrom = from,
                    EffectiveUntil = until,
                    CreatedAt = _clock.UtcNow,
                    CreatedBy = Guid.Parse(actorId)
                }, cancellationToken);
            await ExecuteAsync(
                @"UPDATE ""Flats"" SET ""OccupancyStatus"" = @Status
                  WHERE ""Id"" = @FlatId AND ""SocietyId"" = @SocietyId",
                new
                {
                    FlatId = flatId,
                    SocietyId = societyId,
                    Status = kind == AssignmentKind.Owner
                        ? FlatOccupancyStatus.OccupiedOwner.ToString()
                        : FlatOccupancyStatus.OccupiedTenant.ToString()
                }, cancellationToken);
            StageAudit(actorId, traceId, societyId, "CreateAssignment",
                "HouseholdAssignment", assignmentId);
            return new OnboardedAssignment(
                assignmentId, accountId, null);
        }

        private async Task<string> RequireExpectedUsernameAsync(
            Guid societyId, Guid flatId, string username,
            CancellationToken cancellationToken)
        {
            if (await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""LegacyAssignmentReconciliations""
                      WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                        AND ""ResolvedAt"" IS NULL",
                    new { SocietyId = societyId, FlatId = flatId },
                    cancellationToken) != 0)
            {
                throw new ResidentValidationException(
                    "The unit has ambiguous legacy assignments and must be reconciled first.");
            }
            var row = await _database.QuerySingleOrDefaultAsync<UnitUsernameRow>(
                @"SELECT s.""Prefix"" AS ""SocietyPrefix"", b.""Prefix"" AS ""BuildingPrefix"",
                         w.""Prefix"" AS ""WingPrefix"", f.""Identifier""
                  FROM ""Flats"" f
                  JOIN ""Floors"" fl ON fl.""Id"" = f.""FloorId"" AND fl.""SocietyId"" = f.""SocietyId""
                  JOIN ""Wings"" w ON w.""Id"" = fl.""WingId"" AND w.""SocietyId"" = f.""SocietyId""
                  JOIN ""Buildings"" b ON b.""Id"" = w.""BuildingId"" AND b.""SocietyId"" = f.""SocietyId""
                  JOIN ""Societies"" s ON s.""Id"" = f.""SocietyId""
                  WHERE f.""Id"" = @FlatId AND f.""SocietyId"" = @SocietyId",
                new { FlatId = flatId, SocietyId = societyId }, cancellationToken);
            if (row == null)
                throw new ResidentValidationException(
                    "The unit does not belong to this society.");
            var expected = _accounts.ResidentUsername(
                row.SocietyPrefix, row.BuildingPrefix, row.WingPrefix, row.Identifier);
            var normalized = _accounts.NormalizeUsername(username);
            if (!expected.Equals(normalized, StringComparison.OrdinalIgnoreCase))
                throw new ResidentValidationException(
                    "The username does not match the society and unit prefix convention.");
            return expected;
        }

        private async Task<HouseholdAssignmentRow> RequireCurrentAssignmentAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            var today = _clock.IndiaToday();
            var rows = await _database.QueryAsync<HouseholdAssignmentRow>(
                @"SELECT h.""Id"", h.""FlatId"", h.""PersonProfileId"", LOWER(CONVERT(nvarchar(36), h.""AccountId"")) AS ""AccountId"",
                         h.""Kind"", h.""EffectiveFrom"", h.""EffectiveUntil"", h.""EndReason"",
                         r.""FullName"" AS ""PersonName"", NULL AS ""UserName""
                  FROM ""HouseholdAssignments"" h
                  JOIN ""Residents"" r ON r.""Id"" = h.""PersonProfileId""
                    AND r.""SocietyId"" = h.""SocietyId""
                  WHERE h.""SocietyId"" = @SocietyId AND h.""FlatId"" = @FlatId
                    AND h.""EffectiveFrom"" <= @Today
                    AND (h.""EffectiveUntil"" IS NULL OR h.""EffectiveUntil"" >= @Today)",
                new { SocietyId = societyId, FlatId = flatId, Today = today },
                cancellationToken);
            if (rows.Count != 1)
                throw new ResidentValidationException(
                    "The unit does not have exactly one current primary assignment.");
            return rows[0];
        }

        private async Task ValidateNoTenantOverlapAsync(
            Guid societyId, Guid flatId, CivilDate from, CivilDate? until,
            Guid? ignoredRequestId, CancellationToken cancellationToken)
        {
            var assignments = await _database.QueryAsync<AssignmentHistoryRow>(
                @"SELECT ""Id"", ""FlatId"", ""PersonProfileId"", ""Kind"",
                         ""EffectiveFrom"", ""EffectiveUntil""
                  FROM ""HouseholdAssignments""
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId",
                new { SocietyId = societyId, FlatId = flatId }, cancellationToken);
            _households.ValidateAssignmentPeriods(
                assignments.Select(item => new HouseholdPeriod(
                    item.Id, CivilDate.FromDateTime(item.EffectiveFrom),
                    ToNullableDate(item.EffectiveUntil))),
                from, until, true);
            var requests = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""TenantApprovalRequests""
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                    AND (@IgnoredId IS NULL OR ""Id"" <> @IgnoredId)
                    AND ""Status"" IN ('Pending', 'Approved')
                    AND ""ProposedEffectiveFrom"" <= @End
                    AND (""ProposedEffectiveUntil"" IS NULL OR ""ProposedEffectiveUntil"" >= @From)",
                new
                {
                    SocietyId = societyId,
                    FlatId = flatId,
                    IgnoredId = ignoredRequestId,
                    From = from,
                    End = until ?? CivilDate.MaxValue
                }, cancellationToken);
            if (requests != 0)
                throw new ResidentValidationException(
                    "The proposed tenant period overlaps an assignment or request.");
        }

        private async Task<bool> IsCommitteeMemberAsync(
            string actorId, Guid societyId, CancellationToken cancellationToken)
        {
            return await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*)
                  FROM ""SocietyMemberships"" m
                  JOIN ""SocietyRoleAssignments"" a ON a.""MembershipId"" = m.""Id""
                  WHERE m.""SocietyId"" = @SocietyId AND m.""UserId"" = @UserId
                    AND m.""Status"" = 'Active' AND a.""Role"" = 'CommitteeMember'
                    AND a.""EffectiveFrom"" <= @Today
                    AND (a.""EffectiveUntil"" IS NULL OR a.""EffectiveUntil"" >= @Today)",
                new
                {
                    SocietyId = societyId,
                    UserId = Guid.Parse(actorId),
                    Today = _clock.IndiaToday()
                }, cancellationToken) != 0;
        }

        private async Task InsertIdentityAndCredentialAsync(
            Guid userId, string username, string email, string password,
            CancellationToken cancellationToken)
        {
            await ExecuteAsync(
                @"INSERT INTO ""AspNetUsers""
                  (""Id"", ""AccessFailedCount"", ""ConcurrencyStamp"", ""Email"", ""EmailConfirmed"",
                   ""LockoutEnabled"", ""LockoutEnd"", ""NormalizedEmail"", ""NormalizedUserName"",
                   ""PasswordHash"", ""PhoneNumberConfirmed"", ""SecurityStamp"",
                   ""TwoFactorEnabled"", ""UserName"")
                  VALUES (@Id, 0, @ConcurrencyStamp, @Email, 0, 1, NULL, @NormalizedEmail,
                          @NormalizedUsername, @PasswordHash, 0, @SecurityStamp, 0, @Username)",
                new
                {
                    Id = userId,
                    ConcurrencyStamp = Guid.NewGuid().ToString("N"),
                    Email = email,
                    NormalizedEmail = string.IsNullOrWhiteSpace(email)
                        ? null
                        : IdentityStore.Normalize(email),
                    NormalizedUsername = IdentityStore.Normalize(username),
                    Username = username,
                    PasswordHash = IdentityPasswordHasher.Hash(password),
                    SecurityStamp = Guid.NewGuid().ToString("D")
                }, cancellationToken);
            await ExecuteAsync(
                @"INSERT INTO ""AccountCredentialStates""
                  (""UserId"", ""MustChangePassword"", ""InitialPasswordIssuedAt"",
                   ""PasswordChangedAt"", ""LastResetBy"", ""LastResetAt"")
                  VALUES (@UserId, 1, @IssuedAt, NULL, NULL, NULL)",
                new { UserId = userId, IssuedAt = _clock.UtcNow }, cancellationToken);
        }

        private async Task AddAccountlessPersonAsync(
            Guid id, Guid societyId, string fullName, string email, string phone,
            CancellationToken cancellationToken)
        {
            await ExecuteAsync(
                @"INSERT INTO ""Residents""
                  (""Id"", ""SocietyId"", ""UserId"", ""FullName"", ""Email"", ""Phone"",
                   ""EmergencyContact"", ""Status"")
                  VALUES (@Id, @SocietyId, NULL, @FullName, @Email, @Phone, NULL, 'Active')",
                new
                {
                    Id = id,
                    SocietyId = societyId,
                    FullName = fullName.Trim(),
                    Email = _workflows.Normalize(email),
                    Phone = _workflows.Normalize(phone)
                }, cancellationToken);
        }

        private static TenantApprovalRequestSummary ProjectApproval(TenantApprovalRow row)
        {
            return new TenantApprovalRequestSummary(
                row.Id, row.SocietyId, row.FlatId, row.PersonProfileId, row.Username,
                row.FullName, CivilDate.FromDateTime(row.ProposedEffectiveFrom),
                ToNullableDate(row.ProposedEffectiveUntil), row.Status, row.BatchId,
                row.AssignmentId, row.DecisionReason ?? string.Empty, row.SubmittedAt,
                row.Status == TenantApprovalStatus.Approved.ToString()
                    ? row.DecisionReason
                    : null);
        }

        private Task<Resident> QueryResidentAsync(
            Guid societyId, Guid residentId, CancellationToken cancellationToken)
        {
            return _database.QuerySingleOrDefaultAsync<ResidentRow>(
                @"SELECT ""Id"", ""SocietyId"", LOWER(CONVERT(nvarchar(36), ""UserId"")) AS ""UserId"",
                         ""FullName"", ""Email"", ""Phone"", ""EmergencyContact"", ""Status""
                  FROM ""Residents"" WHERE ""Id"" = @Id AND ""SocietyId"" = @SocietyId",
                new { Id = residentId, SocietyId = societyId }, cancellationToken)
                .ContinueWith(task => ToResident(task.Result), cancellationToken);
        }

        private async Task<HashSet<string>> VisibleFieldsAsync(
            Guid societyId, IReadOnlyList<string> roles,
            CancellationToken cancellationToken)
        {
            var rules = await ListDirectoryRulesAsync(societyId, cancellationToken);
            return _workflows.VisibleFields(roles, rules);
        }

        private async Task RequireIdentityAsync(
            string userId, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(userId, out var userGuid) ||
                await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""AspNetUsers"" WHERE ""Id"" = @UserId",
                    new { UserId = userGuid }, cancellationToken) == 0)
                throw new ResidentValidationException(
                    "The linked user account does not exist.");
        }

        private async Task RequireResidentAsync(
            Guid societyId, Guid residentId, CancellationToken cancellationToken)
        {
            if (!await ContainsResidentAsync(societyId, residentId, cancellationToken))
                throw new ResidentValidationException(
                    "The resident does not belong to this society.");
        }

        private async Task RequireFlatAndResidentAsync(
            Guid societyId, Guid flatId, Guid residentId,
            CancellationToken cancellationToken)
        {
            if (await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""Flats""
                      WHERE ""SocietyId"" = @SocietyId AND ""Id"" = @FlatId",
                    new { SocietyId = societyId, FlatId = flatId },
                    cancellationToken) == 0)
                throw new ResidentValidationException(
                    "The flat does not belong to this society.");
            await RequireResidentAsync(societyId, residentId, cancellationToken);
        }

        private async Task ExecuteAsync(
            string sql, object parameters, CancellationToken cancellationToken)
        {
            if (await _database.ExecuteAsync(sql, parameters, cancellationToken) != 1)
                throw new InvalidOperationException(
                    "The expected database change was not made.");
        }

        private void StageAudit(
            string actorId, string traceId, Guid societyId, string action,
            string resource, Guid resourceId)
        {
            _audit.Stage(new AuditEvent
            {
                Id = Guid.NewGuid(),
                ActorId = actorId,
                SocietyId = societyId,
                Action = action,
                ResourceType = resource,
                ResourceId = resourceId,
                OccurredAt = _clock.UtcNow,
                Outcome = AuditOutcome.Succeeded,
                TraceId = traceId
            });
        }

        private async Task AuditAsync(
            string actorId, string traceId, Guid societyId, string action,
            string resource, Guid resourceId, CancellationToken cancellationToken)
        {
            StageAudit(actorId, traceId, societyId, action, resource, resourceId);
            await _database.FlushAuditAsync(cancellationToken);
        }

        private static Resident ToResident(ResidentRow row)
        {
            if (row == null)
                return null;
            return new Resident
            {
                Id = row.Id,
                SocietyId = row.SocietyId,
                UserId = row.UserId,
                FullName = row.FullName,
                Email = row.Email,
                Phone = row.Phone,
                EmergencyContact = row.EmergencyContact,
                Status = (ResidentStatus)Enum.Parse(
                    typeof(ResidentStatus), row.Status)
            };
        }

        private static CivilDate ToDate(DateTime? value)
        {
            return value.HasValue
                ? CivilDate.FromDateTime(value.Value)
                : default(CivilDate);
        }

        private static CivilDate? ToNullableDate(DateTime? value)
        {
            return value.HasValue
                ? CivilDate.FromDateTime(value.Value)
                : (CivilDate?)null;
        }

        private class AssignmentHistoryRow
        {
            public Guid Id { get; set; }
            public Guid FlatId { get; set; }
            public Guid PersonProfileId { get; set; }
            public string Kind { get; set; }
            public DateTime EffectiveFrom { get; set; }
            public DateTime? EffectiveUntil { get; set; }
        }

        private sealed class HouseholdFlatRow
        {
            public string Identifier { get; set; }
            public string OccupancyStatus { get; set; }
        }

        private sealed class HouseholdAssignmentRow : AssignmentHistoryRow
        {
            public string AccountId { get; set; }
            public string EndReason { get; set; }
            public string PersonName { get; set; }
            public string UserName { get; set; }
        }

        private sealed class HouseholdMemberRow
        {
            public Guid Id { get; set; }
            public Guid? PersonProfileId { get; set; }
            public string Name { get; set; }
            public string Relationship { get; set; }
            public string ContactEmail { get; set; }
            public string ContactPhone { get; set; }
            public DateTime EffectiveFrom { get; set; }
            public DateTime? EffectiveUntil { get; set; }
        }

        private sealed class TenantApprovalRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public Guid FlatId { get; set; }
            public Guid PersonProfileId { get; set; }
            public string Username { get; set; }
            public string FullName { get; set; }
            public DateTime ProposedEffectiveFrom { get; set; }
            public DateTime? ProposedEffectiveUntil { get; set; }
            public string Status { get; set; }
            public Guid? BatchId { get; set; }
            public Guid? AssignmentId { get; set; }
            public string DecisionReason { get; set; }
            public DateTimeOffset SubmittedAt { get; set; }
        }

        private sealed class UnitUsernameRow
        {
            public string SocietyPrefix { get; set; }
            public string BuildingPrefix { get; set; }
            public string WingPrefix { get; set; }
            public string Identifier { get; set; }
        }

        private sealed class OnboardedAssignment
        {
            public OnboardedAssignment(Guid id, string accountId, string temporaryPassword)
            {
                Id = id;
                AccountId = accountId;
                TemporaryPassword = temporaryPassword;
            }

            public Guid Id { get; private set; }
            public string AccountId { get; private set; }
            public string TemporaryPassword { get; private set; }
        }

        private sealed class ResidentRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public string UserId { get; set; }
            public string FullName { get; set; }
            public string Email { get; set; }
            public string Phone { get; set; }
            public string EmergencyContact { get; set; }
            public string Status { get; set; }
        }

        private sealed class OwnershipRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public Guid FlatId { get; set; }
            public Guid ResidentId { get; set; }
            public DateTime EffectiveFrom { get; set; }
            public DateTime? EffectiveUntil { get; set; }
        }

        private sealed class OccupancyRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public Guid FlatId { get; set; }
            public Guid ResidentId { get; set; }
            public string OccupantType { get; set; }
            public DateTime MoveInDate { get; set; }
            public DateTime? MoveOutDate { get; set; }
        }

        private sealed class FlatRelationshipRow
        {
            public Guid Id { get; set; }
            public Guid FlatId { get; set; }
            public string BuildingName { get; set; }
            public string WingName { get; set; }
            public string Flat { get; set; }
            public string Owner { get; set; }
            public DateTime? OccupiedDate { get; set; }
            public DateTime? OccupationEndDate { get; set; }
        }
    }
}
