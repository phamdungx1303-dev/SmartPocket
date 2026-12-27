using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Data;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Services;

public sealed record BudgetItemDto(
    int Id,
    int CategoryId,
    string CategoryName,
    string CategoryIcon,
    string CategoryColor,
    DateOnly MonthStart,
    decimal LimitAmount);

public sealed record BudgetProgressItemDto(
    int CategoryId,
    string CategoryName,
    string CategoryIcon,
    string CategoryColor,
    decimal? LimitAmount,
    decimal SpentAmount)
{
    public ExactDecimal ExactSpent { get; init; } = ExactDecimal.FromDecimal(SpentAmount);
    public bool HasBudget => LimitAmount > 0m;
    public ExactDecimal? ExactRemaining => HasBudget ? ExactDecimal.FromDecimal(LimitAmount!.Value) - ExactSpent : null;
    public decimal? RemainingAmount => HasBudget && ExactRemaining!.Value.TryToDecimal(out var remaining) ? remaining : null;
    public decimal? UtilizationPercent => HasBudget ? VndAmountParser.TryComputeUtilizationPercent(ExactSpent, LimitAmount!.Value) : null;
    public bool IsExceeded => HasBudget && ExactSpent > ExactDecimal.FromDecimal(LimitAmount!.Value);
    public BudgetAlertLevel AlertLevel => VndAmountParser.EvaluateBudgetAlert(LimitAmount, ExactSpent);
    public string FormattedSpent => ExactSpent.FormatVnd();
    public string FormattedRemainingAbs => HasBudget ? ExactRemaining!.Value.Abs().FormatVnd() : "0";
    public string FormattedPercent => HasBudget
        ? VndAmountParser.FormatUtilizationPercent(UtilizationPercent, ExactSpent, LimitAmount!.Value, AlertLevel)
        : string.Empty;
}

public sealed record BudgetAlertItemDto(
    int CategoryId,
    string CategoryName,
    int Year,
    int Month,
    decimal LimitAmount,
    decimal SpentAmount,
    decimal? UtilizationPercent,
    BudgetAlertLevel Level)
{
    public ExactDecimal ExactSpent { get; init; } = ExactDecimal.FromDecimal(SpentAmount);
    public bool IsOverLimit => ExactSpent > ExactDecimal.FromDecimal(LimitAmount);
    public ExactDecimal ExactOverAmount => IsOverLimit ? ExactSpent - ExactDecimal.FromDecimal(LimitAmount) : ExactDecimal.Zero;
    public decimal OverAmount => ExactOverAmount.TryToDecimal(out var over) ? over : decimal.MaxValue;
    public decimal RemainingAmount => (ExactDecimal.FromDecimal(LimitAmount) - ExactSpent).TryToDecimal(out var remaining)
        ? remaining
        : decimal.MinValue;
    public string FormattedSpent => ExactSpent.FormatVnd();
    public string FormattedOverAmount => ExactOverAmount.FormatVnd();
    public string FormattedPercent => VndAmountParser.FormatUtilizationPercent(UtilizationPercent, ExactSpent, LimitAmount, Level);
}

public sealed record UpsertBudgetInput(
    int CategoryId,
    int Year,
    int Month,
    decimal LimitAmount);

public sealed record BudgetUpsertResult(
    bool Succeeded,
    Budget? Budget,
    bool IsUpdated,
    string? Field,
    string? ErrorMessage)
{
    public static BudgetUpsertResult Created(Budget budget) =>
        new(true, budget, false, null, null);

    public static BudgetUpsertResult Updated(Budget budget) =>
        new(true, budget, true, null, null);

    public static BudgetUpsertResult Failure(string field, string message) =>
        new(false, null, false, field, message);
}

