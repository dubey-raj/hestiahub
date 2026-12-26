using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Residents;

namespace SmartSociety.Application.Residents;

public sealed record HouseholdPeriod(
    Guid Id, CivilDate EffectiveFrom, CivilDate? EffectiveUntil);

public sealed class HouseholdWorkflows
{
    public void ValidatePeriod(CivilDate from, CivilDate? until)
    {
        if (until is not null && until < from)
            throw new ResidentValidationException(
                "The assignment end date cannot precede its start date.");
    }

    public void ValidateNoOverlap(
        IEnumerable<HouseholdPeriod> periods, CivilDate from, CivilDate? until)
    {
        ValidatePeriod(from, until);
        var end = until ?? CivilDate.MaxValue;
        if (periods.Any(period =>
                period.EffectiveFrom <= end &&
                (period.EffectiveUntil ?? CivilDate.MaxValue) >= from))
        {
            throw new ResidentValidationException(
                "The primary household assignment overlaps an existing assignment.");
        }
    }

    public CivilDate ReplacementEndDate(CivilDate effectiveFrom) =>
        effectiveFrom.AddDays(-1);

    public void ValidateTenantDecision(
        TenantApprovalStatus status, string? decisionReason)
    {
        if (status == TenantApprovalStatus.Rejected &&
            string.IsNullOrWhiteSpace(decisionReason))
        {
            throw new ResidentValidationException(
                "A rejection reason is required.");
        }
        if (status is not (TenantApprovalStatus.Approved or
            TenantApprovalStatus.Rejected))
        {
            throw new ResidentValidationException(
                "The tenant approval decision is invalid.");
        }
    }

    public AssignmentKind ParseAssignmentKind(string kind)
    {
        if (!Enum.TryParse<AssignmentKind>(kind?.Trim(), true, out var result) ||
            !Enum.IsDefined(typeof(AssignmentKind), result))
            throw new ResidentValidationException("The primary resident kind is invalid.");
        return result;
    }

    public TenantApprovalStatus ParseTenantDecision(string decision)
    {
        if (!Enum.TryParse<TenantApprovalStatus>(decision?.Trim(), true, out var result) ||
            result is not (TenantApprovalStatus.Approved or TenantApprovalStatus.Rejected))
            throw new ResidentValidationException("The tenant approval decision is invalid.");
        return result;
    }

    public void ValidateHouseholdMember(HouseholdMemberRequest request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Name) ||
            request.Name.Trim().Length > 200)
            throw new ResidentValidationException("The household member name is invalid.");
        if (string.IsNullOrWhiteSpace(request.Relationship) ||
            request.Relationship.Trim().Length > 100)
            throw new ResidentValidationException("The household member relationship is invalid.");
        if (request.ContactEmail is not null && request.ContactEmail.Trim().Length > 256)
            throw new ResidentValidationException("The household member email is invalid.");
        if (request.ContactPhone is not null && request.ContactPhone.Trim().Length > 30)
            throw new ResidentValidationException("The household member phone is invalid.");
    }

    public void ValidateReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw new ResidentValidationException("A reason is required and cannot exceed 500 characters.");
    }

    public static bool IsEffective(
        CivilDate from, CivilDate? until, CivilDate date) =>
        from <= date && (until is null || until >= date);

    public void ValidateAssignmentPeriods(
        IEnumerable<HouseholdPeriod> periods, CivilDate from, CivilDate? until,
        bool closeActivePrimary)
    {
        ValidatePeriod(from, until);
        var list = periods.ToList();
        var replacement = closeActivePrimary
            ? list.Where(period => period.EffectiveUntil is null)
                .OrderByDescending(period => period.EffectiveFrom).FirstOrDefault()
            : null;
        var overlap = list.Where(period => period.Id != replacement?.Id).Any(period =>
            period.EffectiveFrom <= (until ?? CivilDate.MaxValue) &&
            (period.EffectiveUntil ?? CivilDate.MaxValue) >= from);
        if (overlap || replacement is not null && replacement.EffectiveFrom >= from)
            throw new ResidentValidationException(
                "The primary household assignment overlaps an existing assignment.");
    }
}
