using System.Globalization;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Societies;

namespace SmartSociety.Application.Billing;

public sealed record ValidatedChargeRule(
    CreateChargeRule Input,
    ChargeBasis Basis,
    ChargeApplicability Applicability,
    ChargeQuantitySource QuantitySource);

public sealed record PenaltyPolicyWindow(
    Guid Id,
    decimal MonthlyAmount,
    decimal TaxRate,
    CivilDate EffectiveFrom,
    CivilDate? EffectiveUntil);

public sealed class BillingWorkflows
{
    public InvoiceRecipientType RecipientType(Flat flat) =>
        flat.OccupancyStatus is
            FlatOccupancyStatus.OccupiedOwner or
            FlatOccupancyStatus.OccupiedTenant
            ? InvoiceRecipientType.Person
            : InvoiceRecipientType.Society;

    public bool RequiresPrimaryResident(Flat flat) =>
        flat.OccupancyStatus is
            FlatOccupancyStatus.OccupiedOwner or
            FlatOccupancyStatus.OccupiedTenant;

    public ValidatedChargeRule ValidateChargeRule(CreateChargeRule request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        ValidateText(request.Name, 100, "Name");
        ValidateText(request.Category, 100, "Category");
        ValidateText(request.InvoiceGroup, 100, "Invoice group");
        if (!Enum.TryParse<ChargeBasis>(
                request.Basis, true, out var basis) ||
            !Enum.IsDefined(typeof(ChargeBasis), basis))
        {
            throw new BillingValidationException(
                "Basis must be Fixed or Area.");
        }
        if (!Enum.TryParse<ChargeApplicability>(
                request.Applicability, true, out var applicability) ||
            !Enum.IsDefined(typeof(ChargeApplicability), applicability))
        {
            throw new BillingValidationException(
                "The charge applicability is invalid.");
        }
        if (!Enum.TryParse<ChargeQuantitySource>(
                request.QuantitySource, true, out var quantitySource) ||
            !Enum.IsDefined(typeof(ChargeQuantitySource), quantitySource))
        {
            throw new BillingValidationException(
                "The quantity source is invalid.");
        }
        if (request.Rate < 0 ||
            decimal.Round(request.Rate, 4) != request.Rate)
        {
            throw new BillingValidationException(
                "Rate must be a non-negative value with at most 4 decimals.");
        }
        if (request.TaxRate is < 0 or > 100 ||
            decimal.Round(request.TaxRate, 4) != request.TaxRate)
        {
            throw new BillingValidationException(
                "Tax rate must be between 0 and 100 with at most 4 decimals.");
        }
        if (request.EffectiveUntil is not null &&
            request.EffectiveUntil < request.EffectiveFrom)
        {
            throw new BillingValidationException(
                "Effective until cannot precede effective from.");
        }

        return new ValidatedChargeRule(
            request with
            {
                Name = request.Name.Trim(),
                Category = request.Category.Trim(),
                InvoiceGroup = request.InvoiceGroup.Trim()
            },
            basis,
            applicability,
            quantitySource);
    }

    public CreateBillingCycle ValidateBillingCycle(CreateBillingCycle request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        ValidateText(request.Name, 100, "Name");
        if (request.EndDate < request.StartDate)
        {
            throw new BillingValidationException(
                "Cycle end date cannot precede its start date.");
        }
        if (request.DueDate < request.EndDate)
        {
            throw new BillingValidationException(
                "Cycle due date cannot precede its end date.");
        }
        return request with { Name = request.Name.Trim() };
    }

    public void ValidatePenaltyPolicy(UpsertPenaltyPolicy request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        if (request.MonthlyAmount < 0 ||
            RoundCurrency(request.MonthlyAmount) != request.MonthlyAmount)
        {
            throw new BillingValidationException(
                "Penalty monthly amount must be non-negative with two decimal places.");
        }
        if (request.TaxRate is < 0 or > 100 ||
            decimal.Round(request.TaxRate, 4) != request.TaxRate)
        {
            throw new BillingValidationException(
                "Penalty tax rate must be between 0 and 100 with at most four decimals.");
        }
    }

