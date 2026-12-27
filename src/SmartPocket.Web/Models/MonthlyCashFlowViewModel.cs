using System.Text.RegularExpressions;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Models;

public sealed record CashFlowPresetLink(
    string Label,
    string FromMonth,
    string ToMonth,
    bool IsActive);

public sealed partial class MonthlyCashFlowViewModel
{
    public const int DefaultRangeMonths = 6;
    public const int MaxRangeMonths = 24;

    public required string FromMonth { get; init; }
    public required string ToMonth { get; init; }
    public string? ValidationError { get; init; }
    public MonthlyCashFlowReportDto? Report { get; init; }
    public required IReadOnlyList<CashFlowPresetLink> Presets { get; init; }

    [GeneratedRegex(@"^\d{4}-(0[1-9]|1[0-2])$")]
    private static partial Regex YearMonthPattern();

    public static bool IsValidPeriod(int year, int month) =>
        year is >= 1 and <= 9999 && month is >= 1 and <= 12;

    public static bool TryParseYearMonth(string? raw, out int year, out int month)
    {
        year = 0;
        month = 0;
        var input = raw?.Trim() ?? string.Empty;
        if (!YearMonthPattern().IsMatch(input))
        {
            return false;
        }

        if (!int.TryParse(input[..4], out year) || !int.TryParse(input[5..7], out month))
        {
            return false;
        }

        return IsValidPeriod(year, month);
    }

    public static string FormatYearMonth(int year, int month) => $"{year:D4}-{month:D2}";

    public static int CountMonthsInclusive(int fromYear, int fromMonth, int toYear, int toMonth) =>
        (toYear - fromYear) * 12 + (toMonth - fromMonth) + 1;

    public static (int Year, int Month) ShiftMonthBack(int year, int month, int monthsBack)
    {
        var totalMonths = (year - 1) * 12 + (month - 1) - monthsBack;
        if (totalMonths < 0)
        {
            return (1, 1);
        }

        return (totalMonths / 12 + 1, totalMonths % 12 + 1);
    }

    public static IReadOnlyList<CashFlowPresetLink> BuildPresets(
        int anchorYear,
        int anchorMonth,
        string activeFromMonth,
        string activeToMonth)
    {
        var toValue = FormatYearMonth(anchorYear, anchorMonth);
        return new[] { 3, 6, 12 }
            .Select(span =>
            {
                var (startYear, startMonth) = ShiftMonthBack(anchorYear, anchorMonth, span - 1);
                var fromValue = FormatYearMonth(startYear, startMonth);
                return new CashFlowPresetLink(
                    $"{span} tháng gần nhất",
                    fromValue,
                    toValue,
                    string.Equals(activeFromMonth, fromValue, StringComparison.Ordinal)
                    && string.Equals(activeToMonth, toValue, StringComparison.Ordinal));
            })
            .ToList();
    }
}
