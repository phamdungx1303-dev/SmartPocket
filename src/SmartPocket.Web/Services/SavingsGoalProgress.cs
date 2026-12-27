using System.Numerics;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Services;

public sealed record SavingsGoalProgress(
    ExactDecimal Remaining,
    string PercentageText,
    decimal BarValue,
    bool IsCompleted)
{
    public static SavingsGoalProgress Calculate(decimal targetAmount, ExactDecimal contributed)
    {
        var target = ExactDecimal.FromDecimal(targetAmount);
        if (target.Sign <= 0 || contributed.Sign <= 0)
        {
            return new SavingsGoalProgress(target.Sign > 0 ? target : ExactDecimal.Zero, "0%", 0m, false);
        }

        var completed = contributed >= target;
        var remaining = completed ? ExactDecimal.Zero : target - contributed;

        // Round only the displayed percentage, in hundredths of a percent.
        var numerator = contributed.Unscaled * 10000 * BigInteger.Pow(10, target.Scale);
        var denominator = target.Unscaled * BigInteger.Pow(10, contributed.Scale);
        var hundredths = (numerator + denominator / 2) / denominator;
        var text = new ExactDecimal(hundredths, 2).FormatVnd() + "%";
        if (hundredths.IsZero)
            text = "< 0,01%";
        else if (hundredths == 10000 && contributed < target)
            text = "< 100%";
        else if (hundredths == 10000 && contributed > target)
            text = "> 100%";

        var barValue = completed ? 100m : Math.Min((decimal)hundredths, 9999m) / 100m;
        return new SavingsGoalProgress(remaining, text, barValue, completed);
    }
}
