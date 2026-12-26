using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartSociety.Application.Security;
using SmartSociety.Application.Societies;
using SmartSociety.Domain.Societies;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Security
{
    public sealed class SocietyAccessReader :
        ISocietyAccessReader, ISocietyPermissionReader, ISocietyResourcePolicy
    {
        private readonly DatabaseScope _database;
        private readonly SocietyWorkflows _workflows;
        private static readonly HashSet<string> SupportedResources =
            new HashSet<string>(StringComparer.Ordinal)
            {
                "SocietyProfile", "Building", "Wing", "Floor", "Flat",
                "SocietyMembership", "RolePermission", "Resident", "FamilyMember",
                "Ownership", "Occupancy", "DirectoryVisibility", "Document",
                "HouseholdAssignment", "HouseholdMember", "TenantApprovalRequest",
                "ChargeRule", "BillingCycle", "Invoice", "InvoicePaymentRequest",
                "Payment", "FlatBalance", "FinancialAdjustment", "Notification",
                "NotificationDeliveryFailure", "Dashboard", "Report", "MyFlat",
                "PenaltyPolicy", "PaymentReceipt", "InvoicePdf"
            };

        public SocietyAccessReader(DatabaseScope database, SocietyWorkflows workflows)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _workflows = workflows ?? throw new ArgumentNullException(nameof(workflows));
        }

        public async Task<SocietyPage> GetSocietiesAsync(
            string userId, int page, int pageSize, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(userId))
                throw new ArgumentException("A user identifier is required.", nameof(userId));
            if (page < 1 || pageSize < 1 || pageSize > 100)
                throw new ArgumentOutOfRangeException(nameof(page), "Invalid pagination.");
            if (!Guid.TryParse(userId, out var userGuid))
                return new SocietyPage(Array.Empty<SocietySummary>(), page, pageSize, 0);
            var offset = _workflows.CheckedOffset(page, pageSize);
            var items = await _database.QueryAsync<SocietySummary>(
                @"SELECT DISTINCT s.""Id"", s.""Name""
                  FROM ""Societies"" s
                  JOIN ""SocietyMemberships"" m ON m.""SocietyId"" = s.""Id""
                  WHERE m.""UserId"" = @UserId AND m.""Status"" = 'Active'
                  ORDER BY s.""Name"", s.""Id""
                  OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                new { UserId = userGuid, Offset = offset, PageSize = pageSize },
                cancellationToken);
            var total = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""SocietyMemberships""
                  WHERE ""UserId"" = @UserId AND ""Status"" = 'Active'",
                new { UserId = userGuid }, cancellationToken);
            return new SocietyPage(items, page, pageSize, total);
        }

        public async Task<IReadOnlyList<string>> GetGrantedRolesAsync(
            SocietyAuthorizationRequest request, CancellationToken cancellationToken)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            request.Validate();
            if (!Guid.TryParse(request.UserId, out var userGuid))
                return Array.Empty<string>();
            var today = _workflows.Today;
            var rows = await _database.QueryAsync<RoleWindowRow>(
                @"SELECT m.""SocietyId"", a.""Role"", a.""EffectiveFrom"", a.""EffectiveUntil""
                  FROM ""SocietyMemberships"" m
                  JOIN ""SocietyRoleAssignments"" a ON a.""MembershipId"" = m.""Id""
                  JOIN ""RolePermissions"" p
                    ON p.""SocietyId"" = m.""SocietyId"" AND p.""Role"" = a.""Role""
                  WHERE m.""UserId"" = @UserId AND m.""SocietyId"" = @SocietyId
                    AND m.""Status"" = 'Active'
                    AND a.""Role"" <> 'PlatformAdministrator'
                    AND p.""Resource"" = @Resource
                    AND DATALENGTH(p.""Resource"") = DATALENGTH(@Resource)
                    AND p.""Action"" = @Action
                    AND DATALENGTH(p.""Action"") = DATALENGTH(@Action)",
                new
                {
                    UserId = userGuid,
                    request.SocietyId,
                    request.Resource,
                    request.Action
                }, cancellationToken);
            if (IsCanonicalResidentResource(request.Resource))
            {
                var grants = _workflows.DefaultSocietyPermissions()
                    .Where(permission =>
                        permission.Resource == request.Resource &&
                        permission.Action == request.Action)
                    .Select(permission => permission.Role)
                    .ToArray();
                var canonicalRows = await _database.QueryAsync<RoleWindowRow>(
                    @"SELECT m.""SocietyId"", a.""Role"", a.""EffectiveFrom"", a.""EffectiveUntil""
                      FROM ""SocietyMemberships"" m
                      JOIN ""SocietyRoleAssignments"" a ON a.""MembershipId"" = m.""Id""
                      WHERE m.""UserId"" = @UserId AND m.""SocietyId"" = @SocietyId
                        AND m.""Status"" = 'Active'
                        AND a.""Role"" <> 'PlatformAdministrator'",
                    new { UserId = userGuid, request.SocietyId }, cancellationToken);
                rows = rows.Concat(canonicalRows.Where(row =>
                    grants.Contains(row.Role, StringComparer.Ordinal)))
                    .GroupBy(row => new
                    {
                        row.SocietyId,
                        row.Role,
                        row.EffectiveFrom,
                        row.EffectiveUntil
                    })
                    .Select(group => group.First())
                    .ToList();
            }
            return _workflows.ResolveEffectiveRoles(rows.Select(row =>
                new SocietyRoleWindow(
                    row.SocietyId, row.Role,
                    CivilDate.FromDateTime(row.EffectiveFrom),
                    row.EffectiveUntil.HasValue
                        ? CivilDate.FromDateTime(row.EffectiveUntil.Value)
                        : (CivilDate?)null)));
        }

        public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> GetEffectiveRolesAsync(
            string userId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(userId))
                throw new ArgumentException("A user identifier is required.", nameof(userId));
            if (!Guid.TryParse(userId, out var userGuid))
                return new Dictionary<Guid, IReadOnlyList<string>>();
            var rows = await _database.QueryAsync<RoleWindowRow>(
                @"SELECT m.""SocietyId"", a.""Role"", a.""EffectiveFrom"", a.""EffectiveUntil""
                  FROM ""SocietyMemberships"" m
                  JOIN ""SocietyRoleAssignments"" a ON a.""MembershipId"" = m.""Id""
                  WHERE m.""UserId"" = @UserId AND m.""Status"" = 'Active'
                    AND a.""Role"" <> 'PlatformAdministrator'",
                new { UserId = userGuid }, cancellationToken);
            return _workflows.ResolveEffectiveRolesBySociety(rows.Select(row =>
                new SocietyRoleWindow(
                    row.SocietyId, row.Role,
                    CivilDate.FromDateTime(row.EffectiveFrom),
                    row.EffectiveUntil.HasValue
                        ? CivilDate.FromDateTime(row.EffectiveUntil.Value)
                        : (CivilDate?)null)));
        }

        public bool Supports(string resource)
        {
            return SupportedResources.Contains(resource);
        }

        private static bool IsCanonicalResidentResource(string resource)
        {
            return resource == "HouseholdAssignment" ||
                   resource == "HouseholdMember" ||
                   resource == "TenantApprovalRequest";
        }

        public async Task<bool> IsAllowedAsync(
            SocietyAuthorizationRequest request, string role, CancellationToken cancellationToken)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            request.Validate();
            if (!Guid.TryParse(request.UserId, out _))
                return false;
            if (!await ExistsAsync(
                    @"""Societies""", "Id", request.SocietyId, cancellationToken))
                return false;

            switch (request.Resource)
            {
                case "SocietyProfile":
                    return role == SocietyRoleNames.SocietyAdministrator &&
                           (request.Action == "Read" || request.Action == "Update") &&
                           request.ResourceId == request.SocietyId;
                case "Building":
                case "Wing":
                case "Floor":
                case "Flat":
                case "SocietyMembership":
                case "RolePermission":
                    return await IsManagementAllowedAsync(request, role, cancellationToken);
                case "Resident":
                case "FamilyMember":
                case "Ownership":
                case "Occupancy":
                case "DirectoryVisibility":
                case "Document":
                case "HouseholdAssignment":
                case "HouseholdMember":
                case "TenantApprovalRequest":
                    return await IsResidentResourceAllowedAsync(
                        request, role, cancellationToken);
                default:
                    return await IsBillingResourceAllowedAsync(
                        request, role, cancellationToken);
            }
        }

        private async Task<bool> IsManagementAllowedAsync(
            SocietyAuthorizationRequest request, string role,
            CancellationToken cancellationToken)
        {
            if (role != SocietyRoleNames.SocietyAdministrator &&
                !(role == SocietyRoleNames.Treasurer &&
                  request.Resource == "Flat" && request.Action == "Read"))
                return false;
            if (request.ResourceId == request.SocietyId)
                return true;
            switch (request.Resource)
            {
                case "Building":
                    return await ExistsInSocietyAsync(
                        "Buildings", request, cancellationToken);
                case "Wing":
                    return await ExistsInSocietyAsync(
                        "Wings", request, cancellationToken);
                case "Floor":
                    return await ExistsInSocietyAsync(
                        "Floors", request, cancellationToken);
                case "Flat":
                    return await ExistsInSocietyAsync(
                        "Flats", request, cancellationToken);
                case "SocietyMembership":
                    return await ExistsInSocietyAsync(
                        "SocietyMemberships", request, cancellationToken);
                default:
                    return false;
            }
        }

        private async Task<bool> IsResidentResourceAllowedAsync(
            SocietyAuthorizationRequest request, string role,
            CancellationToken cancellationToken)
        {
            if (request.Resource == "HouseholdMember" &&
                request.Action != "Read")
            {
                if (role != SocietyRoleNames.FlatOwner)
                    return false;
                return await HasActiveAssignmentAsync(request, cancellationToken);
            }
            if (role == SocietyRoleNames.SocietyAdministrator)
                return true;
            if (role == SocietyRoleNames.CommitteeMember)
                return request.Resource == "TenantApprovalRequest" ||
                    request.Resource == "HouseholdAssignment";
            if (request.Action == "Read" &&
                role == SocietyRoleNames.Treasurer &&
                (request.Resource == "Resident" ||
                 request.Resource == "Ownership" ||
                 request.Resource == "Occupancy"))
                return true;
            if (request.Resource == "TenantApprovalRequest" &&
                request.Action == "Create" &&
                role == SocietyRoleNames.FlatOwner)
                return true;
            if ((role != SocietyRoleNames.FlatOwner &&
                 role != SocietyRoleNames.Tenant) ||
                (request.Action != "Read" &&
                 request.Resource != "HouseholdMember"))
                return false;

            var residentId = await _database.ExecuteScalarAsync<Guid?>(
                @"SELECT TOP (1) ""Id"" FROM ""Residents""
                  WHERE ""SocietyId"" = @SocietyId AND ""UserId"" = @UserId
                    AND ""Status"" = 'Active'",
                new { request.SocietyId, UserId = Guid.Parse(request.UserId) }, cancellationToken);
            if (!residentId.HasValue)
                return false;
            if (request.Resource == "Resident")
                return request.ResourceId == request.SocietyId ||
                       request.ResourceId == residentId.Value;
            if (request.Resource == "Document")
            {
                if (request.ResourceId == request.SocietyId)
                    return true;
                return await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""Documents""
                      WHERE ""Id"" = @ResourceId AND ""SocietyId"" = @SocietyId
                        AND ""OwnerType"" = 'Resident' AND ""OwnerId"" = @ResidentId",
                    new
                    {
                        request.ResourceId,
                        request.SocietyId,
                        ResidentId = residentId.Value
                    }, cancellationToken) != 0;
            }
            return await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""HouseholdAssignments""
                  WHERE ""SocietyId"" = @SocietyId AND ""AccountId"" = @UserId
                    AND ""FlatId"" = @FlatId AND ""EffectiveFrom"" <= @Today
                    AND (""EffectiveUntil"" IS NULL OR ""EffectiveUntil"" >= @Today)",
                new
                {
                    request.SocietyId,
                    UserId = Guid.Parse(request.UserId),
                    FlatId = request.ResourceId,
                    Today = _workflows.Today
                }, cancellationToken) != 0;
        }

        private async Task<bool> HasActiveAssignmentAsync(
            SocietyAuthorizationRequest request,
            CancellationToken cancellationToken)
        {
            var count = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*)
                  FROM ""HouseholdAssignments""
                  WHERE ""SocietyId"" = @SocietyId
                    AND ""FlatId"" = @FlatId
                    AND ""AccountId"" = @UserId
                    AND ""EffectiveFrom"" <= @Today
                    AND (""EffectiveUntil"" IS NULL OR ""EffectiveUntil"" >= @Today)",
                new
                {
                    request.SocietyId,
                    FlatId = request.ResourceId,
                    UserId = Guid.Parse(request.UserId),
                    Today = _workflows.Today.ToDateTime()
                }, cancellationToken);
            return count != 0;
        }

        private async Task<bool> IsBillingResourceAllowedAsync(
            SocietyAuthorizationRequest request, string role,
            CancellationToken cancellationToken)
        {
            if ((role == SocietyRoleNames.FlatOwner ||
                 role == SocietyRoleNames.Tenant) &&
                await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""Residents""
                      WHERE ""SocietyId"" = @SocietyId AND ""UserId"" = @UserId
                        AND ""Status"" = 'Active'",
                    new { request.SocietyId, UserId = Guid.Parse(request.UserId) }, cancellationToken) == 0)
                return false;

            if (request.Resource == "Notification")
                return request.Action == "Read" &&
                       request.ResourceId == request.SocietyId;
            if (request.Resource == "Report")
                return request.Action == "Read" &&
                       request.ResourceId == request.SocietyId &&
                       (role == SocietyRoleNames.SocietyAdministrator ||
                        role == SocietyRoleNames.Treasurer);
            if (request.Resource == "Dashboard" ||
                request.Resource == "NotificationDeliveryFailure")
                return request.Action == "Read" &&
                       request.ResourceId == request.SocietyId;
            if (request.Resource == "MyFlat")
                return request.Action == "Read" &&
                       request.ResourceId == request.SocietyId &&
                       role == SocietyRoleNames.FlatOwner;
            if (request.Resource == "FinancialAdjustment")
            {
                if (role == SocietyRoleNames.Treasurer &&
                    (request.Action == "Read" || request.Action == "Create"))
                    return true;
                return role == SocietyRoleNames.SocietyAdministrator &&
                       request.Action == "Read";
            }

            if (role == SocietyRoleNames.SocietyAdministrator ||
                role == SocietyRoleNames.Treasurer)
            {
                if (request.Resource == "Payment" &&
                    request.Action == "Create" &&
                    role != SocietyRoleNames.Treasurer)
                    return false;
                if (request.ResourceId == request.SocietyId)
                    return true;
                switch (request.Resource)
                {
                    case "ChargeRule":
                        return await ExistsInSocietyAsync(
                            "ChargeRules", request, cancellationToken);
                    case "BillingCycle":
                        return await ExistsInSocietyAsync(
                            "BillingCycles", request, cancellationToken);
                    case "Invoice":
                        return await ExistsInSocietyAsync(
                            "Invoices", request, cancellationToken);
                    case "Payment":
                        return await ExistsInSocietyAsync(
                            "Payments", request, cancellationToken);
                    case "FlatBalance":
                        return await ExistsInSocietyAsync(
                            "Flats", request, cancellationToken);
                    default:
                        return false;
                }

            }

            if (role != SocietyRoleNames.FlatOwner ||
                request.Action != "Read" ||
                (request.Resource != "Invoice" &&
                 request.Resource != "Payment" &&
                 request.Resource != "FlatBalance"))
                return false;
            if (request.ResourceId == request.SocietyId &&
                (request.Resource == "Invoice" || request.Resource == "Payment"))
                return true;

            Guid flatId;
            DateTime effectiveDate;
            if (request.Resource == "Invoice")
            {
                var row = await _database.QuerySingleOrDefaultAsync<ResourceDateRow>(
                    @"SELECT ""FlatId"", ""IssueDate"" AS ""EffectiveDate""
                      FROM ""Invoices""
                      WHERE ""Id"" = @Id AND ""SocietyId"" = @SocietyId",
                    new { Id = request.ResourceId, request.SocietyId },
                    cancellationToken);
                if (row == null)
                    return false;
                flatId = row.FlatId;
                effectiveDate = row.EffectiveDate;
            }
            else if (request.Resource == "Payment")
            {
                var row = await _database.QuerySingleOrDefaultAsync<ResourceDateRow>(
                    @"SELECT ""FlatId"", ""PaymentDate"" AS ""EffectiveDate""
                      FROM ""Payments""
                      WHERE ""Id"" = @Id AND ""SocietyId"" = @SocietyId",
                    new { Id = request.ResourceId, request.SocietyId },
                    cancellationToken);
                if (row == null)
                    return false;
                flatId = row.FlatId;
                effectiveDate = row.EffectiveDate;
            }
            else
            {
                if (!await ExistsInSocietyAsync(
                        "Flats", request, cancellationToken))
                    return false;
                flatId = request.ResourceId;
                effectiveDate = _workflows.Today.ToDateTime();
            }
            return await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""Residents"" r
                  JOIN ""HouseholdAssignments"" o ON o.""PersonProfileId"" = r.""Id""
                    AND o.""SocietyId"" = r.""SocietyId""
                  WHERE r.""SocietyId"" = @SocietyId AND r.""UserId"" = @UserId
                    AND r.""Status"" = 'Active' AND o.""FlatId"" = @FlatId
                    AND o.""EffectiveFrom"" <= @EffectiveDate
                    AND (o.""EffectiveUntil"" IS NULL
                         OR o.""EffectiveUntil"" >= @EffectiveDate)",
                new
                {
                    request.SocietyId,
                    UserId = Guid.Parse(request.UserId),
                    FlatId = flatId,
                    EffectiveDate = effectiveDate
                }, cancellationToken) != 0;
        }

        private Task<bool> ExistsInSocietyAsync(
            string table, SocietyAuthorizationRequest request,
            CancellationToken cancellationToken)
        {
            return ExistsAsync(
                "\"" + table + "\"", "Id", request.ResourceId, cancellationToken,
                request.SocietyId);
        }

        private async Task<bool> ExistsAsync(
            string table, string idColumn, Guid id,
            CancellationToken cancellationToken, Guid? societyId = null)
        {
            var society = societyId.HasValue
                ? " AND \"SocietyId\" = @SocietyId"
                : string.Empty;
            return await _database.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM " + table + " WHERE \"" + idColumn +
                "\" = @Id" + society,
                new { Id = id, SocietyId = societyId }, cancellationToken) != 0;
        }

        private sealed class RoleWindowRow
        {
            public Guid SocietyId { get; set; }
            public string Role { get; set; }
            public DateTime EffectiveFrom { get; set; }
            public DateTime? EffectiveUntil { get; set; }
        }

        private sealed class ResourceDateRow
        {
            public Guid FlatId { get; set; }
            public DateTime EffectiveDate { get; set; }
        }
    }
}
