using System.Globalization;
using System.Text.Json.Serialization;

namespace SmartSociety.Domain.Dates;

[JsonConverter(typeof(CivilDateJsonConverter))]
public readonly struct CivilDate : IEquatable<CivilDate>, IComparable<CivilDate>, IComparable, IFormattable
{
    private readonly int _dayNumber;

    public CivilDate(int year, int month, int day)
    {
        if (year < 1 || year > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(year), "Year must be between 1 and 9999.");
        }

        if (month < 1 || month > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), "Month must be between 1 and 12.");
        }

        if (day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            throw new ArgumentOutOfRangeException(nameof(day), "Day is invalid for the specified month.");
        }

        _dayNumber = (int)(new DateTime(
            year, month, day, 0, 0, 0, DateTimeKind.Unspecified).Ticks / TimeSpan.TicksPerDay);
    }

    public int Year => ToDateTime().Year;

    public int Month => ToDateTime().Month;

    public int Day => ToDateTime().Day;

    public int DayNumber => _dayNumber;

    public static CivilDate MinValue { get; } = new(1, 1, 1);

    public static CivilDate MaxValue { get; } = new(9999, 12, 31);

    public static CivilDate FromDateTime(DateTime dateTime) =>
        new(dateTime.Year, dateTime.Month, dateTime.Day);

    public static CivilDate ParseExact(
        string value,
        string format,
        IFormatProvider provider,
        DateTimeStyles styles = DateTimeStyles.None)
    {
        if (!TryParseExact(value, format, provider, styles, out var result))
        {
            throw new FormatException($"The value '{value}' is not a valid civil date.");
        }

        return result;
    }

    public static bool TryParseExact(
        string? value,
        string format,
        IFormatProvider? provider,
        DateTimeStyles styles,
        out CivilDate result)
    {
        if (string.Equals(format, "yyyy-MM-dd", StringComparison.Ordinal) &&
            (styles & ~(DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AllowTrailingWhite)) == 0 &&
            DateTime.TryParseExact(
                value,
                "yyyy-MM-dd",
                provider,
                DateTimeStyles.None,
                out var dateTime))
        {
            result = FromDateTime(dateTime);
            return true;
        }

        result = default;
        return false;
    }

    public static bool TryParse(
        string? value,
        IFormatProvider? provider,
        out CivilDate result) =>
        TryParseExact(value, "yyyy-MM-dd", provider, DateTimeStyles.None, out result);

    public static bool TryParse(string? value, out CivilDate result) =>
        TryParse(value, CultureInfo.InvariantCulture, out result);

    public CivilDate AddDays(int value)
    {
        var date = ToDateTime().AddDays(value);
        return FromDateTime(date);
    }

    public CivilDate AddMonths(int months)
    {
        var target = ToDateTime().AddMonths(months);
        var day = Math.Min(Day, DateTime.DaysInMonth(target.Year, target.Month));
        return new CivilDate(target.Year, target.Month, day);
    }

    public CivilDate AddYears(int years)
    {
        var targetYear = Year + years;
        var day = Math.Min(Day, DateTime.DaysInMonth(targetYear, Month));
        return new CivilDate(targetYear, Month, day);
    }

    public DateTime ToDateTime() => DateTime.SpecifyKind(
        DateTime.MinValue.AddDays(_dayNumber), DateTimeKind.Unspecified);

    public int CompareTo(CivilDate other) => _dayNumber.CompareTo(other._dayNumber);

    public int CompareTo(object? obj)
    {
        if (obj is null)
        {
            return 1;
        }

        return obj is CivilDate other
            ? CompareTo(other)
            : throw new ArgumentException("Object must be a CivilDate.", nameof(obj));
    }

    public bool Equals(CivilDate other) => _dayNumber == other._dayNumber;

    public override bool Equals(object? obj) => obj is CivilDate other && Equals(other);

    public override int GetHashCode() => _dayNumber;

    public override string ToString() => ToString(CultureInfo.InvariantCulture);

    public string ToString(IFormatProvider? provider) =>
        Year.ToString("D4", provider) + "-" +
        Month.ToString("D2", provider) + "-" +
        Day.ToString("D2", provider);

    public string ToString(string? format) =>
        ToString(format, CultureInfo.CurrentCulture);

    public string ToString(string? format, IFormatProvider? formatProvider) =>
        string.IsNullOrEmpty(format)
            ? ToString(formatProvider)
            : ToDateTime().ToString(format, formatProvider);

    public static bool operator ==(CivilDate left, CivilDate right) => left.Equals(right);

    public static bool operator !=(CivilDate left, CivilDate right) => !left.Equals(right);

    public static bool operator <(CivilDate left, CivilDate right) => left.CompareTo(right) < 0;

    public static bool operator <=(CivilDate left, CivilDate right) => left.CompareTo(right) <= 0;

    public static bool operator >(CivilDate left, CivilDate right) => left.CompareTo(right) > 0;

    public static bool operator >=(CivilDate left, CivilDate right) => left.CompareTo(right) >= 0;
}
