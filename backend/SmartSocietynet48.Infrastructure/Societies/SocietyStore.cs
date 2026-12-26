using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Identity;
using SmartSociety.Application.Societies;
using SmartSociety.Application.Stores;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Societies;
using SmartSocietynet48.Infrastructure.Identity;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Societies
{
    public sealed class SocietyStore : ISocietyStore, ISocietyService
    {
        private readonly DatabaseScope _database;
        private readonly SmartSociety.Application.Auditing.IAuditWriter _audit;
        private readonly IClock _clock;
        private readonly SocietyWorkflows _workflows;

        public SocietyStore(
            DatabaseScope database,
            SmartSociety.Application.Auditing.IAuditWriter audit,
            IClock clock,
            SocietyWorkflows workflows)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _audit = audit ?? throw new ArgumentNullException(nameof(audit));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _workflows = workflows ?? throw new ArgumentNullException(nameof(workflows));
        }

        public Task<Society> FindAsync(Guid societyId, CancellationToken cancellationToken)
        {
            return _database.QuerySingleOrDefaultAsync<Society>(
                @"SELECT ""Id"", ""Name"", ""Prefix"", ""PrefixNormalized"", ""Address"",
                         ""FinancialYearDefinition"", ""Status""
                  FROM ""Societies"" WHERE ""Id"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
        }

        public async Task<IReadOnlyList<SocietyMembership>> ListMembershipsAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<MembershipRow>(
                @"SELECT ""Id"", ""SocietyId"", LOWER(CONVERT(nvarchar(36), ""UserId"")) AS ""UserId"", ""Status""
                  FROM ""SocietyMemberships"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            return rows.Select(ToMembership).ToList();
        }

        public async Task<IReadOnlyList<SocietyRoleAssignment>> ListRoleAssignmentsAsync(
            Guid societyId, string userId, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<RoleAssignmentRow>(
                @"SELECT a.""Id"", a.""MembershipId"", a.""Role"",
                         a.""EffectiveFrom"", a.""EffectiveUntil""
                  FROM ""SocietyRoleAssignments"" a
                  JOIN ""SocietyMemberships"" m ON m.""Id"" = a.""MembershipId""
                  WHERE m.""SocietyId"" = @SocietyId AND m.""UserId"" = @UserId",
                new { SocietyId = societyId, UserId = Guid.Parse(userId) }, cancellationToken);
            return rows.Select(ToAssignment).ToList();
        }

        public async Task<IReadOnlyList<RolePermission>> ListPermissionsAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            return (await _database.QueryAsync<RolePermission>(
                @"SELECT ""Id"", ""SocietyId"", ""Role"", ""Resource"", ""Action""
                  FROM ""RolePermissions"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken)).ToList();
        }

        public async Task<IReadOnlyList<string>> ResolveEffectiveRolesAsync(
            Guid societyId, string userId, CivilDate asOfDate,
            CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<RoleAssignmentRow>(
                @"SELECT a.""Id"", a.""MembershipId"", a.""Role"",
                         a.""EffectiveFrom"", a.""EffectiveUntil""
                  FROM ""SocietyRoleAssignments"" a
                  JOIN ""SocietyMemberships"" m ON m.""Id"" = a.""MembershipId""
                  WHERE m.""SocietyId"" = @SocietyId AND m.""UserId"" = @UserId
                    AND m.""Status"" = 'Active' AND a.""EffectiveFrom"" <= @AsOf
                    AND (a.""EffectiveUntil"" IS NULL OR a.""EffectiveUntil"" >= @AsOf)",
                new { SocietyId = societyId, UserId = Guid.Parse(userId), AsOf = asOfDate.ToDateTime() },
                cancellationToken);
            return rows.Select(item => item.Role).Distinct(StringComparer.Ordinal)
                .OrderBy(item => item, StringComparer.Ordinal).ToList();
        }

        public Task AddSocietyAsync(Society society, CancellationToken cancellationToken)
        {
            return ExecuteAsync(
                @"INSERT INTO ""Societies""
                  (""Id"", ""Name"", ""Prefix"", ""PrefixNormalized"", ""Address"",
                   ""FinancialYearDefinition"", ""Status"")
                  VALUES (@Id, @Name, @Prefix, @PrefixNormalized, @Address,
                          @FinancialYearDefinition, @Status)",
                society, cancellationToken);
        }

        public Task AddMembershipAsync(
            SocietyMembership membership, CancellationToken cancellationToken)
        {
            return ExecuteAsync(
                @"INSERT INTO ""SocietyMemberships""
                  (""Id"", ""SocietyId"", ""UserId"", ""Status"")
                  VALUES (@Id, @SocietyId, @UserId, @Status)",
                new
                {
                    membership.Id,
                    membership.SocietyId,
                    UserId = Guid.Parse(membership.UserId),
                    Status = membership.Status.ToString()
                }, cancellationToken);
        }

        public Task AddRoleAssignmentAsync(
            SocietyRoleAssignment assignment, CancellationToken cancellationToken)
        {
            return ExecuteAsync(
                @"INSERT INTO ""SocietyRoleAssignments""
                  (""Id"", ""MembershipId"", ""Role"", ""EffectiveFrom"", ""EffectiveUntil"")
                  VALUES (@Id, @MembershipId, @Role, @EffectiveFrom, @EffectiveUntil)",
                assignment, cancellationToken);
        }

        public async Task<SocietyCreated> RegisterAsync(
            string actorId, SocietyRegistration request, CancellationToken cancellationToken)
        {
            request = _workflows.NormalizeAndValidateRegistration(request);
            var accounts = new AccountWorkflows();
            var username = accounts.AdministratorUsername(request.Prefix);
            var temporaryPassword = accounts.GenerateTemporaryPassword();
            var society = new Society
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Prefix = request.Prefix,
                PrefixNormalized = request.Prefix.ToUpperInvariant(),
                Address = request.Address,
                FinancialYearDefinition = request.FinancialYearDefinition,
                Status = "Active"
            };
            var duplicate = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""Societies""
                  WHERE ""PrefixNormalized"" = @PrefixNormalized
                     OR EXISTS (
                         SELECT 1 FROM ""AspNetUsers""
                         WHERE ""NormalizedUserName"" = @Username)",
                new
                {
                    PrefixNormalized = society.PrefixNormalized,
                    Username = IdentityStore.Normalize(username)
                }, cancellationToken);
            if (duplicate != 0)
                throw new SocietyValidationException(
                    "The society prefix or default administrator username already exists.");

            await _database.BeginAsync(cancellationToken);
            try
            {
                var userId = Guid.NewGuid().ToString("D");
                await AddSocietyAsync(society, cancellationToken);
                await InsertIdentityUserAsync(
                    userId, username, null, temporaryPassword, cancellationToken);
                await AddCredentialStateAsync(
                    userId, true, null, null, _clock.UtcNow, cancellationToken);
                var membership = new SocietyMembership
                {
                    Id = Guid.NewGuid(),
                    SocietyId = society.Id,
                    UserId = userId,
                    Status = SocietyMembershipStatus.Active
                };
                await AddMembershipAsync(membership, cancellationToken);
                await AddRoleAssignmentAsync(new SocietyRoleAssignment
                {
                    Id = Guid.NewGuid(),
                    MembershipId = membership.Id,
                    Role = SocietyRoleNames.SocietyAdministrator,
                    EffectiveFrom = _workflows.Today
                }, cancellationToken);
                foreach (var permission in _workflows.DefaultSocietyPermissions())
                {
                    await _database.ExecuteAsync(
                        @"INSERT INTO ""RolePermissions""
                          (""Id"", ""SocietyId"", ""Role"", ""Resource"", ""Action"")
                          VALUES (@Id, @SocietyId, @Role, @Resource, @Action)",
                        new
                        {
                            Id = Guid.NewGuid(),
                            SocietyId = society.Id,
                            permission.Role,
                            permission.Resource,
                            permission.Action
                        }, cancellationToken);
                }
                StageAudit(
                    actorId,
                    null,
                    "CreateSocietyWithAdministrator",
                    "Society",
                    society.Id,
                    society.Id);
                await _database.CommitAsync(cancellationToken);
                return new SocietyCreated(
                    society.Id,
                    society.Name,
                    new SocietyAdministratorCredential(
                        userId, username, temporaryPassword, true));
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task<SocietyPage<SocietyCreated>> ListRegisteredAsync(
            int page, int pageSize, CancellationToken cancellationToken)
        {
            var offset = _workflows.CheckedOffset(page, pageSize);
            var items = await _database.QueryAsync<SocietyCreated>(
                @"SELECT ""Id"", ""Name"" FROM ""Societies""
                  ORDER BY ""Name"", ""Id"" OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                new { Offset = offset, PageSize = pageSize }, cancellationToken);
            var total = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""Societies""", null, cancellationToken);
            return new SocietyPage<SocietyCreated>(items, page, pageSize, total);
        }

        public async Task<InitialAdministratorCreated> CreateInitialAdministratorAsync(
            string actorId, string traceId, Guid societyId, string email, string password,
            CancellationToken cancellationToken)
        {
            _workflows.ValidateInitialAdministrator(email, password);
            string passwordError;
            if (!IdentityPasswordHasher.TryValidatePassword(
                    password, out passwordError))
                throw new SocietyValidationException(passwordError);
            await RequireSocietyAsync(societyId, cancellationToken);
            if (await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""SocietyRoleAssignments"" a
                      JOIN ""SocietyMemberships"" m ON m.""Id"" = a.""MembershipId""
                      WHERE m.""SocietyId"" = @SocietyId AND a.""Role"" = @Role",
                    new { SocietyId = societyId, Role = SocietyRoleNames.SocietyAdministrator },
                    cancellationToken) != 0)
                throw new SocietyValidationException(
                    "The society already has a society administrator. Add later users through memberships.");

            var normalized = IdentityStore.Normalize(email.Trim());
            if (await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""AspNetUsers"" WHERE ""NormalizedEmail"" = @Email
                      AND DATALENGTH(""NormalizedEmail"") = DATALENGTH(@Email)",
                    new { Email = normalized }, cancellationToken) != 0)
                throw new SocietyValidationException("An account with this email already exists.");

            await _database.BeginAsync(cancellationToken);
            try
            {
                var userId = Guid.NewGuid().ToString("D");
                await InsertIdentityUserAsync(
                    userId, email.Trim(), email.Trim(), password, cancellationToken);
                var membershipId = Guid.NewGuid();
                await AddMembershipAsync(new SocietyMembership
                {
                    Id = membershipId,
                    SocietyId = societyId,
                    UserId = userId,
                    Status = SocietyMembershipStatus.Active
                }, cancellationToken);
                await AddRoleAssignmentAsync(new SocietyRoleAssignment
                {
                    Id = Guid.NewGuid(),
                    MembershipId = membershipId,
                    Role = SocietyRoleNames.SocietyAdministrator,
                    EffectiveFrom = _workflows.Today
                }, cancellationToken);
                foreach (var permission in _workflows.DefaultSocietyPermissions())
                {
                    await _database.ExecuteAsync(
                        @"IF NOT EXISTS (
                              SELECT 1 FROM ""RolePermissions"" WITH (UPDLOCK, HOLDLOCK)
                              WHERE ""SocietyId"" = @SocietyId AND ""Role"" = @Role
                                AND ""Resource"" = @Resource AND DATALENGTH(""Resource"") = DATALENGTH(@Resource)
                                AND ""Action"" = @Action AND DATALENGTH(""Action"") = DATALENGTH(@Action))
                          INSERT INTO ""RolePermissions""
                          (""Id"", ""SocietyId"", ""Role"", ""Resource"", ""Action"")
                          VALUES (@Id, @SocietyId, @Role, @Resource, @Action)",
                        new
                        {
                            Id = Guid.NewGuid(),
                            SocietyId = societyId,
                            permission.Role,
                            permission.Resource,
                            permission.Action
                        }, cancellationToken);
                }
                StageAudit(actorId, traceId, "Create", "InitialSocietyAdministrator",
                    membershipId, societyId);
                await _database.CommitAsync(cancellationToken);
                return new InitialAdministratorCreated(userId, email.Trim(), membershipId);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task<SocietyUserCreated> CreateUserAsync(
            string actorId, string traceId, Guid societyId, SocietyUserCreation request,
            CancellationToken cancellationToken)
        {
            request = _workflows.ValidateUserCreation(request, actorId);
            var temporaryPassword = new AccountWorkflows().GenerateTemporaryPassword();
            await RequireSocietyAsync(societyId, cancellationToken);
            if (request.Role == SocietyRoleNames.SocietyAdministrator ||
                request.Role == SocietyRoleNames.Treasurer)
            {
                var societyPrefix = await _database.ExecuteScalarAsync<string>(
                    @"SELECT ""Prefix"" FROM ""Societies"" WHERE ""Id"" = @SocietyId",
                    new { SocietyId = societyId }, cancellationToken);
                var expected = new AccountWorkflows()
                    .SocietyRoleUsername(societyPrefix, request.Role);
                if (!string.Equals(
                        request.Username,
                        expected,
                        StringComparison.OrdinalIgnoreCase))
                    throw new SocietyValidationException(
                        "The username for this role must be " + expected + ".");
            }
            var existing = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""AspNetUsers""
                  WHERE ""NormalizedUserName"" = @Username
                    AND DATALENGTH(""NormalizedUserName"") = DATALENGTH(@Username)",
                new { Username = IdentityStore.Normalize(request.Username) }, cancellationToken);
            if (existing != 0)
                throw new SocietyValidationException("An account with this username already exists.");
            var canCreate = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*)
                  FROM ""SocietyMemberships"" m
                  JOIN ""SocietyRoleAssignments"" a ON a.""MembershipId"" = m.""Id""
                  JOIN ""RolePermissions"" p ON p.""SocietyId"" = m.""SocietyId"" AND p.""Role"" = a.""Role""
                  WHERE m.""SocietyId"" = @SocietyId AND m.""UserId"" = @ActorId
                    AND m.""Status"" = 'Active' AND a.""Role"" = @Role
                    AND p.""Resource"" = 'SocietyMembership' AND p.""Action"" = 'Create'
                    AND DATALENGTH(p.""Resource"") = DATALENGTH(N'SocietyMembership')
                    AND DATALENGTH(p.""Action"") = DATALENGTH(N'Create')
                    AND a.""EffectiveFrom"" <= @Today
                    AND (a.""EffectiveUntil"" IS NULL OR a.""EffectiveUntil"" >= @Today)",
                new
                {
                    SocietyId = societyId,
                    ActorId = Guid.Parse(actorId),
                    Role = SocietyRoleNames.SocietyAdministrator,
                    Today = _workflows.Today.ToDateTime()
                }, cancellationToken);
            if (canCreate == 0)
                throw new SocietyValidationException(
                    "An active, effective society administrator grant is required.");

            await _database.BeginAsync(cancellationToken);
            try
            {
                var userId = Guid.NewGuid().ToString("D");
                await InsertIdentityUserAsync(
                    userId, request.Username, request.Email, temporaryPassword,
                    cancellationToken);
                await AddCredentialStateAsync(
                    userId, true, null, null, _clock.UtcNow, cancellationToken);
                var membershipId = Guid.NewGuid();
                await AddMembershipAsync(new SocietyMembership
                {
                    Id = membershipId,
                    SocietyId = societyId,
                    UserId = userId,
                    Status = SocietyMembershipStatus.Active
                }, cancellationToken);
                await AddRoleAssignmentAsync(new SocietyRoleAssignment
                {
                    Id = Guid.NewGuid(),
                    MembershipId = membershipId,
                    Role = request.Role,
                    EffectiveFrom = request.EffectiveFrom,
                    EffectiveUntil = request.EffectiveUntil
                }, cancellationToken);
                StageAudit(actorId, traceId, "Create", "SocietyMembership",
                    membershipId, societyId);
                await _database.CommitAsync(cancellationToken);
                return new SocietyUserCreated(
                    userId, request.Username, temporaryPassword,
                    membershipId, request.Role, "Active",
                    request.EffectiveFrom, request.EffectiveUntil);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task<MembershipRecord> UpdateMembershipAsync(
            string actorId,
            string traceId,
            Guid societyId,
            Guid membershipId,
            string role,
            CivilDate effectiveFrom,
            CivilDate? effectiveUntil,
            CancellationToken cancellationToken)
        {
            _workflows.ValidateEffectivePeriod(effectiveFrom, effectiveUntil);
            if (!SocietyRoleNames.Assignable.Contains(role))
                throw new SocietyValidationException("The role cannot be assigned.");
            var membership = await _database.QuerySingleOrDefaultAsync<SocietyMembership>(
                @"SELECT ""Id"", ""SocietyId"", LOWER(CONVERT(nvarchar(36), ""UserId"")) AS ""UserId"",
                         ""Status""
                  FROM ""SocietyMemberships""
                  WHERE ""Id"" = @MembershipId AND ""SocietyId"" = @SocietyId",
                new { MembershipId = membershipId, SocietyId = societyId },
                cancellationToken);
            if (membership == null)
                throw new SocietyValidationException("The society account does not exist.");
            await _database.BeginAsync(cancellationToken);
            try
            {
                await _database.ExecuteAsync(
                    @"DELETE FROM ""SocietyRoleAssignments""
                      WHERE ""MembershipId"" = @MembershipId",
                    new { MembershipId = membershipId }, cancellationToken);
                await _database.ExecuteAsync(
                    @"INSERT INTO ""SocietyRoleAssignments""
                      (""Id"", ""MembershipId"", ""Role"", ""EffectiveFrom"", ""EffectiveUntil"")
                      VALUES (@Id, @MembershipId, @Role, @EffectiveFrom, @EffectiveUntil)",
                    new
                    {
                        Id = Guid.NewGuid(),
                        MembershipId = membershipId,
                        Role = role,
                        EffectiveFrom = effectiveFrom.ToDateTime(),
                        EffectiveUntil = effectiveUntil?.ToDateTime()
                    }, cancellationToken);
                await _database.ExecuteAsync(
                    @"UPDATE ""SocietyMemberships"" SET ""Status"" = 'Active'
                      WHERE ""Id"" = @MembershipId AND ""SocietyId"" = @SocietyId",
                    new { MembershipId = membershipId, SocietyId = societyId },
                    cancellationToken);
                StageAudit(actorId, traceId, "Update", "SocietyMembership",
                    membershipId, societyId);
                await _database.CommitAsync(cancellationToken);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
            return new MembershipRecord(
                membershipId,
                membership.UserId,
                role,
                "Active",
                effectiveFrom,
                effectiveUntil);
        }

        public Task<SocietyPage<NamedRecord>> ListBuildingsAsync(
            Guid societyId, int page, int pageSize, CancellationToken cancellationToken)
        {
            return PageAsync<NamedRecord>(
                @"SELECT ""Id"", ""Name"" FROM ""Buildings"" WHERE ""SocietyId"" = @SocietyId
                  ORDER BY ""Name"", ""Id""",
                @"SELECT COUNT(*) FROM ""Buildings"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, page, pageSize, cancellationToken);
        }

        public async Task<NamedRecord> CreateBuildingAsync(
            string actorId, string traceId, Guid societyId, string name,
            CancellationToken cancellationToken)
        {
            _workflows.ValidateText(name, "name", 200);
            await RequireSocietyAsync(societyId, cancellationToken);
            var result = new NamedRecord(Guid.NewGuid(), name.Trim());
            await ExecuteAsync(
                @"INSERT INTO ""Buildings"" (""Id"", ""SocietyId"", ""Name"", ""Prefix"")
                  VALUES (@Id, @SocietyId, @Name, @Prefix)",
                new
                {
                    result.Id,
                    SocietyId = societyId,
                    result.Name,
                    Prefix = new AccountWorkflows().NormalizePrefix(name)
                }, cancellationToken);
            await AuditAsync(actorId, traceId, "Create", "Building", result.Id, societyId, cancellationToken);
            return result;
        }

        public Task<SocietyPage<WingRecord>> ListWingsAsync(
            Guid societyId, int page, int pageSize, CancellationToken cancellationToken)
        {
            return PageAsync<WingRecord>(
                @"SELECT ""Id"", ""BuildingId"", ""Name"" FROM ""Wings""
                  WHERE ""SocietyId"" = @SocietyId ORDER BY ""Name"", ""Id""",
                @"SELECT COUNT(*) FROM ""Wings"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, page, pageSize, cancellationToken);
        }

        public async Task<WingRecord> CreateWingAsync(
            string actorId, string traceId, Guid societyId, Guid buildingId,
            string name, CancellationToken cancellationToken)
        {
            _workflows.ValidateText(name, "name", 200);
            await RequireBelongsAsync("Buildings", buildingId, societyId, "The building does not belong to this society.", cancellationToken);
            var result = new WingRecord(Guid.NewGuid(), buildingId, name.Trim());
            await ExecuteAsync(
                @"INSERT INTO ""Wings""
                  (""Id"", ""SocietyId"", ""BuildingId"", ""Name"", ""Prefix"")
                  VALUES (@Id, @SocietyId, @BuildingId, @Name, @Prefix)",
                new
                {
                    result.Id,
                    SocietyId = societyId,
                    result.BuildingId,
                    result.Name,
                    Prefix = new AccountWorkflows().NormalizePrefix(name)
                },
                cancellationToken);
            await AuditAsync(actorId, traceId, "Create", "Wing", result.Id, societyId, cancellationToken);
            return result;
        }

        public Task<SocietyPage<FloorRecord>> ListFloorsAsync(
            Guid societyId, int page, int pageSize, CancellationToken cancellationToken)
        {
            return PageAsync<FloorRecord>(
                @"SELECT ""Id"", ""WingId"", ""Name"" FROM ""Floors""
                  WHERE ""SocietyId"" = @SocietyId ORDER BY ""Name"", ""Id""",
                @"SELECT COUNT(*) FROM ""Floors"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, page, pageSize, cancellationToken);
        }

        public async Task<FloorRecord> CreateFloorAsync(
            string actorId, string traceId, Guid societyId, Guid wingId, string name,
            CancellationToken cancellationToken)
        {
            _workflows.ValidateText(name, "name", 200);
            await RequireBelongsAsync("Wings", wingId, societyId, "The wing does not belong to this society.", cancellationToken);
            var result = new FloorRecord(Guid.NewGuid(), wingId, name.Trim());
            await ExecuteAsync(
                @"INSERT INTO ""Floors"" (""Id"", ""SocietyId"", ""WingId"", ""Name"")
                  VALUES (@Id, @SocietyId, @WingId, @Name)",
                new { result.Id, SocietyId = societyId, result.WingId, result.Name },
                cancellationToken);
            await AuditAsync(actorId, traceId, "Create", "Floor", result.Id, societyId, cancellationToken);
            return result;
        }

        public Task<SocietyPage<FlatRecord>> ListFlatsAsync(
            Guid societyId, int page, int pageSize, CancellationToken cancellationToken)
        {
            return PageAsync<FlatRecord>(
                @"SELECT ""Id"", ""FloorId"", ""Identifier"", ""Type"", ""Area"",
                         ""ParkingCount"", ""UsesSharedParking"", ""OccupancyStatus""
                  FROM ""Flats"" WHERE ""SocietyId"" = @SocietyId
                  ORDER BY ""Identifier"", ""Id""",
                @"SELECT COUNT(*) FROM ""Flats"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, page, pageSize, cancellationToken);
        }

        public async Task<FlatRecord> CreateFlatAsync(
            string actorId, string traceId, Guid societyId, Guid floorId,
            string identifier, string type, decimal area, int parkingCount,
            bool usesSharedParking, string occupancyStatus,
            CancellationToken cancellationToken)
        {
            var input = _workflows.ValidateFlat(
                identifier, type, area, parkingCount, usesSharedParking, occupancyStatus);
            await RequireBelongsAsync("Floors", floorId, societyId, "The floor does not belong to this society.", cancellationToken);
            var record = new FlatRecord(
                Guid.NewGuid(), floorId, input.Identifier, input.Type, input.Area,
                input.ParkingCount, input.UsesSharedParking, input.OccupancyStatus.ToString());
            await ExecuteAsync(
                @"INSERT INTO ""Flats""
                  (""Id"", ""SocietyId"", ""FloorId"", ""Identifier"", ""Type"", ""Area"",
                   ""ParkingCount"", ""UsesSharedParking"", ""OccupancyStatus"")
                  VALUES (@Id, @SocietyId, @FloorId, @Identifier, @Type, @Area,
                          @ParkingCount, @UsesSharedParking, @OccupancyStatus)",
                new { record.Id, SocietyId = societyId, record.FloorId, record.Identifier,
                    record.Type, record.Area, record.ParkingCount, record.UsesSharedParking,
                    record.OccupancyStatus }, cancellationToken);
            await AuditAsync(actorId, traceId, "Create", "Flat", record.Id, societyId, cancellationToken);
            return record;
        }

        public Task<FlatRecord> GetFlatAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            return _database.QuerySingleOrDefaultAsync<FlatRecord>(
                @"SELECT ""Id"", ""FloorId"", ""Identifier"", ""Type"", ""Area"",
                         ""ParkingCount"", ""UsesSharedParking"", ""OccupancyStatus""
                  FROM ""Flats"" WHERE ""SocietyId"" = @SocietyId AND ""Id"" = @FlatId",
                new { SocietyId = societyId, FlatId = flatId }, cancellationToken);
        }

        public async Task<FlatRecord> UpdateFlatAsync(
            string actorId, string traceId, Guid societyId, Guid flatId, Guid floorId,
            string identifier, string type, decimal area, int parkingCount,
            bool usesSharedParking, string occupancyStatus,
            CancellationToken cancellationToken)
        {
            var input = _workflows.ValidateFlat(
                identifier, type, area, parkingCount, usesSharedParking, occupancyStatus);
            await RequireBelongsAsync("Floors", floorId, societyId, "The floor does not belong to this society.", cancellationToken);
            var existing = await _database.QuerySingleOrDefaultAsync<FlatRecord>(
                @"SELECT ""Id"", ""FloorId"", ""Identifier"", ""Type"", ""Area"",
                         ""ParkingCount"", ""UsesSharedParking"", ""OccupancyStatus""
                  FROM ""Flats""
                  WHERE ""Id"" = @FlatId AND ""SocietyId"" = @SocietyId",
                new { FlatId = flatId, SocietyId = societyId },
                cancellationToken);
            if (existing != null && existing.OccupancyStatus !=
                    input.OccupancyStatus.ToString())
            {
                var activeKind = await _database.QuerySingleOrDefaultAsync<string>(
                    @"SELECT TOP (1) ""Kind""
                      FROM ""HouseholdAssignments""
                      WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                        AND ""EffectiveUntil"" IS NULL",
                    new { SocietyId = societyId, FlatId = flatId },
                    cancellationToken);
                var occupied =
                    input.OccupancyStatus == FlatOccupancyStatus.OccupiedOwner ||
                    input.OccupancyStatus == FlatOccupancyStatus.OccupiedTenant;
                if ((occupied && activeKind == null) ||
                    (!occupied && activeKind != null) ||
                    (input.OccupancyStatus == FlatOccupancyStatus.OccupiedOwner &&
                        activeKind != "Owner") ||
                    (input.OccupancyStatus == FlatOccupancyStatus.OccupiedTenant &&
                        activeKind != "Tenant"))
                {
                    throw new SocietyValidationException(
                        "The requested unit status conflicts with the active primary assignment.");
                }
            }
            var updated = await _database.ExecuteAsync(
                @"UPDATE ""Flats"" SET ""FloorId"" = @FloorId, ""Identifier"" = @Identifier,
                    ""Type"" = @Type, ""Area"" = @Area, ""ParkingCount"" = @ParkingCount,
                    ""UsesSharedParking"" = @UsesSharedParking, ""OccupancyStatus"" = @OccupancyStatus
                  WHERE ""Id"" = @FlatId AND ""SocietyId"" = @SocietyId",
                new
                {
                    FlatId = flatId,
                    SocietyId = societyId,
                    FloorId = floorId,
                    input.Identifier,
                    input.Type,
                    input.Area,
                    input.ParkingCount,
                    input.UsesSharedParking,
                    OccupancyStatus = input.OccupancyStatus.ToString()
                }, cancellationToken);
            if (updated == 0)
                return null;
            await AuditAsync(actorId, traceId, "Update", "Flat", flatId, societyId, cancellationToken);
            return new FlatRecord(
                flatId, floorId, input.Identifier, input.Type, input.Area,
                input.ParkingCount, input.UsesSharedParking, input.OccupancyStatus.ToString());
        }

        public async Task<FlatRecord> UpdateFlatStatusAsync(
            string actorId,
            string traceId,
            Guid societyId,
            Guid flatId,
            string status,
            string reason,
            CancellationToken cancellationToken)
        {
            _workflows.ValidateText(reason, "reason", 500);
            FlatOccupancyStatus parsed;
            if (!Enum.TryParse(status, true, out parsed) ||
                !Enum.IsDefined(typeof(FlatOccupancyStatus), parsed))
                throw new SocietyValidationException("The unit status is invalid.");
            var flat = await _database.QuerySingleOrDefaultAsync<FlatRecord>(
                @"SELECT ""Id"", ""FloorId"", ""Identifier"", ""Type"", ""Area"",
                         ""ParkingCount"", ""UsesSharedParking"", ""OccupancyStatus""
                  FROM ""Flats""
                  WHERE ""Id"" = @FlatId AND ""SocietyId"" = @SocietyId",
                new { FlatId = flatId, SocietyId = societyId },
                cancellationToken);
            if (flat == null)
                throw new SocietyValidationException("The unit does not exist.");
            var activeKind = await _database.QuerySingleOrDefaultAsync<string>(
                @"SELECT TOP (1) ""Kind""
                  FROM ""HouseholdAssignments""
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                    AND ""EffectiveUntil"" IS NULL",
                new { SocietyId = societyId, FlatId = flatId },
                cancellationToken);
            var occupied =
                parsed == FlatOccupancyStatus.OccupiedOwner ||
                parsed == FlatOccupancyStatus.OccupiedTenant;
            if (occupied && activeKind == null)
                throw new SocietyValidationException(
                    "An occupied unit requires an active primary assignment.");
            if (!occupied && activeKind != null)
                throw new SocietyValidationException(
                    "End the active primary assignment before changing this unit status.");
            if (parsed == FlatOccupancyStatus.OccupiedOwner && activeKind != "Owner")
                throw new SocietyValidationException(
                    "Owner-occupied status requires an owner assignment.");
            if (parsed == FlatOccupancyStatus.OccupiedTenant && activeKind != "Tenant")
                throw new SocietyValidationException(
                    "Tenant-occupied status requires a tenant assignment.");
            await _database.BeginAsync(cancellationToken);
            try
            {
                await ExecuteAsync(
                    @"UPDATE ""Flats""
                      SET ""OccupancyStatus"" = @Status
                      WHERE ""Id"" = @FlatId AND ""SocietyId"" = @SocietyId",
                    new
                    {
                        FlatId = flatId,
                        SocietyId = societyId,
                        Status = parsed.ToString()
                    }, cancellationToken);
                StageAudit(
                    actorId,
                    traceId,
                    "ChangeUnitStatus",
                    "Flat",
                    flatId,
                    societyId);
                await _database.CommitAsync(cancellationToken);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
            return new FlatRecord(
                flat.Id,
                flat.FloorId,
                flat.Identifier,
                flat.Type,
                flat.Area,
                flat.ParkingCount,
                flat.UsesSharedParking,
                parsed.ToString());
        }

        public Task<SocietyPage<MembershipRecord>> ListMembershipsAsync(
            Guid societyId, int page, int pageSize, CancellationToken cancellationToken)
        {
            return PageAsync<MembershipRecord>(
                @"SELECT m.""Id"" AS ""MembershipId"", LOWER(CONVERT(nvarchar(36), m.""UserId"")) AS ""UserId"", a.""Role"", m.""Status"",
                         a.""EffectiveFrom"", a.""EffectiveUntil""
                  FROM ""SocietyMemberships"" m
                  JOIN ""SocietyRoleAssignments"" a ON a.""MembershipId"" = m.""Id""
                  WHERE m.""SocietyId"" = @SocietyId
                  ORDER BY m.""UserId"", a.""Role"", a.""Id""",
                @"SELECT COUNT(*) FROM ""SocietyMemberships"" m
                  JOIN ""SocietyRoleAssignments"" a ON a.""MembershipId"" = m.""Id""
                  WHERE m.""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, page, pageSize, cancellationToken);
        }

        public async Task<MembershipRecord> AssignMembershipAsync(
            string actorId, string traceId, Guid societyId, string userId, string role,
            CivilDate effectiveFrom, CivilDate? effectiveUntil,
            CancellationToken cancellationToken)
        {
            _workflows.ValidateMembershipAssignment(
                actorId, userId, role, effectiveFrom, effectiveUntil);
            if (!Guid.TryParse(userId, out var userGuid))
                throw new SocietyValidationException("The user account does not exist.");
            var accountCount = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""AspNetUsers"" WHERE ""Id"" = @UserId",
                new { UserId = userGuid }, cancellationToken);
            if (accountCount == 0)
                throw new SocietyValidationException("The user account does not exist.");

            await _database.BeginAsync(cancellationToken);
            try
            {
                var membershipId = await _database.ExecuteScalarAsync<Guid>(
                    @"DECLARE @MembershipId uniqueidentifier;
                      SELECT @MembershipId = ""Id"" FROM ""SocietyMemberships"" WITH (UPDLOCK, HOLDLOCK)
                      WHERE ""SocietyId"" = @SocietyId AND ""UserId"" = @UserId;
                      IF @MembershipId IS NULL
                      BEGIN
                          SET @MembershipId = @Id;
                          INSERT INTO ""SocietyMemberships"" (""Id"", ""SocietyId"", ""UserId"", ""Status"")
                          VALUES (@MembershipId, @SocietyId, @UserId, 'Active');
                      END
                      ELSE
                          UPDATE ""SocietyMemberships"" SET ""Status"" = 'Active' WHERE ""Id"" = @MembershipId;
                      SELECT @MembershipId;",
                    new { Id = Guid.NewGuid(), SocietyId = societyId, UserId = userGuid },
                    cancellationToken);
                var assignmentId = Guid.NewGuid();
                var inserted = await _database.ExecuteAsync(
                    @"INSERT INTO ""SocietyRoleAssignments""
                      (""Id"", ""MembershipId"", ""Role"", ""EffectiveFrom"", ""EffectiveUntil"")
                      VALUES (@Id, @MembershipId, @Role, @EffectiveFrom, @EffectiveUntil)",
                    new
                    {
                        Id = assignmentId,
                        MembershipId = membershipId,
                        Role = role,
                        EffectiveFrom = effectiveFrom,
                        EffectiveUntil = effectiveUntil
                    }, cancellationToken);
                if (inserted != 1)
                    throw new SocietyValidationException("This role assignment already exists.");
                StageAudit(actorId, traceId, "Assign", "SocietyMembership", membershipId, societyId);
                await _database.CommitAsync(cancellationToken);
                return new MembershipRecord(
                    membershipId, userId, role, "Active", effectiveFrom, effectiveUntil);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public Task<SocietyPage<PermissionRecord>> ListPermissionsAsync(
            Guid societyId, int page, int pageSize, CancellationToken cancellationToken)
        {
            return PageAsync<PermissionRecord>(
                @"SELECT ""Role"", ""Resource"", ""Action"" FROM ""RolePermissions""
                  WHERE ""SocietyId"" = @SocietyId
                  ORDER BY ""Role"", ""Resource"", ""Action""",
                @"SELECT COUNT(*) FROM ""RolePermissions"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, page, pageSize, cancellationToken);
        }

        public async Task ReplacePermissionsAsync(
            string actorId, string traceId, Guid societyId,
            IReadOnlyList<PermissionRecord> permissions, CancellationToken cancellationToken)
        {
            var actorRoles = await ResolveEffectiveRolesAsync(
                societyId, actorId, _workflows.Today, cancellationToken);
            var actorGrants = (await ListPermissionsAsync(societyId, cancellationToken))
                .Where(item => actorRoles.Contains(item.Role))
                .Select(item => new PermissionRecord(
                    item.Role, item.Resource, item.Action)).ToList();
            var all = (await ListPermissionsAsync(societyId, cancellationToken))
                .Select(item => new PermissionRecord(
                    item.Role, item.Resource, item.Action)).ToList();
            var normalized = _workflows.NormalizePermissions(
                actorId, permissions, actorGrants, all, actorRoles);
            await _database.BeginAsync(cancellationToken);
            try
            {
                await _database.ExecuteAsync(
                    @"DELETE FROM ""RolePermissions"" WHERE ""SocietyId"" = @SocietyId",
                    new { SocietyId = societyId }, cancellationToken);
                foreach (var permission in normalized)
                    await _database.ExecuteAsync(
                        @"INSERT INTO ""RolePermissions""
                          (""Id"", ""SocietyId"", ""Role"", ""Resource"", ""Action"")
                          VALUES (@Id, @SocietyId, @Role, @Resource, @Action)",
                        new
                        {
                            Id = Guid.NewGuid(),
                            SocietyId = societyId,
                            permission.Role,
                            permission.Resource,
                            permission.Action
                        }, cancellationToken);
                StageAudit(actorId, traceId, "Update", "RolePermission", societyId, societyId);
                await _database.CommitAsync(cancellationToken);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task UpdateProfileAsync(
            string actorId, string traceId, Guid societyId, SocietyProfileInput input,
            CancellationToken cancellationToken)
        {
            var existing = await FindAsync(societyId, cancellationToken);
            if (existing == null)
                return;
            if (input.Name == null && input.Address == null &&
                input.FinancialYearDefinition == null)
                throw new SocietyValidationException("Invalid society profile.");
            _workflows.ValidateText(input.Name ?? existing.Name, "name", 200);
            _workflows.ValidateText(input.Address ?? existing.Address, "address", 1000);
            _workflows.ValidateText(
                input.FinancialYearDefinition ?? existing.FinancialYearDefinition,
                "financialYearDefinition", 100);
            await ExecuteAsync(
                @"UPDATE ""Societies""
                  SET ""Name"" = @Name, ""Address"" = @Address,
                      ""FinancialYearDefinition"" = @FinancialYearDefinition
                  WHERE ""Id"" = @SocietyId",
                new
                {
                    SocietyId = societyId,
                    Name = (input.Name ?? existing.Name).Trim(),
                    Address = (input.Address ?? existing.Address).Trim(),
                    FinancialYearDefinition =
                        (input.FinancialYearDefinition ?? existing.FinancialYearDefinition).Trim()
                }, cancellationToken);
            await AuditAsync(actorId, traceId, "Update", "SocietyProfile", societyId,
                societyId, cancellationToken);
        }

        public async Task<IReadOnlyList<UserOptionRecord>> ListUserOptionsAsync(
            Guid societyId, string actorId, string role, int page, int pageSize,
            CancellationToken cancellationToken)
        {
            var offset = _workflows.CheckedOffset(page, pageSize);
            if (!string.IsNullOrWhiteSpace(role) &&
                !SocietyRoleNames.Assignable.Contains(role))
                throw new SocietyValidationException("Invalid role filter.");
            var roleFilter = string.IsNullOrWhiteSpace(role) ? "" :
                @"AND u.""Id"" IN (
                    SELECT m.""UserId"" FROM ""SocietyMemberships"" m
                    JOIN ""SocietyRoleAssignments"" a ON a.""MembershipId"" = m.""Id""
                    WHERE m.""SocietyId"" = @SocietyId AND a.""Role"" = @Role
                      AND m.""Status"" = 'Active' AND a.""EffectiveFrom"" <= @Today
                      AND (a.""EffectiveUntil"" IS NULL OR a.""EffectiveUntil"" >= @Today))";
            return await _database.QueryAsync<UserOptionRecord>(
                @"SELECT LOWER(CONVERT(nvarchar(36), u.""Id"")) AS ""Id"",
                         u.""UserName"" AS ""Username"", u.""Email""
                  FROM ""AspNetUsers"" u
                  WHERE u.""Id"" <> @ActorId AND u.""UserName"" IS NOT NULL " +
                  roleFilter +
                @" ORDER BY u.""UserName"", u.""Id""
                  OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                new
                {
                    SocietyId = societyId,
                    ActorId = Guid.Parse(actorId),
                    Role = role,
                    Today = _workflows.Today.ToDateTime(),
                    Offset = offset,
                    PageSize = pageSize
                }, cancellationToken);
        }

        public async Task<int> CountUserOptionsAsync(
            Guid societyId, string actorId, string role,
            CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(role) &&
                !SocietyRoleNames.Assignable.Contains(role))
                throw new SocietyValidationException("Invalid role filter.");
            var roleFilter = string.IsNullOrWhiteSpace(role) ? "" :
                @"AND u.""Id"" IN (
                    SELECT m.""UserId"" FROM ""SocietyMemberships"" m
                    JOIN ""SocietyRoleAssignments"" a ON a.""MembershipId"" = m.""Id""
                    WHERE m.""SocietyId"" = @SocietyId AND a.""Role"" = @Role
                      AND m.""Status"" = 'Active' AND a.""EffectiveFrom"" <= @Today
                      AND (a.""EffectiveUntil"" IS NULL OR a.""EffectiveUntil"" >= @Today))";
            return await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""AspNetUsers"" u
                  WHERE u.""Id"" <> @ActorId
                    AND (u.""Email"" IS NOT NULL OR u.""UserName"" IS NOT NULL) " +
                  roleFilter,
                new
                {
                    SocietyId = societyId,
                    ActorId = Guid.Parse(actorId),
                    Role = role,
                    Today = _workflows.Today.ToDateTime()
                }, cancellationToken);
        }

        private async Task<SocietyPage<T>> PageAsync<T>(
            string query, string countQuery, object parameters, int page, int pageSize,
            CancellationToken cancellationToken)
        {
            var offset = _workflows.CheckedOffset(page, pageSize);
            var dynamicParameters = new
            {
                parameters,
                Offset = offset,
                PageSize = pageSize
            };
            var sqlParameters = new Dapper.DynamicParameters(parameters);
            sqlParameters.Add("Offset", offset);
            sqlParameters.Add("PageSize", pageSize);
            var items = await _database.QueryAsync<T>(
                query + " OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY", sqlParameters, cancellationToken);
            var total = await _database.ExecuteScalarAsync<int>(
                countQuery, parameters, cancellationToken);
            return new SocietyPage<T>(items, page, pageSize, total);
        }

        private async Task ExecuteAsync(
            string sql, object parameters, CancellationToken cancellationToken)
        {
            var affected = await _database.ExecuteAsync(sql, parameters, cancellationToken);
            if (affected != 1)
                throw new InvalidOperationException("The expected database change was not made.");
        }

        private async Task InsertIdentityUserAsync(
            string userId, string username, string email, string password,
            CancellationToken cancellationToken)
        {
            await _database.ExecuteAsync(
                @"INSERT INTO ""AspNetUsers""
                  (""Id"", ""AccessFailedCount"", ""ConcurrencyStamp"", ""Email"", ""EmailConfirmed"",
                   ""LockoutEnabled"", ""NormalizedEmail"", ""NormalizedUserName"", ""PasswordHash"",
                   ""PhoneNumberConfirmed"", ""SecurityStamp"", ""TwoFactorEnabled"", ""UserName"")
                  VALUES (@Id, 0, @Stamp, @Email, 0, 1, @NormalizedEmail,
                          @NormalizedUsername, @PasswordHash, 0, @SecurityStamp, 0,
                          @Username)",
                new
                {
                    Id = Guid.Parse(userId),
                    Stamp = Guid.NewGuid().ToString("N"),
                    Email = email,
                    Username = username,
                    NormalizedEmail = email == null
                        ? null
                        : IdentityStore.Normalize(email),
                    NormalizedUsername = IdentityStore.Normalize(username),
                    PasswordHash = IdentityPasswordHasher.Hash(password),
                    SecurityStamp = Guid.NewGuid().ToString("D")
                }, cancellationToken);
        }

        private Task AddCredentialStateAsync(
            string userId, bool mustChangePassword, string lastResetBy,
            DateTimeOffset? lastResetAt, DateTimeOffset initialIssuedAt,
            CancellationToken cancellationToken)
        {
            return _database.ExecuteAsync(
                @"INSERT INTO ""AccountCredentialStates""
                  (""UserId"", ""MustChangePassword"", ""InitialPasswordIssuedAt"",
                   ""PasswordChangedAt"", ""LastResetBy"", ""LastResetAt"")
                  VALUES (@UserId, @MustChangePassword, @InitialIssuedAt, NULL,
                          @LastResetBy, @LastResetAt)",
                new
                {
                    UserId = Guid.Parse(userId),
                    MustChangePassword = mustChangePassword,
                    InitialIssuedAt = initialIssuedAt,
                    LastResetBy = lastResetBy == null
                        ? (Guid?)null
                        : Guid.Parse(lastResetBy),
                    LastResetAt = lastResetAt
                }, cancellationToken);
        }

        private Task RequireSocietyAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            return RequireAsync(
                @"SELECT COUNT(*) FROM ""Societies"" WHERE ""Id"" = @Id",
                new { Id = societyId }, "The society does not exist.", cancellationToken);
        }

        private Task RequireBelongsAsync(
            string table, Guid id, Guid societyId, string message,
            CancellationToken cancellationToken)
        {
            return RequireAsync(
                "SELECT COUNT(*) FROM \"" + table + "\" WHERE \"Id\" = @Id AND \"SocietyId\" = @SocietyId",
                new { Id = id, SocietyId = societyId }, message, cancellationToken);
        }

        private async Task RequireAsync(
            string sql, object parameters, string message, CancellationToken cancellationToken)
        {
            if (await _database.ExecuteScalarAsync<int>(
                    sql, parameters, cancellationToken) == 0)
                throw new SocietyValidationException(message);
        }

        private void StageAudit(
            string actorId, string traceId, string action, string resource,
            Guid resourceId, Guid societyId)
        {
            _audit.Stage(new AuditEvent
            {
                Id = Guid.NewGuid(),
                SocietyId = societyId,
                ActorId = actorId,
                Action = action,
                ResourceType = resource,
                ResourceId = resourceId,
                OccurredAt = _clock.UtcNow,
                Outcome = AuditOutcome.Succeeded,
                TraceId = traceId
            });
        }

        private async Task AuditAsync(
            string actorId, string traceId, string action, string resource,
            Guid resourceId, Guid societyId, CancellationToken cancellationToken)
        {
            StageAudit(actorId, traceId, action, resource, resourceId, societyId);
            await _database.FlushAuditAsync(cancellationToken);
        }

        private static SocietyMembership ToMembership(MembershipRow row)
        {
            return new SocietyMembership
            {
                Id = row.Id,
                SocietyId = row.SocietyId,
                UserId = row.UserId,
                Status = (SocietyMembershipStatus)Enum.Parse(
                    typeof(SocietyMembershipStatus), row.Status)
            };
        }

        private static SocietyRoleAssignment ToAssignment(RoleAssignmentRow row)
        {
            return new SocietyRoleAssignment
            {
                Id = row.Id,
                MembershipId = row.MembershipId,
                Role = row.Role,
                EffectiveFrom = CivilDate.FromDateTime(row.EffectiveFrom),
                EffectiveUntil = row.EffectiveUntil.HasValue
                    ? CivilDate.FromDateTime(row.EffectiveUntil.Value)
                    : (CivilDate?)null
            };
        }

        public sealed class UserOptionRecord
        {
            public string Id { get; set; }
            public string Username { get; set; }
            public string Email { get; set; }
        }

        public sealed class SocietyProfileInput
        {
            public string Name { get; set; }
            public string Address { get; set; }
            public string FinancialYearDefinition { get; set; }
        }

        private sealed class MembershipRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public string UserId { get; set; }
            public string Status { get; set; }
        }

        private sealed class RoleAssignmentRow
        {
            public Guid Id { get; set; }
            public Guid MembershipId { get; set; }
            public string Role { get; set; }
            public DateTime EffectiveFrom { get; set; }
            public DateTime? EffectiveUntil { get; set; }
        }
    }
}
