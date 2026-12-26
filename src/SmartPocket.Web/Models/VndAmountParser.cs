using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace SmartPocket.Web.Models;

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

    public static string FormatExactSum(IEnumerable<decimal> amounts)
    {
        var items = new List<(BigInteger Unscaled, int Scale)>();
        var maxScale = 0;

        foreach (var amount in amounts)
        {
            var bits = decimal.GetBits(amount);
            var unscaled = ((BigInteger)(uint)bits[2] << 64)
                | ((BigInteger)(uint)bits[1] << 32)
                | (uint)bits[0];

            if ((bits[3] & unchecked((int)0x80000000)) != 0)
            {
                unscaled = -unscaled;
            }

            var scale = (bits[3] >> 16) & 0x7F;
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
}
