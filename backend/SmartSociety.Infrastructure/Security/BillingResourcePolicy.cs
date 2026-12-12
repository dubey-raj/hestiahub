using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Security;

public sealed class BillingResourcePolicy(SocietyDbContext db, TimeProvider timeProvider)
    : ISocietyResourcePolicy
{
    public const string ChargeRule = "ChargeRule";
    public const string BillingCycle = "BillingCycle";
    public const string Invoice = "Invoice";
    public const string Notification = "Notification";
    public const string Payment = "Payment";
    public const string FlatBalance = "FlatBalance";
    public const string MyFlat = "MyFlat";
    public const string FinancialAdjustment = "FinancialAdjustment";
    public const string Dashboard = "Dashboard";
    public const string Report = "Report";
    public const string NotificationDeliveryFailure = "NotificationDeliveryFailure";

    private static readonly HashSet<string> Resources =
        [
            ChargeRule, BillingCycle, Invoice, Notification, Payment, FlatBalance, MyFlat,
            FinancialAdjustment, Dashboard, Report, NotificationDeliveryFailure
        ];

    public bool Supports(string resource) => Resources.Contains(resource);

    public async Task<bool> IsAllowedAsync(
        SocietyAuthorizationRequest request, string role, CancellationToken cancellationToken)
    {
        if (!await db.Societies.AsNoTracking().AnyAsync(
                society => society.Id == request.SocietyId, cancellationToken))
            return false;
        if (role is SocietyRoleNames.FlatOwner or SocietyRoleNames.Tenant &&
            !await db.Residents.AsNoTracking().AnyAsync(item =>
                item.SocietyId == request.SocietyId && item.UserId == request.UserId &&
                item.Status == ResidentStatus.Active, cancellationToken))
            return false;
        if (request.Resource == Notification)
            return request.Action == "Read" && request.ResourceId == request.SocietyId;
        if (request.Resource == Report)
            return request.Action == "Read" && request.ResourceId == request.SocietyId &&
                role is SocietyRoleNames.SocietyAdministrator or SocietyRoleNames.Treasurer;
        if (request.Resource is Dashboard or NotificationDeliveryFailure)
            return request.Action == "Read" && request.ResourceId == request.SocietyId;
        if (request.Resource == MyFlat)
            return request.Action == "Read" && request.ResourceId == request.SocietyId &&
                role == SocietyRoleNames.FlatOwner;
        if (request.Resource == FinancialAdjustment)
        {
            if (role == SocietyRoleNames.Treasurer && request.Action is "Read" or "Create")
                return true;
            return role == SocietyRoleNames.SocietyAdministrator && request.Action == "Read";
        }

        if (role is SocietyRoleNames.SocietyAdministrator or SocietyRoleNames.Treasurer)
        {
            if (request.Resource == Payment && request.Action == "Create" &&
                role != SocietyRoleNames.Treasurer)
                return false;
            if (request.ResourceId == request.SocietyId)
                return true;
            return request.Resource switch
            {
                ChargeRule => await db.ChargeRules.AsNoTracking().AnyAsync(item =>
                    item.Id == request.ResourceId && item.SocietyId == request.SocietyId,
                    cancellationToken),
                BillingCycle => await db.BillingCycles.AsNoTracking().AnyAsync(item =>
                    item.Id == request.ResourceId && item.SocietyId == request.SocietyId,
                    cancellationToken),
                Invoice => await db.Invoices.AsNoTracking().AnyAsync(item =>
                    item.Id == request.ResourceId && item.SocietyId == request.SocietyId,
                    cancellationToken),
                Payment => await db.Payments.AsNoTracking().AnyAsync(item =>
                    item.Id == request.ResourceId && item.SocietyId == request.SocietyId,
                    cancellationToken),
                FlatBalance => await db.Flats.AsNoTracking().AnyAsync(item =>
                    item.Id == request.ResourceId && item.SocietyId == request.SocietyId,
                    cancellationToken),
                _ => false
            };
        }

        if (role != SocietyRoleNames.FlatOwner || request.Action != "Read" ||
            request.Resource is not (Invoice or Payment or FlatBalance))
            return false;
        if (request.ResourceId == request.SocietyId && request.Resource is Invoice or Payment)
            return true;
        var flatAndDate = request.Resource switch
        {
            Invoice => await db.Invoices.AsNoTracking()
                .Where(item => item.Id == request.ResourceId && item.SocietyId == request.SocietyId)
                .Select(item => new { item.FlatId, Date = item.IssueDate })
                .SingleOrDefaultAsync(cancellationToken),
            Payment => await db.Payments.AsNoTracking()
                .Where(item => item.Id == request.ResourceId && item.SocietyId == request.SocietyId)
                .Select(item => new { item.FlatId, Date = item.PaymentDate })
                .SingleOrDefaultAsync(cancellationToken),
            FlatBalance => await db.Flats.AsNoTracking()
                .Where(item => item.Id == request.ResourceId && item.SocietyId == request.SocietyId)
                .Select(item => new
                {
                    FlatId = item.Id,
                    Date = DateOnly.FromDateTime(
                        timeProvider.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime)
                }).SingleOrDefaultAsync(cancellationToken),
            _ => null
        };
        if (flatAndDate is null)
            return false;
        return await (
            from resident in db.Residents.AsNoTracking()
            join ownership in db.Ownerships.AsNoTracking()
                on resident.Id equals ownership.ResidentId
            where resident.SocietyId == request.SocietyId && resident.UserId == request.UserId &&
                resident.Status == ResidentStatus.Active &&
                ownership.SocietyId == request.SocietyId && ownership.FlatId == flatAndDate.FlatId &&
                ownership.EffectiveFrom <= flatAndDate.Date &&
                (ownership.EffectiveUntil == null || ownership.EffectiveUntil >= flatAndDate.Date)
            select ownership.Id).AnyAsync(cancellationToken);
    }
}
