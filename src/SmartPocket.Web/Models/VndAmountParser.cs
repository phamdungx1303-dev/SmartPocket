using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace SmartPocket.Web.Models;

public enum BudgetAlertLevel
{
    None = 0,
    Near = 1,
    Exceeded = 2
}

public enum VndAmountParseStatus
{
    Valid = 0,
    InvalidFormat = 1,
    PrecisionOverflow = 2
}

public static partial class VndAmountParser
{
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

    [GeneratedRegex(@"^(?:[0-9]+|[0-9]{1,3}(?:\.[0-9]{3})+)(?:,[0-9]+)?$")]
    private static partial Regex VndPattern();

    public static VndAmountParseStatus ParsePositive(string? raw, out decimal amount)
    {
        amount = 0m;
        var input = raw?.Trim() ?? string.Empty;
        if (!VndPattern().IsMatch(input))
        {
            return VndAmountParseStatus.InvalidFormat;
        }

        var parts = input.Split(',', 2);
        var intPart = parts[0].Replace(".", string.Empty, StringComparison.Ordinal);
        var fracPart = parts.Length == 2 ? parts[1] : string.Empty;

        var sigInt = intPart.TrimStart('0');
        var sigFrac = fracPart.TrimEnd('0');

        if (sigInt.Length == 0 && sigFrac.Length == 0)
        {
            return VndAmountParseStatus.InvalidFormat;
        }

        if (sigFrac.Length > 28)
        {
            return VndAmountParseStatus.PrecisionOverflow;
        }

        var significantDigits = (sigInt + sigFrac).TrimStart('0');
        if (significantDigits.Length > 29)
        {
            return VndAmountParseStatus.PrecisionOverflow;
        }

        var unscaled = BigInteger.Parse(significantDigits, CultureInfo.InvariantCulture);
        var exact = new ExactDecimal(unscaled, sigFrac.Length);
        if (!exact.TryToDecimal(out var parsed) || parsed <= 0m)
        {
            return VndAmountParseStatus.PrecisionOverflow;
        }

        amount = parsed;
        return VndAmountParseStatus.Valid;
    }

    public static bool TryParsePositive(string? raw, out decimal amount) =>
        ParsePositive(raw, out amount) == VndAmountParseStatus.Valid;

    public static string FormatLargePercentage(decimal spent, decimal limit) =>
        FormatLargePercentage(ExactDecimal.FromDecimal(spent), ExactDecimal.FromDecimal(limit));

    public static string FormatLargePercentage(ExactDecimal spent, ExactDecimal limit)
    {
        var percent = spent.Unscaled * 100 * BigInteger.Pow(10, limit.Scale)
            / (limit.Unscaled * BigInteger.Pow(10, spent.Scale));
        return percent.ToString(CultureInfo.InvariantCulture);
    }

    public static decimal? TryComputeUtilizationPercent(ExactDecimal spent, decimal limit)
    {
        if (limit <= 0m || !spent.TryToDecimal(out var spentDecimal))
        {
            return null;
        }

        try
        {
            return spentDecimal / limit * 100m;
        }
        catch (OverflowException)
        {
            // The percentage can exceed decimal even when both amounts fit.
            return null;
        }
    }

    public static string FormatUtilizationPercent(
        decimal? utilizationPercent,
        decimal spent,
        decimal limit,
        BudgetAlertLevel alertLevel) =>
        FormatUtilizationPercent(utilizationPercent, ExactDecimal.FromDecimal(spent), limit, alertLevel);

    public static string FormatUtilizationPercent(
        decimal? utilizationPercent,
        ExactDecimal spent,
        decimal limit,
        BudgetAlertLevel alertLevel)
    {
        if (!utilizationPercent.HasValue)
        {
            return $"{FormatLargePercentage(spent, ExactDecimal.FromDecimal(limit))}%";
        }

        var formatted = utilizationPercent.Value.ToString("0.##", ViCulture);
        if (alertLevel == BudgetAlertLevel.None && formatted == "80")
        {
            return "< 80%";
        }

        if (alertLevel == BudgetAlertLevel.Near && formatted == "100")
        {
            return "< 100%";
        }

        return $"{formatted}%";
    }

    public static string FormatExactSum(IEnumerable<decimal> amounts) =>
        ExactDecimal.Sum(amounts).FormatVnd();

    public static BudgetAlertLevel EvaluateBudgetAlert(decimal? limitAmount, decimal spentAmount) =>
        EvaluateBudgetAlert(limitAmount, ExactDecimal.FromDecimal(spentAmount));

    public static BudgetAlertLevel EvaluateBudgetAlert(decimal? limitAmount, ExactDecimal spentAmount)
    {
        if (limitAmount is not > 0m || spentAmount.Sign <= 0)
        {
            return BudgetAlertLevel.None;
        }

        var limit = ExactDecimal.FromDecimal(limitAmount.Value);
        if (spentAmount >= limit)
        {
            return BudgetAlertLevel.Exceeded;
        }

        // Exact 80% threshold check: spent / limit >= 4 / 5  <=>  5 * spent >= 4 * limit
        var left = spentAmount.Unscaled * 5 * BigInteger.Pow(10, limit.Scale);
        var right = limit.Unscaled * 4 * BigInteger.Pow(10, spentAmount.Scale);
        return left >= right ? BudgetAlertLevel.Near : BudgetAlertLevel.None;
    }
}
