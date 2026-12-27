using System.Globalization;
using System.Numerics;

namespace SmartPocket.Web.Models;

public readonly record struct ExactDecimal(BigInteger Unscaled, int Scale) : IComparable<ExactDecimal>
{
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly BigInteger MaxDecimalUnscaled = new(decimal.MaxValue);

    public static readonly ExactDecimal Zero = new(BigInteger.Zero, 0);

    public int Sign => Unscaled.Sign;

    public static ExactDecimal FromDecimal(decimal value)
    {
        var bits = decimal.GetBits(value);
        var unscaled = ((BigInteger)(uint)bits[2] << 64)
            | ((BigInteger)(uint)bits[1] << 32)
            | (uint)bits[0];
        if ((bits[3] & unchecked((int)0x80000000)) != 0)
        {
            unscaled = -unscaled;
        }

        return new ExactDecimal(unscaled, (bits[3] >> 16) & 0x7F);
    }

    public static ExactDecimal Sum(IEnumerable<decimal> values)
    {
        var items = new List<ExactDecimal>();
        var maxScale = 0;

        foreach (var value in values)
        {
            var part = FromDecimal(value);
            if (part.Scale > maxScale)
            {
                maxScale = part.Scale;
            }

            items.Add(part);
        }

        if (items.Count == 0)
        {
            return Zero;
        }

        var total = BigInteger.Zero;
        foreach (var item in items)
        {
            total += item.Scale == maxScale
                ? item.Unscaled
                : item.Unscaled * BigInteger.Pow(10, maxScale - item.Scale);
        }

        return new ExactDecimal(total, maxScale);
    }

    public static ExactDecimal Sum(IEnumerable<ExactDecimal> values)
    {
        var total = Zero;
        foreach (var value in values)
        {
            total += value;
        }

        return total;
    }

    public ExactDecimal Abs() => new(BigInteger.Abs(Unscaled), Scale);

    public static ExactDecimal operator +(ExactDecimal left, ExactDecimal right)
    {
        var maxScale = Math.Max(left.Scale, right.Scale);
        var l = left.Scale == maxScale ? left.Unscaled : left.Unscaled * BigInteger.Pow(10, maxScale - left.Scale);
        var r = right.Scale == maxScale ? right.Unscaled : right.Unscaled * BigInteger.Pow(10, maxScale - right.Scale);
        return new ExactDecimal(l + r, maxScale);
    }

    public static ExactDecimal operator -(ExactDecimal left, ExactDecimal right)
    {
        var maxScale = Math.Max(left.Scale, right.Scale);
        var l = left.Scale == maxScale ? left.Unscaled : left.Unscaled * BigInteger.Pow(10, maxScale - left.Scale);
        var r = right.Scale == maxScale ? right.Unscaled : right.Unscaled * BigInteger.Pow(10, maxScale - right.Scale);
        return new ExactDecimal(l - r, maxScale);
    }

    public int CompareTo(ExactDecimal other)
    {
        var maxScale = Math.Max(Scale, other.Scale);
        var l = Scale == maxScale ? Unscaled : Unscaled * BigInteger.Pow(10, maxScale - Scale);
        var r = other.Scale == maxScale ? other.Unscaled : other.Unscaled * BigInteger.Pow(10, maxScale - other.Scale);
        return l.CompareTo(r);
    }

    public static bool operator >(ExactDecimal left, ExactDecimal right) => left.CompareTo(right) > 0;
    public static bool operator >=(ExactDecimal left, ExactDecimal right) => left.CompareTo(right) >= 0;
    public static bool operator <(ExactDecimal left, ExactDecimal right) => left.CompareTo(right) < 0;
    public static bool operator <=(ExactDecimal left, ExactDecimal right) => left.CompareTo(right) <= 0;

    public bool TryToDecimal(out decimal value)
    {
        if (Unscaled.IsZero)
        {
            value = 0m;
            return true;
        }

        var abs = BigInteger.Abs(Unscaled);
        var scale = Scale;
        while (scale > 0 && abs % 10 == 0)
        {
            abs /= 10;
            scale--;
        }

        if (scale > 28 || abs > MaxDecimalUnscaled)
        {
            value = 0m;
            return false;
        }

        var lo = (int)(uint)(abs & 0xFFFFFFFF);
        var mid = (int)(uint)((abs >> 32) & 0xFFFFFFFF);
        var hi = (int)(uint)((abs >> 64) & 0xFFFFFFFF);
        value = new decimal(lo, mid, hi, Unscaled.Sign < 0, (byte)scale);
        return true;
    }

    public string FormatVnd()
    {
        if (Unscaled.IsZero)
        {
            return "0";
        }

        var sign = Unscaled.Sign < 0 ? "-" : string.Empty;
        var absTotal = BigInteger.Abs(Unscaled);

        if (Scale == 0)
        {
            return sign + absTotal.ToString("N0", ViCulture);
        }

        var divisor = BigInteger.Pow(10, Scale);
        var intPart = BigInteger.DivRem(absTotal, divisor, out var fracPart);
        var intFormatted = intPart.ToString("N0", ViCulture);

        if (fracPart.IsZero)
        {
            return sign + intFormatted;
        }

        var fracFormatted = fracPart
            .ToString(CultureInfo.InvariantCulture)
            .PadLeft(Scale, '0')
            .TrimEnd('0');

        return $"{sign}{intFormatted},{fracFormatted}";
    }

    public double ToChartDouble()
    {
        if (Unscaled.IsZero)
        {
            return 0d;
        }

        var sign = Unscaled.Sign < 0 ? "-" : string.Empty;
        var digits = BigInteger.Abs(Unscaled).ToString(CultureInfo.InvariantCulture);
        string invariant;
        if (Scale == 0)
        {
            invariant = sign + digits;
        }
        else if (digits.Length <= Scale)
        {
            invariant = $"{sign}0.{digits.PadLeft(Scale, '0')}";
        }
        else
        {
            var split = digits.Length - Scale;
            invariant = $"{sign}{digits[..split]}.{digits[split..]}";
        }

        if (!double.TryParse(invariant, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            || double.IsNaN(parsed))
        {
            return 0d;
        }

        if (double.IsPositiveInfinity(parsed))
        {
            return double.MaxValue;
        }

        if (double.IsNegativeInfinity(parsed))
        {
            return double.MinValue;
        }

        return parsed;
    }
}