    public string ValidateGeneration(
        string invoiceGroup, IReadOnlyList<Guid> flatIds)
    {
        ValidateText(invoiceGroup, 100, "Invoice group");
        if (flatIds is null ||
            flatIds.Count is 0 or > 100 ||
            flatIds.Contains(Guid.Empty))
        {
            throw new BillingValidationException(
                "Provide between 1 and 100 flat identifiers.");
        }
        return invoiceGroup.Trim();
    }

    public void ValidateFilter(InvoiceListFilter filter)
    {
        if (filter is null)
        {
            throw new ArgumentNullException(nameof(filter));
        }
        ValidatePage(filter.Page, filter.PageSize);
        if (filter.IssueMonth is < 1 or > 12)
        {
            throw new BillingValidationException(
                "The invoice month filter is invalid.");
        }
    }

    public InvoiceStatus ParseInvoiceStatus(string? value)
    {
        if (!Enum.TryParse<InvoiceStatus>(
                value, true, out var status) ||
            !Enum.IsDefined(typeof(InvoiceStatus), status))
        {
            throw new BillingValidationException(
                "The invoice status filter is invalid.");
        }
        return status;
    }

    public (CivilDate Start, CivilDate EndExclusive) InvoiceIssuePeriod(
        InvoiceListFilter filter)
    {
        if (filter.IssueMonth is not null || filter.IssueYear is not null)
        {
            var year = filter.IssueYear ?? filter.FromDate.Year;
            var month = filter.IssueMonth ?? 1;
            if (month is < 1 or > 12)
            {
                throw new BillingValidationException(
                    "The invoice month filter is invalid.");
            }
            var start = new CivilDate(year, month, 1);
            return (start, start.AddMonths(1));
        }

        return (filter.FromDate, CivilDate.MaxValue);
    }

    public bool IsPrivileged(IReadOnlyList<string> roles) =>
        roles.Contains(SocietyRoleNames.SocietyAdministrator) ||
        roles.Contains(SocietyRoleNames.Treasurer);

    public IReadOnlyList<ChargeRule> ApplicableRules(
        IEnumerable<ChargeRule> rules,
        Guid flatId,
        Flat flat,
        IReadOnlyCollection<string> occupantTypes)
    {
        var candidates = rules.ToList();
        var specificCategories = new HashSet<string>(candidates
            .Where(item => item.FlatId == flatId)
            .Select(item => item.Category), StringComparer.Ordinal);
        candidates = candidates.Where(item =>
            item.FlatId == flatId ||
            !specificCategories.Contains(item.Category)).ToList();

        return candidates.Where(rule =>
            rule.Applicability == ChargeApplicability.All ||
            rule.Applicability == ChargeApplicability.OwnerOccupied &&
                occupantTypes.Any(type =>
                    type.Equals("Owner", StringComparison.OrdinalIgnoreCase)) ||
            rule.Applicability == ChargeApplicability.TenantOccupied &&
                occupantTypes.Any(type =>
                    type.Equals("Tenant", StringComparison.OrdinalIgnoreCase)) ||
            rule.Applicability == ChargeApplicability.Vacant &&
                flat.OccupancyStatus == FlatOccupancyStatus.Vacant &&
                occupantTypes.Count == 0 ||
            rule.Applicability == ChargeApplicability.SharedParking &&
                flat.UsesSharedParking).ToList();
    }

    public decimal Quantity(
        ChargeRule rule, Flat flat, decimal residentCount) =>
        rule.QuantitySource switch
        {
            ChargeQuantitySource.Fixed => 1m,
            ChargeQuantitySource.FlatArea => flat.Area,
            ChargeQuantitySource.ParkingAllocation => flat.ParkingCount,
            ChargeQuantitySource.ResidentCount => residentCount,
            _ => rule.Basis == ChargeBasis.Fixed ? 1m : flat.Area
        };

    public (decimal Amount, decimal Tax) CalculateLine(
        decimal quantity, decimal rate, decimal taxRate) =>
        (
            RoundCurrency(quantity * rate),
            RoundCurrency(RoundCurrency(quantity * rate) * taxRate / 100m)
        );

