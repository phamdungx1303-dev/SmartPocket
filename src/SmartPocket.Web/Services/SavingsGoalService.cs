using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Data;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Services;

public sealed record SavingsGoalItem(
    int Id,
    string Name,
    decimal TargetAmount,
    DateOnly Deadline,
    decimal TotalContributed)
{
    public ExactDecimal ExactTotalContributed { get; init; } = ExactDecimal.FromDecimal(TotalContributed);
    public SavingsGoalProgress Progress => SavingsGoalProgress.Calculate(TargetAmount, ExactTotalContributed);
    public string FormattedTargetAmount => ExactDecimal.FromDecimal(TargetAmount).FormatVnd();
    public string FormattedTotalContributed => ExactTotalContributed.FormatVnd();
}

public enum SavingsDepositStatus
{
    Succeeded = 0,
    DuplicateRequest = 1,
    InvalidInput = 2,
    GoalNotFound = 3,
    InsufficientBalance = 4
}

public sealed record SavingsDepositResult(
    SavingsDepositStatus Status,
    string? ErrorMessage,
    ExactDecimal AvailableBalance)
{
    public bool Succeeded => Status == SavingsDepositStatus.Succeeded;
    public bool IsDuplicate => Status == SavingsDepositStatus.DuplicateRequest;
}

public sealed class SavingsGoalService(ApplicationDbContext database)
{
    public async Task<IReadOnlyList<SavingsGoalItem>> ListAsync(string userId, CancellationToken cancellationToken)
    {
        var goals = await database.SavingsGoals.AsNoTracking()
            .Where(goal => goal.UserId == userId)
            .OrderBy(goal => goal.Deadline)
            .ThenByDescending(goal => goal.Id)
            .ToListAsync(cancellationToken);

        if (goals.Count == 0)
        {
            return [];
        }

        // Sum in BigInteger-backed ExactDecimal instead of SQLite decimal SUM to avoid OverflowException.
        var depositRows = await database.SavingsDeposits.AsNoTracking()
            .Where(deposit => deposit.UserId == userId)
            .Select(deposit => new { deposit.SavingsGoalId, deposit.Amount })
            .ToListAsync(cancellationToken);

        var totalsByGoal = depositRows
            .GroupBy(deposit => deposit.SavingsGoalId)
            .ToDictionary(group => group.Key, group => ExactDecimal.Sum(group.Select(deposit => deposit.Amount)));

        return goals
            .Select(goal =>
            {
                var exactTotal = totalsByGoal.TryGetValue(goal.Id, out var total) ? total : ExactDecimal.Zero;
                var totalDecimal = exactTotal.TryToDecimal(out var dec) ? dec : decimal.MaxValue;
                return new SavingsGoalItem(goal.Id, goal.Name, goal.TargetAmount, goal.Deadline, totalDecimal)
                {
                    ExactTotalContributed = exactTotal
                };
            })
            .ToList();
    }

    public async Task<ExactDecimal> GetAvailableBalanceAsync(string userId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return ExactDecimal.Zero;
        }

        // Available = Total Income - Total Expense (through today, server local date) - Total Savings Deposits (opening balance 0 VND).
        var today = DateOnly.FromDateTime(DateTime.Today);
        var transactionRows = await database.Transactions.AsNoTracking()
            .Where(tx => tx.UserId == userId && tx.OccurredOn <= today)
            .Select(tx => new { tx.Type, tx.Amount })
            .ToListAsync(cancellationToken);

        var totalIncome = ExactDecimal.Sum(
            transactionRows.Where(tx => tx.Type == TransactionType.Income).Select(tx => tx.Amount));
        var totalExpense = ExactDecimal.Sum(
            transactionRows.Where(tx => tx.Type == TransactionType.Expense).Select(tx => tx.Amount));

        var depositAmounts = await database.SavingsDeposits.AsNoTracking()
            .Where(deposit => deposit.UserId == userId)
            .Select(deposit => deposit.Amount)
            .ToListAsync(cancellationToken);

        var totalDeposited = ExactDecimal.Sum(depositAmounts);

