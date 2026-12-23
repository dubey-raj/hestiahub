using System.Globalization;

namespace SmartSociety.Application.Infrastructure;

public static class CivilDateWorkflows
{
    private static readonly TimeSpan IndiaOffset = TimeSpan.FromHours(5.5);

    public static CivilDate IndiaToday(DateTimeOffset utcNow) =>
        CivilDate.FromDateTime(utcNow.ToOffset(IndiaOffset).DateTime);

    public static bool IsEffective(
        CivilDate effectiveFrom, CivilDate? effectiveUntil, CivilDate asOfDate) =>
        effectiveFrom <= asOfDate && (effectiveUntil is null || effectiveUntil >= asOfDate);

    public static bool PeriodsOverlap(
        CivilDate leftFrom, CivilDate? leftUntil, CivilDate rightFrom, CivilDate? rightUntil) =>
        leftFrom <= (rightUntil ?? CivilDate.MaxValue) &&
        (leftUntil ?? CivilDate.MaxValue) >= rightFrom;

    public static CivilDate AddMonthClamped(CivilDate date, int months)
    {
        var target = date.AddMonths(months);
        var lastDay = DateTime.DaysInMonth(target.Year, target.Month);
        return date.Day > lastDay
            ? new CivilDate(target.Year, target.Month, lastDay)
            : new CivilDate(target.Year, target.Month, date.Day);
    }

    public static int FinancialYearStartMonth(string definition)
    {
        if (string.IsNullOrWhiteSpace(definition))
        {
            throw new ArgumentException(
                "The society financial year definition is empty.", nameof(definition));
        }

        var format = CultureInfo.InvariantCulture.DateTimeFormat;
        var tokens = definition.Split(
            ['-', '/', ' ', '–', '—', ':', ','],
            StringSplitOptions.RemoveEmptyEntries);
        foreach (var token in tokens)
        {
            for (var month = 1; month <= 12; month++)
            {
                if (token.Equals(format.GetMonthName(month), StringComparison.OrdinalIgnoreCase) ||
                    token.Equals(
                        format.GetAbbreviatedMonthName(month),
                        StringComparison.OrdinalIgnoreCase))
                {
                    return month;
                }
            }
        }

        throw new ArgumentException(
            $"The society financial year definition '{definition}' must include a valid start month.",
            nameof(definition));
    }

    public static int FinancialYearStartYear(CivilDate date, int startMonth) =>
        date.Month >= startMonth ? date.Year : date.Year - 1;

    public static IReadOnlyList<CivilDate> LateMonthDates(
        CivilDate dueDate, CivilDate asOfDate)
    {
        if (asOfDate <= dueDate)
        {
            return Array.Empty<CivilDate>();
        }

        var elapsedMonths =
            (asOfDate.Year - dueDate.Year) * 12 + asOfDate.Month - dueDate.Month;
        if (asOfDate.Day > dueDate.Day)
        {
            elapsedMonths++;
        }

        var dates = new List<CivilDate>(Math.Max(1, elapsedMonths));
        for (var index = 0; index < Math.Max(1, elapsedMonths); index++)
        {
            dates.Add(AddMonthClamped(dueDate, index));
        }

        return dates;
    }
}
