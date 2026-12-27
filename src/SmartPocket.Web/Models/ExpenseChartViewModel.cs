using System.Globalization;
using System.Numerics;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Models;

public sealed record ExpenseChartSlice(string Name, string Amount, string Weight, string Share, string Color);

public sealed class ExpenseChartViewModel(int year, int month, bool invalidPeriod, MonthlyExpenses expenses)
{
    private static readonly string[] Colors =
    [
        "#0B6B55", "#E59B31", "#4269AC", "#C65A55", "#7A5BAA", "#23939B", "#B7733D", "#64748B"
    ];

    public int Year { get; } = year;
    public int Month { get; } = month;
    public bool InvalidPeriod { get; } = invalidPeriod;
    public string Total { get; } = expenses.Total.FormatVnd();
    public IReadOnlyList<ExpenseChartSlice> Slices { get; } = expenses.Categories
        .Select((category, index) => CreateSlice(category, expenses.Total, index))
        .ToList();

    private static ExpenseChartSlice CreateSlice(CategoryExpense category, ExactDecimal total, int index)
    {
        // A common scale preserves the proportions without passing formatted currency to Chart.js.
        var weight = category.Amount.Unscaled * BigInteger.Pow(10, total.Scale - category.Amount.Scale);
        var hundredths = (weight * 10000 + total.Unscaled / 2) / total.Unscaled;
        var share = ((decimal)hundredths / 100).ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) + "%";
        if (hundredths == 0)
            share = "< 0,01%";
        else if (hundredths == 10000 && weight < total.Unscaled)
            share = "> 99,99%";

        return new ExpenseChartSlice(category.Name, category.Amount.FormatVnd(),
            weight.ToString(CultureInfo.InvariantCulture), share, Colors[index % Colors.Length]);
    }
}
