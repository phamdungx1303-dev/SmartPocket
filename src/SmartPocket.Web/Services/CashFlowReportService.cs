using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Data;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Services;

public sealed record MonthlyCashFlowPointDto(
    int Year,
    int Month,
    ExactDecimal ExactIncome,
    ExactDecimal ExactExpense)
{
    public string MonthKey => $"{Year:D4}-{Month:D2}";
    public string MonthLabel => $"{Month:D2}/{Year:D4}";
    public ExactDecimal ExactNet => ExactIncome - ExactExpense;
    public decimal IncomeAmount => ExactIncome.TryToDecimal(out var d) ? d : decimal.MaxValue;
    public decimal ExpenseAmount => ExactExpense.TryToDecimal(out var d) ? d : decimal.MaxValue;
    public string FormattedIncome => ExactIncome.FormatVnd();
    public string FormattedExpense => ExactExpense.FormatVnd();
    public string FormattedNet => ExactNet.Sign > 0
        ? $"+{ExactNet.FormatVnd()}"
        : ExactNet.Sign < 0
            ? $"−{ExactNet.Abs().FormatVnd()}"
            : "0";
    public double IncomeChartValue => ExactIncome.ToChartDouble();
    public double ExpenseChartValue => ExactExpense.ToChartDouble();
}

public sealed record MonthlyCashFlowReportDto(
    int FromYear,
    int FromMonth,
    int ToYear,
    int ToMonth,
    IReadOnlyList<MonthlyCashFlowPointDto> Months)
{
    public ExactDecimal ExactTotalIncome => ExactDecimal.Sum(Months.Select(m => m.ExactIncome));
    public ExactDecimal ExactTotalExpense => ExactDecimal.Sum(Months.Select(m => m.ExactExpense));
    public ExactDecimal ExactNetBalance => ExactTotalIncome - ExactTotalExpense;
    public bool HasAnyData => ExactTotalIncome.Sign > 0 || ExactTotalExpense.Sign > 0;
    public string FormattedTotalIncome => ExactTotalIncome.FormatVnd();
    public string FormattedTotalExpense => ExactTotalExpense.FormatVnd();
    public string FormattedNetBalance => ExactNetBalance.Sign > 0
        ? $"+{ExactNetBalance.FormatVnd()}"
        : ExactNetBalance.Sign < 0
            ? $"−{ExactNetBalance.Abs().FormatVnd()}"
            : "0";
}

public interface ICashFlowReportService
{
    Task<MonthlyCashFlowReportDto> GetMonthlyComparisonAsync(
        string userId,
        int fromYear,
        int fromMonth,
        int toYear,
        int toMonth,
        CancellationToken cancellationToken = default);
}

public sealed class CashFlowReportService(ApplicationDbContext database) : ICashFlowReportService
{
    public async Task<MonthlyCashFlowReportDto> GetMonthlyComparisonAsync(
        string userId,
        int fromYear,
        int fromMonth,
        int toYear,
        int toMonth,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId)
            || !MonthlyCashFlowViewModel.IsValidPeriod(fromYear, fromMonth)
            || !MonthlyCashFlowViewModel.IsValidPeriod(toYear, toMonth)
            || (fromYear, fromMonth).CompareTo((toYear, toMonth)) > 0
            || MonthlyCashFlowViewModel.CountMonthsInclusive(fromYear, fromMonth, toYear, toMonth)
               > MonthlyCashFlowViewModel.MaxRangeMonths)
        {
            return new MonthlyCashFlowReportDto(fromYear, fromMonth, toYear, toMonth, []);
        }

        var rangeStart = new DateOnly(fromYear, fromMonth, 1);
        var rangeEnd = new DateOnly(toYear, toMonth, DateTime.DaysInMonth(toYear, toMonth));

        // Sum in BigInteger-backed ExactDecimal instead of SQLite decimal SUM to avoid OverflowException.
        var rows = await database.Transactions
            .AsNoTracking()
            .Where(t =>
                t.UserId == userId &&
                t.OccurredOn >= rangeStart &&
                t.OccurredOn <= rangeEnd &&
                (t.Type == TransactionType.Income || t.Type == TransactionType.Expense))
            .Select(t => new { t.OccurredOn.Year, t.OccurredOn.Month, t.Type, t.Amount })
            .ToListAsync(cancellationToken);

        var totalsByMonthType = rows
            .GroupBy(r => (r.Year, r.Month, r.Type))
            .ToDictionary(g => g.Key, g => ExactDecimal.Sum(g.Select(r => r.Amount)));

        var points = new List<MonthlyCashFlowPointDto>(
            MonthlyCashFlowViewModel.CountMonthsInclusive(fromYear, fromMonth, toYear, toMonth));

        var currentYear = fromYear;
        var currentMonth = fromMonth;
        while ((currentYear, currentMonth).CompareTo((toYear, toMonth)) <= 0)
        {
            var income = totalsByMonthType.TryGetValue((currentYear, currentMonth, TransactionType.Income), out var i)
                ? i
                : ExactDecimal.Zero;
            var expense = totalsByMonthType.TryGetValue((currentYear, currentMonth, TransactionType.Expense), out var e)
                ? e
                : ExactDecimal.Zero;

            points.Add(new MonthlyCashFlowPointDto(currentYear, currentMonth, income, expense));

            if (currentMonth == 12)
            {
                currentYear++;
                currentMonth = 1;
            }
            else
            {
                currentMonth++;
            }
        }

        return new MonthlyCashFlowReportDto(fromYear, fromMonth, toYear, toMonth, points);
    }
}