public interface IBudgetService
{
    Task<IReadOnlyList<BudgetItemDto>> GetMonthlyBudgetsAsync(
        string userId,
        int year,
        int month,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BudgetProgressItemDto>> GetMonthlyProgressAsync(
        string userId,
        int year,
        int month,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BudgetAlertItemDto>> GetMonthlyAlertsAsync(
        string userId,
        int year,
        int month,
        CancellationToken cancellationToken = default);

    Task<BudgetAlertItemDto?> GetCategoryAlertAsync(
        string userId,
        int categoryId,
        int year,
        int month,
        CancellationToken cancellationToken = default);

    Task<BudgetUpsertResult> UpsertAsync(
        string userId,
        UpsertBudgetInput input,
        CancellationToken cancellationToken = default);
}

public sealed class BudgetService(
    ApplicationDbContext database,
    ICategoryService categories) : IBudgetService
{
    public async Task<IReadOnlyList<BudgetItemDto>> GetMonthlyBudgetsAsync(
        string userId,
        int year,
        int month,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || year is < 1 or > 9999 || month is < 1 or > 12)
        {
            return [];
        }

        var monthStart = new DateOnly(year, month, 1);

        return await database.Budgets
            .AsNoTracking()
            .Where(b => b.UserId == userId && b.MonthStart == monthStart)
            .OrderBy(b => b.Category.Name)
            .ThenBy(b => b.Id)
            .Select(b => new BudgetItemDto(
                b.Id,
                b.CategoryId,
                b.Category.Name,
                b.Category.Icon,
                b.Category.Color,
                b.MonthStart,
                b.LimitAmount))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BudgetProgressItemDto>> GetMonthlyProgressAsync(
        string userId,
        int year,
        int month,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || year is < 1 or > 9999 || month is < 1 or > 12)
            return [];

        var start = new DateOnly(year, month, 1);
        var end = new DateOnly(year, month, DateTime.DaysInMonth(year, month));

        var expenseCategories = await database.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId && c.Type == TransactionType.Expense)
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Select(c => new { c.Id, c.Name, c.Icon, c.Color })
            .ToListAsync(cancellationToken);

        var limitsByCategory = await database.Budgets
            .AsNoTracking()
            .Where(b => b.UserId == userId && b.CategoryType == TransactionType.Expense && b.MonthStart == start)
            .ToDictionaryAsync(b => b.CategoryId, b => b.LimitAmount, cancellationToken);

        // Sum in BigInteger-backed ExactDecimal instead of SQLite decimal SUM to avoid OverflowException.
        var expenseRows = await database.Transactions
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.Type == TransactionType.Expense &&
                        t.OccurredOn >= start && t.OccurredOn <= end)
            .Select(t => new { t.CategoryId, t.Amount })
            .ToListAsync(cancellationToken);

        var spentByCategory = expenseRows
            .GroupBy(t => t.CategoryId)
            .ToDictionary(group => group.Key, group => ExactDecimal.Sum(group.Select(t => t.Amount)));

