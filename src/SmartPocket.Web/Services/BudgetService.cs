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
    public bool HasBudget => LimitAmount > 0;
    public decimal? RemainingAmount => HasBudget ? LimitAmount - SpentAmount : null;
    public decimal? UtilizationPercent
    {
        get
        {
            if (!HasBudget)
                return null;

            try
            {
                return SpentAmount / LimitAmount * 100m;
            }
            catch (OverflowException)
            {
                // The percentage can exceed decimal even when both amounts fit.
                return null;
            }
        }
    }
    public bool IsExceeded => HasBudget && SpentAmount > LimitAmount;
    public BudgetAlertLevel AlertLevel => VndAmountParser.EvaluateBudgetAlert(LimitAmount, SpentAmount);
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
    public bool IsOverLimit => SpentAmount > LimitAmount;
    public decimal OverAmount => IsOverLimit ? SpentAmount - LimitAmount : 0m;
    public decimal RemainingAmount => LimitAmount - SpentAmount;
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
        var spending = database.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.Type == TransactionType.Expense &&
                        t.OccurredOn >= start && t.OccurredOn <= end)
            .GroupBy(t => t.CategoryId)
            .Select(group => new { CategoryId = group.Key, Spent = group.Sum(t => t.Amount) });
        var limits = database.Budgets.AsNoTracking()
            .Where(b => b.UserId == userId && b.MonthStart == start);

        var progress =
            from category in database.Categories.AsNoTracking()
            where category.UserId == userId && category.Type == TransactionType.Expense
            join budget in limits on category.Id equals budget.CategoryId into monthlyLimits
            from budget in monthlyLimits.DefaultIfEmpty()
            join total in spending on category.Id equals total.CategoryId into monthlySpending
            from total in monthlySpending.DefaultIfEmpty()
            orderby category.Name, category.Id
            select new BudgetProgressItemDto(
                category.Id, category.Name, category.Icon, category.Color,
                (decimal?)budget.LimitAmount, (decimal?)total.Spent ?? 0m);

        return await progress.ToListAsync(cancellationToken);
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
                item.AlertLevel))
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
        var spent = await database.Transactions
            .AsNoTracking()
            .Where(t =>
                t.UserId == userId &&
                t.Type == TransactionType.Expense &&
                t.CategoryId == categoryId &&
                t.OccurredOn >= start &&
                t.OccurredOn <= end)
            .SumAsync(t => t.Amount, cancellationToken);

        var level = VndAmountParser.EvaluateBudgetAlert(budget.LimitAmount, spent);
        if (level == BudgetAlertLevel.None)
        {
            return null;
        }

        decimal? utilizationPercent;
        try
        {
            utilizationPercent = spent / budget.LimitAmount * 100m;
        }
        catch (OverflowException)
        {
            utilizationPercent = null;
        }

        return new BudgetAlertItemDto(
            budget.CategoryId,
            budget.CategoryName,
            year,
            month,
            budget.LimitAmount,
            spent,
            utilizationPercent,
            level);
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
