using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Identity;
using SmartSociety.Domain.Societies;

namespace SmartSociety.Application.Societies;

public sealed record SocietyFlatInput(
    string Identifier,
    string Type,
    decimal Area,
    int ParkingCount,
    bool UsesSharedParking,
    FlatOccupancyStatus OccupancyStatus);

public sealed record SocietyRoleWindow(
    Guid SocietyId,
    string Role,
    CivilDate EffectiveFrom,
    CivilDate? EffectiveUntil);

public sealed class SocietyWorkflows(IClock clock)
{
    public CivilDate Today => clock.IndiaToday();

    public IReadOnlyList<string> ResolveEffectiveRoles(
        IEnumerable<SocietyRoleWindow> assignments) =>
        assignments
            .Where(item => CivilDateWorkflows.IsEffective(
                item.EffectiveFrom, item.EffectiveUntil, Today))
            .Select(item => item.Role)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(role => role, StringComparer.Ordinal)
            .ToList();

    public IReadOnlyDictionary<Guid, IReadOnlyList<string>>
        ResolveEffectiveRolesBySociety(
            IEnumerable<SocietyRoleWindow> assignments) =>
        assignments
            .Where(item => CivilDateWorkflows.IsEffective(
                item.EffectiveFrom, item.EffectiveUntil, Today))
            .GroupBy(item => item.SocietyId)
            .ToDictionary(
                group => group.Key,
                group => ResolveEffectiveRoles(group));

    public SocietyRegistration NormalizeAndValidateRegistration(SocietyRegistration request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var accounts = new AccountWorkflows();
        var prefix = accounts.NormalizePrefix(request.Prefix);
        ValidateText(request.Name, nameof(request.Name), 200);
        ValidateText(request.Address, nameof(request.Address), 1000);
        ValidateText(
            request.FinancialYearDefinition,
            nameof(request.FinancialYearDefinition),
            100);
        return request with
        {
            Prefix = prefix,
            Name = request.Name.Trim(),
            Address = request.Address.Trim(),
            FinancialYearDefinition = request.FinancialYearDefinition.Trim()
        };
    }

    public SocietyUserCreation ValidateUserCreation(
        SocietyUserCreation request, string actorId)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var username = new AccountWorkflows().NormalizeUsername(request.Username);
        ValidateOptionalText(request.Email, nameof(request.Email), 256);
        if (!SocietyRoleNames.Assignable.Contains(request.Role))
        {
            throw new SocietyValidationException(
                "The role cannot be assigned as a society role.");
        }
        if (request.EffectiveUntil is not null &&
            request.EffectiveUntil < request.EffectiveFrom)
        {
            throw new SocietyValidationException(
                "The role end date cannot precede its start date.");
        }
        if (string.IsNullOrWhiteSpace(actorId))
        {
            throw new SocietyValidationException("A user identifier is required.");
        }

