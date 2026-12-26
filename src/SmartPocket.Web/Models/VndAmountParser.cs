using System.Globalization;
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
}
