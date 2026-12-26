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
        TransactionType type,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TransactionHistoryItem>> GetHistoryAsync(
        string userId,
        DateOnly? fromDate,
        DateOnly? toDate,
        int? categoryId,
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
        TransactionType type,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || id <= 0 || !Enum.IsDefined(type))
        {
            return Task.FromResult<Transaction?>(null);
        }

        return database.Transactions
            .AsNoTracking()
            .Include(t => t.Category)
            .SingleOrDefaultAsync(
                t => t.Id == id && t.UserId == userId && t.Type == type,
                cancellationToken);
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
            .Select(t => new TransactionHistoryItem(t.OccurredOn, t.Type, t.Category.Name, t.Amount, t.Note))
            .ToListAsync(cancellationToken);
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

        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = new DateOnly(year, month, DateTime.DaysInMonth(year, month));

        var monthTransactions = database.Transactions
            .AsNoTracking()
            .Where(t =>
                t.UserId == userId &&
                t.OccurredOn >= monthStart &&
                t.OccurredOn <= monthEnd);

        var totalIncome = await monthTransactions
            .Where(t => t.Type == TransactionType.Income)
            .SumAsync(t => t.Amount, cancellationToken);

        var totalExpense = await monthTransactions
            .Where(t => t.Type == TransactionType.Expense)
            .SumAsync(t => t.Amount, cancellationToken);

        return new MonthlyTotalsDto(year, month, totalIncome, totalExpense);
    }
}
