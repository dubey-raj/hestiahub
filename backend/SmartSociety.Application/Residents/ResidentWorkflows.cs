using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;

namespace SmartSociety.Application.Residents;

public sealed record CivilPeriod(
    Guid Id, CivilDate EffectiveFrom, CivilDate? EffectiveUntil);

public sealed record CivilPeriodTransition(
    bool ClosesExisting, Guid ExistingId);

public sealed class ResidentWorkflows
{
    public static readonly IReadOnlyCollection<string> DirectoryFields =
        new HashSet<string>(["FullName", "Email", "Phone"]);

    public void ValidateProfile(
        string fullName,
        string? email,
        string? phone,
        string? emergencyContact)
    {
        ValidateText(fullName, 200, nameof(fullName));
        ValidateOptional(email, 256, nameof(email));
        ValidateOptional(phone, 30, nameof(phone));
        ValidateOptional(emergencyContact, 300, nameof(emergencyContact));
    }

    public void ValidateStatus(ResidentStatus? status)
    {
        if (status is not null &&
            !Enum.IsDefined(typeof(ResidentStatus), status.Value))
        {
            throw new ResidentValidationException(
                "The resident status is invalid.");
        }
    }

    public string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value!.Trim();

    public void ValidateText(string value, int maximum, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maximum)
        {
            throw new ResidentValidationException($"{name} is invalid.");
        }
    }

    public void ValidatePeriod(
        CivilDate from, CivilDate? until, string record)
    {
        if (until is not null && until < from)
        {
            throw new ResidentValidationException(
                $"{record} end date cannot precede its start date.");
        }
    }

    public CivilPeriodTransition PlanNewPeriod(
        IReadOnlyList<CivilPeriod> periods,
        CivilDate from,
        CivilDate? until,
        string record)
    {
        ValidatePeriod(from, until, record);
        var current = periods
            .Where(item =>
                item.EffectiveUntil is null && item.EffectiveFrom != from)
            .OrderByDescending(item => item.EffectiveFrom)
            .FirstOrDefault();
        if (current is not null && from <= current.EffectiveFrom)
        {
            throw new ResidentValidationException(
                $"The new {record.ToLowerInvariant()} period overlaps existing history.");
        }
        if (periods.Any(item =>
                item != current &&
                CivilDateWorkflows.PeriodsOverlap(
                    item.EffectiveFrom, item.EffectiveUntil, from, until)))
        {
            throw new ResidentValidationException(
                $"The {record.ToLowerInvariant()} period overlaps existing history.");
        }

        return current is null
            ? new CivilPeriodTransition(false, Guid.Empty)
            : new CivilPeriodTransition(true, current.Id);
    }

    public IReadOnlyList<DirectoryRule> NormalizeDirectoryRules(
        IReadOnlyList<DirectoryRule> rules)
    {
        if (rules is null)
        {
            throw new ArgumentNullException(nameof(rules));
        }

        return rules.Select(rule =>
        {
            if (rule.Subject != "Resident" ||
                !DirectoryFields.Contains(rule.PermittedField) ||
                !SocietyRoleNames.Assignable.Contains(rule.AudienceRole) ||
                rule.AudienceRole == SocietyRoleNames.SocietyAdministrator)
            {
                throw new ResidentValidationException(
                    "The directory rule is invalid.");
            }
            return rule;
        }).Distinct().ToList();
    }

    public HashSet<string> VisibleFields(
        IReadOnlyList<string> roles, IEnumerable<DirectoryRule> rules)
    {
        if (roles.Contains(SocietyRoleNames.SocietyAdministrator))
        {
            return new HashSet<string>(DirectoryFields) { "EmergencyContact" };
        }

        var visible = rules
            .Where(item =>
                item.Subject == "Resident" &&
                roles.Contains(item.AudienceRole))
            .Select(item => item.PermittedField)
            .Distinct()
            .ToList();
        if (roles.Contains(SocietyRoleNames.Treasurer))
        {
            visible.Add("FullName");
        }
        return new HashSet<string>(visible);
    }

    public ResidentSummary Project(
        Resident resident, bool own, IReadOnlyCollection<string> visible) => new(
        resident.Id,
        resident.FullName,
        own || visible.Contains("Email") ? resident.Email : null,
        own || visible.Contains("Phone") ? resident.Phone : null,
        own || visible.Contains("EmergencyContact")
            ? resident.EmergencyContact
            : null,
        own || visible.Contains("EmergencyContact") ? resident.UserId : null,
        resident.Status);

    public void ValidatePage(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
        {
            throw new ResidentValidationException("Invalid pagination.");
        }
    }

    private static void ValidateOptional(string? value, int maximum, string name)
    {
        if (value is not null && string.IsNullOrWhiteSpace(value))
        {
            throw new ResidentValidationException($"{name} is invalid.");
        }
        if (value is not null && value!.Trim().Length > maximum)
        {
            throw new ResidentValidationException($"{name} is invalid.");
        }
    }
}