    public decimal RoundCurrency(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public void ValidateCurrencyPrecision(decimal amount)
    {
        if (amount > 0 && RoundCurrency(amount) != amount)
        {
            throw new BillingValidationException(
                "The invoice amount is not in paise precision.");
        }
    }

    public string FormatAmount(decimal amount) =>
        amount.ToString("0.00", CultureInfo.InvariantCulture);

    public bool IsValidVpa(string vpa)
    {
        var separator = vpa.IndexOf('@');
        return vpa.Length <= 255 &&
            separator > 0 &&
            separator < vpa.Length - 1 &&
            separator == vpa.LastIndexOf('@') &&
            vpa.All(character =>
                character is >= 'a' and <= 'z' ||
                character is >= 'A' and <= 'Z' ||
                character is >= '0' and <= '9' ||
                character is '.' or '_' or '-' or '@');
    }

    public string BuildPaymentUri(
        string vpa,
        string societyName,
        string amount,
        string reference,
        Guid invoiceId)
    {
        var parameters = new[]
        {
            ("pa", vpa),
            ("pn", societyName),
            ("am", amount),
            ("cu", "INR"),
            ("tr", reference),
            ("tn", $"Invoice {invoiceId:D}")
        };
        return "upi://pay?" + string.Join("&", parameters.Select(item =>
            $"{Uri.EscapeDataString(item.Item1)}=" +
            $"{Uri.EscapeDataString(item.Item2)}"));
    }

    public string DisplayStatus(
        InvoiceStatus stored, decimal originalOutstanding, decimal penaltyDue)
    {
        if (stored == InvoiceStatus.Cancelled)
        {
            return stored.ToString();
        }
        return originalOutstanding <= 0 && penaltyDue <= 0
            ? InvoiceStatus.Paid.ToString()
            : originalOutstanding <= 0 || stored == InvoiceStatus.PartiallyPaid
                ? InvoiceStatus.PartiallyPaid.ToString()
                : InvoiceStatus.Issued.ToString();
    }

    public PenaltyProjection CalculatePenalty(
        CivilDate dueDate,
        CivilDate accrualThrough,
        CivilDate asOfDate,
        IReadOnlyList<PenaltyPolicyWindow> policies,
        decimal settledPrincipal,
        decimal settledTax)
    {
        var lateMonthDates = CivilDateWorkflows.LateMonthDates(
            dueDate, accrualThrough);
        decimal accrued = 0;
        decimal tax = 0;
        decimal monthlyAmount = 0;
        decimal taxRate = 0;
        foreach (var date in lateMonthDates)
        {
            var policy = policies
                .Where(item => CivilDateWorkflows.IsEffective(
                    item.EffectiveFrom, item.EffectiveUntil, date))
                .OrderByDescending(item => item.EffectiveFrom)
                .ThenByDescending(item => item.Id)
                .FirstOrDefault();
            if (policy is null)
            {
                continue;
            }
            monthlyAmount = policy.MonthlyAmount;
            taxRate = policy.TaxRate;
            var periodPenalty = RoundCurrency(policy.MonthlyAmount);
            accrued += periodPenalty;
            tax += RoundCurrency(periodPenalty * policy.TaxRate / 100m);
        }

        var dueTax = Math.Max(0, tax - settledTax);
        var dueWithTax =
            Math.Max(0, accrued - settledPrincipal) + dueTax;
        return new PenaltyProjection(
            monthlyAmount,
            taxRate,
            lateMonthDates.Count,
            accrued,
            settledPrincipal + settledTax,
            dueWithTax,
            dueTax,
            asOfDate);
    }

    public int CheckedOffset(int page, int pageSize)
    {
        ValidatePage(page, pageSize);
        var offset = ((long)page - 1) * pageSize;
        if (offset > int.MaxValue)
        {
            throw new BillingValidationException(
                "The requested page is too large.");
        }
        return (int)offset;
    }

    public void ValidatePage(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
        {
            throw new BillingValidationException("Invalid pagination.");
        }
    }

    public void ValidateText(string value, int maximum, string name)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Trim().Length > maximum)
        {
            throw new BillingValidationException($"{name} is invalid.");
        }
    }
}