        return request with
        {
            Username = username,
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email?.Trim()
        };
    }

    public void ValidateInitialAdministrator(string email, string password)
    {
        ValidateText(email, nameof(email), 256);
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new ArgumentException(
                "The password is required.", nameof(password));
        }
    }

    public void ValidateEffectivePeriod(CivilDate from, CivilDate? until)
    {
        if (until is not null && until < from)
        {
            throw new SocietyValidationException(
                "The role end date cannot precede its start date.");
        }
    }

    public void ValidateMembershipAssignment(
        string actorId,
        string userId,
        string role,
        CivilDate effectiveFrom,
        CivilDate? effectiveUntil)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException(
                "A user identifier is required.", nameof(userId));
        }
        if (!SocietyRoleNames.Assignable.Contains(role))
        {
            throw new SocietyValidationException(
                "The role cannot be assigned as a society role.");
        }
        if (userId == actorId)
        {
            throw new SocietyValidationException(
                "A user cannot assign or change their own society role.");
        }
        ValidateEffectivePeriod(effectiveFrom, effectiveUntil);
    }

    public SocietyFlatInput ValidateFlat(
        string identifier,
        string type,
        decimal area,
        int parkingCount,
        bool usesSharedParking,
        string occupancyStatus)
    {
        ValidateText(identifier, nameof(identifier), 100);
        ValidateText(type, nameof(type), 100);
        if (area <= 0)
        {
            throw new SocietyValidationException(
                "Flat area must be greater than zero.");
        }
        if (parkingCount < 0)
        {
            throw new SocietyValidationException(
                "Parking allocation cannot be negative.");
        }
        if (!Enum.TryParse<FlatOccupancyStatus>(
                occupancyStatus, true, out var status) ||
            !Enum.IsDefined(typeof(FlatOccupancyStatus), status))
        {
            throw new SocietyValidationException(
                "The occupancy status is invalid.");
        }

        return new SocietyFlatInput(
            identifier.Trim(),
            type.Trim(),
            decimal.Round(area, 2),
            usesSharedParking ? Math.Max(1, parkingCount) : 0,
            usesSharedParking,
            status);
    }

    public IReadOnlyList<PermissionRecord> NormalizePermissions(
        string actorId,
        IReadOnlyList<PermissionRecord> permissions,
        IReadOnlyList<PermissionRecord> actorGrants,
        IReadOnlyList<PermissionRecord> existing,
        IReadOnlyList<string> actorRoles)
    {
        if (string.IsNullOrWhiteSpace(actorId))
        {
            throw new SocietyValidationException("A user identifier is required.");
        }
        if (permissions is null)
        {
            throw new ArgumentNullException(nameof(permissions));
        }

        var unique = permissions.Select(item =>
        {
            if (!SocietyRoleNames.Assignable.Contains(item.Role))
            {
                throw new SocietyValidationException(
                    "The permission role is invalid.");
            }
            ValidateText(item.Resource, nameof(item.Resource), 100);
            ValidateText(item.Action, nameof(item.Action), 50);
            return new PermissionRecord(
                item.Role, item.Resource.Trim(), item.Action.Trim());
        }).Distinct().ToList();

        var denied = unique.FirstOrDefault(item =>
            !actorGrants.Any(grant =>
                grant.Resource == item.Resource && grant.Action == item.Action));
        if (denied is not null)
        {
            throw new SocietyValidationException(
                "A society administrator cannot grant a permission they do not hold.");
        }

        var expandedOwnRole = unique.FirstOrDefault(candidate =>
            actorRoles.Contains(candidate.Role) &&
            !existing.Any(current =>
                current.Role == candidate.Role &&
                current.Resource == candidate.Resource &&
                current.Action == candidate.Action));
        if (expandedOwnRole is not null)
        {
            throw new SocietyValidationException(
                "A user cannot expand a role they hold.");
        }

        return unique;
    }

    public IReadOnlyList<PermissionRecord> DefaultSocietyPermissions()
    {
        var administratorActions = new (string Resource, string[] Actions)[]
        {
            ("SocietyProfile", ["Read", "Update"]),
            ("Building", ["Read", "Create"]),
            ("Wing", ["Read", "Create"]),
            ("Floor", ["Read", "Create"]),
            ("Flat", ["Read", "Create", "Update"]),
            ("SocietyMembership", ["Read", "Create", "Update"]),
            ("RolePermission", ["Read", "Update"]),
            ("Resident", ["Read", "Create", "Update"]),
            ("FamilyMember", ["Read", "Create"]),
            ("HouseholdAssignment", ["Read", "Create", "Update"]),
            ("HouseholdMember", ["Read", "Create", "Update", "Delete"]),
            ("TenantApprovalRequest", ["Read", "Create"]),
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
        var grants = administratorActions.SelectMany(pair =>
            pair.Actions.Select(action => new PermissionRecord(
                SocietyRoleNames.SocietyAdministrator, pair.Resource, action))).ToList();
        grants.AddRange(
        [
            new(SocietyRoleNames.Treasurer, "Flat", "Read"),
            new(SocietyRoleNames.Treasurer, "ChargeRule", "Read"),
            new(SocietyRoleNames.Treasurer, "ChargeRule", "Create"),
            new(SocietyRoleNames.Treasurer, "BillingCycle", "Read"),
            new(SocietyRoleNames.Treasurer, "BillingCycle", "Create"),
            new(SocietyRoleNames.Treasurer, "Invoice", "Read"),
            new(SocietyRoleNames.Treasurer, "Invoice", "Create"),
            new(SocietyRoleNames.Treasurer, "Payment", "Read"),
            new(SocietyRoleNames.Treasurer, "Payment", "Create"),
            new(SocietyRoleNames.Treasurer, "FlatBalance", "Read"),
            new(SocietyRoleNames.Treasurer, "FinancialAdjustment", "Read"),
            new(SocietyRoleNames.Treasurer, "FinancialAdjustment", "Create"),
            new(SocietyRoleNames.Treasurer, "Notification", "Read"),
            new(SocietyRoleNames.Treasurer, "Dashboard", "Read"),
            new(SocietyRoleNames.Treasurer, "Report", "Read"),
            new(SocietyRoleNames.FlatOwner, "Invoice", "Read"),
            new(SocietyRoleNames.FlatOwner, "Payment", "Read"),
            new(SocietyRoleNames.FlatOwner, "FlatBalance", "Read"),
            new(SocietyRoleNames.FlatOwner, "MyFlat", "Read"),
            new(SocietyRoleNames.FlatOwner, "Notification", "Read"),
            new(SocietyRoleNames.FlatOwner, "Dashboard", "Read"),
            new(SocietyRoleNames.FlatOwner, "HouseholdAssignment", "Read"),
            new(SocietyRoleNames.FlatOwner, "HouseholdMember", "Read"),
            new(SocietyRoleNames.FlatOwner, "HouseholdMember", "Create"),
            new(SocietyRoleNames.FlatOwner, "HouseholdMember", "Update"),
            new(SocietyRoleNames.FlatOwner, "HouseholdMember", "Delete"),
            new(SocietyRoleNames.FlatOwner, "TenantApprovalRequest", "Create"),
            new(SocietyRoleNames.Tenant, "Notification", "Read"),
            new(SocietyRoleNames.Tenant, "HouseholdAssignment", "Read"),
            new(SocietyRoleNames.Tenant, "HouseholdMember", "Read"),
            new(SocietyRoleNames.CommitteeMember, "HouseholdAssignment", "Read"),
            new(SocietyRoleNames.CommitteeMember, "HouseholdMember", "Read"),
            new(SocietyRoleNames.CommitteeMember, "TenantApprovalRequest", "Read"),
            new(SocietyRoleNames.CommitteeMember, "TenantApprovalRequest", "Create"),
            new(SocietyRoleNames.CommitteeMember, "TenantApprovalRequest", "Decide"),
            new(SocietyRoleNames.CommitteeMember, "Notification", "Read"),
            new(SocietyRoleNames.MaintenanceStaff, "Notification", "Read")
        ]);
        return grants;
    }

    public void ValidateText(string value, string name, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maxLength)
        {
            throw new SocietyValidationException(
                $"{name} is required and cannot exceed {maxLength} characters.");
        }
    }

    private static void ValidateOptionalText(string? value, string name, int maxLength)
    {
        if (value is not null && value.Trim().Length > maxLength)
            throw new SocietyValidationException(
                $"{name} cannot exceed {maxLength} characters.");
    }

    public int CheckedOffset(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
        {
            throw new SocietyValidationException("Invalid pagination.");
        }

        var offset = ((long)page - 1) * pageSize;
        if (offset > int.MaxValue)
        {
            throw new SocietyValidationException("The requested page is too large.");
        }

        return (int)offset;
    }
}