        return totalIncome - totalExpense - totalDeposited;
    }

    public async Task CreateAsync(
        string userId, string name, decimal targetAmount, DateOnly deadline, CancellationToken cancellationToken)
    {
        database.SavingsGoals.Add(new SavingsGoal
        {
            UserId = userId,
            Name = name.Trim(),
            TargetAmount = targetAmount,
            Deadline = deadline
        });
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<SavingsDepositResult> DepositAsync(
        string userId,
        int savingsGoalId,
        decimal amount,
        string requestKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId) || savingsGoalId <= 0)
        {
            return new SavingsDepositResult(
                SavingsDepositStatus.GoalNotFound,
                "Không tìm thấy mục tiêu tiết kiệm hợp lệ.",
                ExactDecimal.Zero);
        }

        if (amount <= 0m)
        {
            var currentAvailable = await GetAvailableBalanceAsync(userId, cancellationToken);
            return new SavingsDepositResult(
                SavingsDepositStatus.InvalidInput,
                "Số tiền góp phải lớn hơn 0 VND. Ví dụ 400.000.",
                currentAvailable);
        }

        var normalizedKey = requestKey?.Trim() ?? string.Empty;
        if (normalizedKey.Length is 0 or > 64)
        {
            var currentAvailable = await GetAvailableBalanceAsync(userId, cancellationToken);
            return new SavingsDepositResult(
                SavingsDepositStatus.InvalidInput,
                "Mã yêu cầu góp tiền không hợp lệ. Vui lòng tải lại trang và thử lại.",
                currentAvailable);
        }

        var connection = database.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await database.Database.OpenConnectionAsync(cancellationToken);
        }

        SavingsDeposit? newDeposit = null;
        var conflicted = false;
        try
        {
            // Use BEGIN IMMEDIATE on SQLite so concurrent deposits serialize on the write lock without deadlocking.
            await using var rawTransaction = connection is SqliteConnection sqliteConnection
                ? sqliteConnection.BeginTransaction(IsolationLevel.Serializable, deferred: false)
                : await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            await using var transaction = await database.Database.UseTransactionAsync(rawTransaction, cancellationToken);

            var duplicateExists = await database.SavingsDeposits.AsNoTracking()
                .AnyAsync(deposit => deposit.UserId == userId && deposit.RequestKey == normalizedKey, cancellationToken);
            if (duplicateExists)
            {
                var availableAfterDuplicate = await GetAvailableBalanceAsync(userId, cancellationToken);
                await transaction!.RollbackAsync(cancellationToken);
                return new SavingsDepositResult(
                    SavingsDepositStatus.DuplicateRequest,
                    "Yêu cầu góp tiền này đã được ghi nhận trước đó, không ghi trùng.",
                    availableAfterDuplicate);
            }

            var goalExists = await database.SavingsGoals.AsNoTracking()
                .AnyAsync(goal => goal.Id == savingsGoalId && goal.UserId == userId, cancellationToken);
            if (!goalExists)
            {
                var availableForMissingGoal = await GetAvailableBalanceAsync(userId, cancellationToken);
                await transaction!.RollbackAsync(cancellationToken);
                return new SavingsDepositResult(
                    SavingsDepositStatus.GoalNotFound,
                    "Không tìm thấy mục tiêu tiết kiệm hợp lệ.",
                    availableForMissingGoal);
            }

            var available = await GetAvailableBalanceAsync(userId, cancellationToken);
            var depositAmount = ExactDecimal.FromDecimal(amount);
            if (depositAmount > available)
            {
                await transaction!.RollbackAsync(cancellationToken);
                return new SavingsDepositResult(
                    SavingsDepositStatus.InsufficientBalance,
                    $"Số dư khả dụng không đủ. Hiện còn {available.FormatVnd()} ₫.",
                    available);
            }

            newDeposit = new SavingsDeposit
            {
                UserId = userId,
                SavingsGoalId = savingsGoalId,
                Amount = amount,
                CreatedAt = DateTime.UtcNow,
                RequestKey = normalizedKey
            };

            database.SavingsDeposits.Add(newDeposit);
            await database.SaveChangesAsync(cancellationToken);
            await transaction!.CommitAsync(cancellationToken);

            return new SavingsDepositResult(
                SavingsDepositStatus.Succeeded,
                null,
                available - depositAmount);
        }
        catch (DbUpdateException)
        {
            if (newDeposit is not null)
            {
                database.Entry(newDeposit).State = EntityState.Detached;
            }

            conflicted = true;
        }
        finally
        {
            if (openedHere)
            {
                await database.Database.CloseConnectionAsync();
            }
        }

        if (conflicted && await database.SavingsDeposits.AsNoTracking()
                .AnyAsync(deposit => deposit.UserId == userId && deposit.RequestKey == normalizedKey, cancellationToken))
        {
            var availableAfterConflict = await GetAvailableBalanceAsync(userId, cancellationToken);
            return new SavingsDepositResult(
                SavingsDepositStatus.DuplicateRequest,
                "Yêu cầu góp tiền này đã được ghi nhận trước đó, không ghi trùng.",
                availableAfterConflict);
        }

        throw new InvalidOperationException("Không thể ghi nhận khoản góp tiết kiệm do lỗi xung đột dữ liệu.");
    }
}
