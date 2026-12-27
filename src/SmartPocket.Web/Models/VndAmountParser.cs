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

public static partial class VndAmountParser
{
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

    [GeneratedRegex(@"^(?:[0-9]+|[0-9]{1,3}(?:\.[0-9]{3})+)(?:,[0-9]+)?$")]
    private static partial Regex VndPattern();

    public static bool TryParsePositive(string? raw, out decimal amount)
    {
        amount = 0m;
        var input = raw?.Trim() ?? string.Empty;
        if (!VndPattern().IsMatch(input))
        {
            return false;
        }

        if (!decimal.TryParse(
                input,
                NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint,
                ViCulture,
                out var parsed) || parsed <= 0m)
        {
            return false;
        }

        amount = parsed;
        return true;
    }

    public static string FormatLargePercentage(decimal spent, decimal limit)
    {
        var (numerator, numeratorScale) = GetParts(spent);
        var (denominator, denominatorScale) = GetParts(limit);
        var percent = numerator * 100 * BigInteger.Pow(10, denominatorScale)
            / (denominator * BigInteger.Pow(10, numeratorScale));
        return percent.ToString(CultureInfo.InvariantCulture);
    }

    public static string FormatUtilizationPercent(
        decimal? utilizationPercent,
        decimal spent,
        decimal limit,
        BudgetAlertLevel alertLevel)
    {
        if (!utilizationPercent.HasValue)
        {
            return $"{FormatLargePercentage(spent, limit)}%";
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

    private static (BigInteger Unscaled, int Scale) GetParts(decimal amount)
    {
        var bits = decimal.GetBits(amount);
        var unscaled = ((BigInteger)(uint)bits[2] << 64)
            | ((BigInteger)(uint)bits[1] << 32)
            | (uint)bits[0];
        if (amount < 0)
            unscaled = -unscaled;
        return (unscaled, (bits[3] >> 16) & 0x7F);
    }

    public static string FormatExactSum(IEnumerable<decimal> amounts)
    {
        var items = new List<(BigInteger Unscaled, int Scale)>();
        var maxScale = 0;

        foreach (var amount in amounts)
        {
            var (unscaled, scale) = GetParts(amount);
            if (scale > maxScale)
            {
                maxScale = scale;
            }

            items.Add((unscaled, scale));
        }

        if (items.Count == 0)
        {
            return "0";
        }

        var total = BigInteger.Zero;
        foreach (var (unscaled, scale) in items)
        {
            total += scale == maxScale
                ? unscaled
                : unscaled * BigInteger.Pow(10, maxScale - scale);
        }

        if (total.IsZero)
        {
            return "0";
        }

        var sign = total.Sign < 0 ? "-" : string.Empty;
        var absTotal = BigInteger.Abs(total);

        if (maxScale == 0)
        {
            return sign + absTotal.ToString("N0", ViCulture);
        }

        var divisor = BigInteger.Pow(10, maxScale);
        var intPart = BigInteger.DivRem(absTotal, divisor, out var fracPart);
        var intFormatted = intPart.ToString("N0", ViCulture);

        if (fracPart.IsZero)
        {
            return sign + intFormatted;
        }

        var fracFormatted = fracPart
            .ToString(CultureInfo.InvariantCulture)
            .PadLeft(maxScale, '0')
            .TrimEnd('0');

        return $"{sign}{intFormatted},{fracFormatted}";
    }

    public static BudgetAlertLevel EvaluateBudgetAlert(decimal? limitAmount, decimal spentAmount)
    {
        if (limitAmount is not > 0m || spentAmount <= 0m)
        {
            return BudgetAlertLevel.None;
        }

        if (spentAmount >= limitAmount.Value)
        {
            return BudgetAlertLevel.Exceeded;
        }

        // Exact 80% threshold check: spent / limit >= 4 / 5  <=>  5 * spent >= 4 * limit
        var (spentUnscaled, spentScale) = GetParts(spentAmount);
        var (limitUnscaled, limitScale) = GetParts(limitAmount.Value);
        var left = spentUnscaled * 5 * BigInteger.Pow(10, limitScale);
        var right = limitUnscaled * 4 * BigInteger.Pow(10, spentScale);
        return left >= right ? BudgetAlertLevel.Near : BudgetAlertLevel.None;
    }
}
