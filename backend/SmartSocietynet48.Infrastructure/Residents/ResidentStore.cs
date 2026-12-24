using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Residents;
using SmartSociety.Application.Stores;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Residents
{
    public sealed class ResidentStore : IResidentStore, IResidentService
    {
        private readonly DatabaseScope _database;
        private readonly SmartSociety.Application.Auditing.IAuditWriter _audit;
        private readonly IClock _clock;
        private readonly ResidentWorkflows _workflows;

        public ResidentStore(
            DatabaseScope database,
            SmartSociety.Application.Auditing.IAuditWriter audit,
            IClock clock,
            ResidentWorkflows workflows)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _audit = audit ?? throw new ArgumentNullException(nameof(audit));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _workflows = workflows ?? throw new ArgumentNullException(nameof(workflows));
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
            var rows = await ListOwnershipsAsync(societyId, flatId, cancellationToken);
            return rows.Select(row => new OwnershipRecord(
                row.Id, row.FlatId, row.ResidentId, row.EffectiveFrom,
                row.EffectiveUntil)).ToList();
        }

        public async Task<OwnershipRecord> AddOwnershipAsync(
            string actorId, string traceId, Guid societyId, Guid flatId,
            Guid residentId, CivilDate effectiveFrom, CivilDate? effectiveUntil,
            CancellationToken cancellationToken)
        {
            _workflows.ValidatePeriod(effectiveFrom, effectiveUntil, "Ownership");
            await RequireFlatAndResidentAsync(
                societyId, flatId, residentId, cancellationToken);
            var history = await ListOwnershipsAsync(
                societyId, flatId, cancellationToken);
            var transition = _workflows.PlanNewPeriod(
                history.Where(item => item.ResidentId == residentId)
                    .Select(item => new CivilPeriod(
                        item.Id, item.EffectiveFrom, item.EffectiveUntil)).ToList(),
                effectiveFrom, effectiveUntil, "Ownership");
            await _database.BeginAsync(cancellationToken);
            try
            {
                if (transition.ClosesExisting)
                    await _database.ExecuteAsync(
                        @"UPDATE ""Ownerships"" SET ""EffectiveUntil"" = @EffectiveUntil
                          WHERE ""Id"" = @Id",
                        new
                        {
                            Id = transition.ExistingId,
                            EffectiveUntil = effectiveFrom.AddDays(-1)
                        }, cancellationToken);
                var result = new OwnershipRecord(
                    Guid.NewGuid(), flatId, residentId, effectiveFrom, effectiveUntil);
                await ExecuteAsync(
                    @"INSERT INTO ""Ownerships""
                      (""Id"", ""SocietyId"", ""FlatId"", ""ResidentId"",
                       ""EffectiveFrom"", ""EffectiveUntil"")
                      VALUES (@Id, @SocietyId, @FlatId, @ResidentId,
                              @EffectiveFrom, @EffectiveUntil)",
                    new
                    {
                        result.Id,
                        SocietyId = societyId,
                        result.FlatId,
                        result.ResidentId,
                        result.EffectiveFrom,
                        result.EffectiveUntil
                    }, cancellationToken);
                StageAudit(
                    actorId, traceId, societyId, "Create", "Ownership", result.Id);
                await _database.CommitAsync(cancellationToken);
                return result;
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        async Task<IReadOnlyList<OccupancyRecord>> IResidentService.ListOccupanciesAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            var rows = await ListOccupanciesAsync(societyId, flatId, cancellationToken);
            return rows.Select(row => new OccupancyRecord(
                row.Id, row.FlatId, row.ResidentId, row.OccupantType,
                row.MoveInDate, row.MoveOutDate)).ToList();
        }

        public async Task<OccupancyRecord> AddOccupancyAsync(
            string actorId, string traceId, Guid societyId, Guid flatId,
            Guid residentId, string occupantType, CivilDate moveInDate,
            CivilDate? moveOutDate, CancellationToken cancellationToken)
        {
            _workflows.ValidateText(occupantType, 100, "occupantType");
            _workflows.ValidatePeriod(moveInDate, moveOutDate, "Occupancy");
            await RequireFlatAndResidentAsync(
                societyId, flatId, residentId, cancellationToken);
            var history = await ListOccupanciesAsync(
                societyId, flatId, cancellationToken);
            var transition = _workflows.PlanNewPeriod(
                history.Where(item => item.ResidentId == residentId)
                    .Select(item => new CivilPeriod(
                        item.Id, item.MoveInDate, item.MoveOutDate)).ToList(),
                moveInDate, moveOutDate, "Occupancy");
            await _database.BeginAsync(cancellationToken);
            try
            {
                if (transition.ClosesExisting)
                    await _database.ExecuteAsync(
                        @"UPDATE ""Occupancies"" SET ""MoveOutDate"" = @MoveOutDate
                          WHERE ""Id"" = @Id",
                        new
                        {
                            Id = transition.ExistingId,
                            MoveOutDate = moveInDate.AddDays(-1)
                        }, cancellationToken);
                var result = new OccupancyRecord(
                    Guid.NewGuid(), flatId, residentId, occupantType.Trim(),
                    moveInDate, moveOutDate);
                await ExecuteAsync(
                    @"INSERT INTO ""Occupancies""
                      (""Id"", ""SocietyId"", ""FlatId"", ""ResidentId"", ""OccupantType"",
                       ""MoveInDate"", ""MoveOutDate"")
                      VALUES (@Id, @SocietyId, @FlatId, @ResidentId, @OccupantType,
                              @MoveInDate, @MoveOutDate)",
                    new
                    {
                        result.Id,
                        SocietyId = societyId,
                        result.FlatId,
                        result.ResidentId,
                        result.OccupantType,
                        MoveInDate = result.MoveInDate,
                        MoveOutDate = result.MoveOutDate
                    }, cancellationToken);
                StageAudit(
                    actorId, traceId, societyId, "Create", "Occupancy", result.Id);
                await _database.CommitAsync(cancellationToken);
                return result;
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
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
                  LEFT JOIN ""Ownerships"" o ON o.""FlatId"" = f.""Id"" AND o.""SocietyId"" = f.""SocietyId""
                  LEFT JOIN ""Residents"" r ON r.""Id"" = o.""ResidentId"" AND r.""SocietyId"" = f.""SocietyId""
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
