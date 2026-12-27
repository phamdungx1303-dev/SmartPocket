using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Data;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Services;

public sealed record CreateTransactionInput(
    decimal Amount,
    DateOnly OccurredOn,
    int CategoryId,
    string? Note);

public sealed record TransactionCreateResult(
    bool Succeeded,
    Transaction? Transaction,
    string? CategoryError)
{
    public static TransactionCreateResult Success(Transaction transaction) =>
        new(true, transaction, null);

    public static TransactionCreateResult InvalidCategory(string message) =>
        new(false, null, message);
}

public sealed record TransactionHistoryItem(
    int Id,
    DateOnly OccurredOn,
    TransactionType Type,
    string CategoryName,
    decimal Amount,
    string? Note);

public sealed record MonthlyTotalsDto(
    int Year,
    int Month,
    decimal TotalIncome,
    decimal TotalExpense);

public sealed record CategoryExpense(string Name, ExactDecimal Amount);

public sealed record MonthlyExpenses(ExactDecimal Total, IReadOnlyList<CategoryExpense> Categories);

public interface ITransactionService
{
    Task<TransactionCreateResult> CreateAsync(
        string userId,
        TransactionType type,
        CreateTransactionInput input,
        CancellationToken cancellationToken = default);

    Task<Transaction?> GetOwnedTransactionAsync(
        string userId,
        int id,
        TransactionType? type = null,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(
        string userId, int id, CreateTransactionInput input, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(string userId, int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TransactionHistoryItem>> GetHistoryAsync(
        string userId,
        DateOnly? fromDate,
        DateOnly? toDate,
        int? categoryId,
        CancellationToken cancellationToken = default);

    Task<MonthlyExpenses> GetMonthlyExpensesAsync(
        string userId,
        int year,
        int month,
        CancellationToken cancellationToken = default);

    Task<MonthlyTotalsDto> GetMonthlyTotalsAsync(
        string userId,
        int year,
        int month,
        CancellationToken cancellationToken = default);
}

public sealed class TransactionService(
    ApplicationDbContext database,
    ICategoryService categories) : ITransactionService
{
    public async Task<TransactionCreateResult> CreateAsync(
        string userId,
        TransactionType type,
        CreateTransactionInput input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || !Enum.IsDefined(type))
        {
            return TransactionCreateResult.InvalidCategory("Danh mục không hợp lệ.");
        }

        var category = await categories.GetOwnedCategoryAsync(
            userId, input.CategoryId, type, cancellationToken);
        if (category is null)
        {
            var errorMessage = type == TransactionType.Expense
                ? "Danh mục chi không hợp lệ."
                : "Danh mục thu không hợp lệ.";
            return TransactionCreateResult.InvalidCategory(errorMessage);
        }

        var normalizedNote = string.IsNullOrWhiteSpace(input.Note)
            ? null
            : input.Note.Trim();

        var transaction = new Transaction
        {
            UserId = userId,
            Type = type,
            CategoryId = category.Id,
            Amount = input.Amount,
            OccurredOn = input.OccurredOn,
            Note = normalizedNote
        };

        database.Transactions.Add(transaction);
        await database.SaveChangesAsync(cancellationToken);

        return TransactionCreateResult.Success(transaction);
    }

    public Task<Transaction?> GetOwnedTransactionAsync(
        string userId,
        int id,
        TransactionType? type = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || id <= 0)
        {
            return Task.FromResult<Transaction?>(null);
        }

        var query = database.Transactions.AsNoTracking().Where(t => t.Id == id && t.UserId == userId);
        if (type.HasValue)
            query = query.Where(t => t.Type == type.Value);

        return query.Include(t => t.Category).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> UpdateAsync(
        string userId, int id, CreateTransactionInput input, CancellationToken cancellationToken = default)
    {
        var entry = await database.Transactions.SingleOrDefaultAsync(
            t => t.Id == id && t.UserId == userId, cancellationToken);
        if (entry is null || input.Amount <= 0)
            return false;

        var category = await categories.GetOwnedCategoryAsync(
            userId, input.CategoryId, entry.Type, cancellationToken);
        if (category is null)
            return false;

        entry.CategoryId = category.Id;
        entry.Amount = input.Amount;
        entry.OccurredOn = input.OccurredOn;
        entry.Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(string userId, int id, CancellationToken cancellationToken = default)
    {
        var deleted = await database.Transactions
            .Where(t => t.Id == id && t.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
        return deleted == 1;
    }

    public async Task<IReadOnlyList<TransactionHistoryItem>> GetHistoryAsync(
        string userId,
        DateOnly? fromDate,
        DateOnly? toDate,
        int? categoryId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return [];

        var query = database.Transactions.AsNoTracking().Where(t => t.UserId == userId);
        if (fromDate.HasValue)
            query = query.Where(t => t.OccurredOn >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(t => t.OccurredOn <= toDate.Value);
        if (categoryId.HasValue)
            query = query.Where(t => t.CategoryId == categoryId.Value);

        return await query
            .OrderByDescending(t => t.OccurredOn)
            .ThenByDescending(t => t.Id)
            .Select(t => new TransactionHistoryItem(t.Id, t.OccurredOn, t.Type, t.Category.Name, t.Amount, t.Note))
            .ToListAsync(cancellationToken);
    }

    public async Task<MonthlyExpenses> GetMonthlyExpensesAsync(
        string userId, int year, int month, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return new MonthlyExpenses(ExactDecimal.Zero, []);

        var expenses = await GetMonthTransactions(userId, year, month)
            .Where(t => t.Type == TransactionType.Expense)
            .Select(t => new { t.CategoryId, t.Category.Name, t.Amount })
            .ToListAsync(cancellationToken);

        // SQLite decimal sums can overflow even when every individual amount is valid.
        var categories = expenses
            .GroupBy(t => new { t.CategoryId, t.Name })
            .Select(group => new CategoryExpense(group.Key.Name, ExactDecimal.Sum(group.Select(t => t.Amount))))
            .OrderByDescending(category => category.Amount)
            .ThenBy(category => category.Name)
            .ToList();

        return new MonthlyExpenses(ExactDecimal.Sum(expenses.Select(t => t.Amount)), categories);
    }

    public async Task<MonthlyTotalsDto> GetMonthlyTotalsAsync(
        string userId,
        int year,
        int month,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new MonthlyTotalsDto(year, month, 0m, 0m);
        }

        var monthTransactions = GetMonthTransactions(userId, year, month);

        var totalIncome = await monthTransactions
            .Where(t => t.Type == TransactionType.Income)
            .SumAsync(t => t.Amount, cancellationToken);

        var totalExpense = await monthTransactions
            .Where(t => t.Type == TransactionType.Expense)
            .SumAsync(t => t.Amount, cancellationToken);

        return new MonthlyTotalsDto(year, month, totalIncome, totalExpense);
    }

    private IQueryable<Transaction> GetMonthTransactions(string userId, int year, int month)
    {
        var start = new DateOnly(year, month, 1);
        var end = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        return database.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.OccurredOn >= start && t.OccurredOn <= end);
    }
}