        return expenseCategories
            .Select(category =>
            {
                decimal? limit = limitsByCategory.TryGetValue(category.Id, out var l) ? l : null;
                var exactSpent = spentByCategory.TryGetValue(category.Id, out var s) ? s : ExactDecimal.Zero;
                var spentDecimal = exactSpent.TryToDecimal(out var d) ? d : decimal.MaxValue;

                return new BudgetProgressItemDto(
                    category.Id,
                    category.Name,
                    category.Icon,
                    category.Color,
                    limit,
                    spentDecimal)
                {
                    ExactSpent = exactSpent
                };
            })
            .ToList();
    }

    public async Task<IReadOnlyList<BudgetAlertItemDto>> GetMonthlyAlertsAsync(
        string userId,
        int year,
        int month,
        CancellationToken cancellationToken = default)
    {
        var progress = await GetMonthlyProgressAsync(userId, year, month, cancellationToken);

        return progress
            .Where(item => item.HasBudget && item.AlertLevel != BudgetAlertLevel.None)
            .OrderByDescending(item => item.AlertLevel)
            .ThenBy(item => item.CategoryName)
            .ThenBy(item => item.CategoryId)
            .Select(item => new BudgetAlertItemDto(
                item.CategoryId,
                item.CategoryName,
                year,
                month,
                item.LimitAmount!.Value,
                item.SpentAmount,
                item.UtilizationPercent,
                item.AlertLevel)
            {
                ExactSpent = item.ExactSpent
            })
            .ToList();
    }

    public async Task<BudgetAlertItemDto?> GetCategoryAlertAsync(
        string userId,
        int categoryId,
        int year,
        int month,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || categoryId <= 0 || year is < 1 or > 9999 || month is < 1 or > 12)
        {
            return null;
        }

        var start = new DateOnly(year, month, 1);
        var budget = await database.Budgets
            .AsNoTracking()
            .Where(b =>
                b.UserId == userId &&
                b.CategoryId == categoryId &&
                b.CategoryType == TransactionType.Expense &&
                b.MonthStart == start)
            .Select(b => new
            {
                b.CategoryId,
                CategoryName = b.Category.Name,
                b.LimitAmount
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (budget is null || budget.LimitAmount <= 0m)
        {
            return null;
        }

        var end = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        var expenseAmounts = await database.Transactions
            .AsNoTracking()
            .Where(t =>
                t.UserId == userId &&
                t.Type == TransactionType.Expense &&
                t.CategoryId == categoryId &&
                t.OccurredOn >= start &&
                t.OccurredOn <= end)
            .Select(t => t.Amount)
            .ToListAsync(cancellationToken);

        var exactSpent = ExactDecimal.Sum(expenseAmounts);
        var level = VndAmountParser.EvaluateBudgetAlert(budget.LimitAmount, exactSpent);
        if (level == BudgetAlertLevel.None)
        {
            return null;
        }

        var spentDecimal = exactSpent.TryToDecimal(out var d) ? d : decimal.MaxValue;
        var utilizationPercent = VndAmountParser.TryComputeUtilizationPercent(exactSpent, budget.LimitAmount);

        return new BudgetAlertItemDto(
            budget.CategoryId,
            budget.CategoryName,
            year,
            month,
            budget.LimitAmount,
            spentDecimal,
            utilizationPercent,
            level)
        {
            ExactSpent = exactSpent
        };
    }

    public async Task<BudgetUpsertResult> UpsertAsync(
        string userId,
        UpsertBudgetInput input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return BudgetUpsertResult.Failure("CategoryId", "Danh mục chi không hợp lệ.");
        }

        if (input.Year is < 1 or > 9999)
        {
            return BudgetUpsertResult.Failure("Year", "Năm phải từ 1 đến 9999.");
        }

        if (input.Month is < 1 or > 12)
        {
            return BudgetUpsertResult.Failure("Month", "Tháng phải từ 1 đến 12.");
        }

        if (input.LimitAmount <= 0m)
        {
            return BudgetUpsertResult.Failure("LimitAmount", "Hạn mức phải lớn hơn 0 VND. Ví dụ 1.000.000.");
        }

        var category = await categories.GetOwnedCategoryAsync(
            userId, input.CategoryId, TransactionType.Expense, cancellationToken);
        if (category is null)
        {
            return BudgetUpsertResult.Failure("CategoryId", "Danh mục chi không hợp lệ.");
        }

        var monthStart = new DateOnly(input.Year, input.Month, 1);
        var existing = await database.Budgets
            .SingleOrDefaultAsync(
                b => b.UserId == userId && b.CategoryId == category.Id && b.MonthStart == monthStart,
                cancellationToken);

        if (existing is not null)
        {
            existing.LimitAmount = input.LimitAmount;
            existing.CategoryType = TransactionType.Expense;
            await database.SaveChangesAsync(cancellationToken);
            return BudgetUpsertResult.Updated(existing);
        }

        var budget = new Budget
        {
            UserId = userId,
            CategoryId = category.Id,
            CategoryType = TransactionType.Expense,
            MonthStart = monthStart,
            LimitAmount = input.LimitAmount
        };

        database.Budgets.Add(budget);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return BudgetUpsertResult.Created(budget);
        }
        catch (DbUpdateException)
        {
            database.Entry(budget).State = EntityState.Detached;

            var concurrent = await database.Budgets
                .SingleOrDefaultAsync(
                    b => b.UserId == userId && b.CategoryId == category.Id && b.MonthStart == monthStart,
                    cancellationToken);

            if (concurrent is not null)
            {
                concurrent.LimitAmount = input.LimitAmount;
                concurrent.CategoryType = TransactionType.Expense;
                await database.SaveChangesAsync(cancellationToken);
                return BudgetUpsertResult.Updated(concurrent);
            }

            return BudgetUpsertResult.Failure(string.Empty, "Không thể lưu hạn mức lúc này. Vui lòng thử lại.");
        }
    }
}
