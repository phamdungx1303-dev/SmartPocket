using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Data;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Services;

public sealed record SavingsGoalItem(int Id, string Name, decimal TargetAmount, DateOnly Deadline, decimal TotalContributed);

public sealed class SavingsGoalService(ApplicationDbContext database)
{
    public async Task<IReadOnlyList<SavingsGoalItem>> ListAsync(string userId, CancellationToken cancellationToken)
    {
        return await database.SavingsGoals.AsNoTracking()
            .Where(goal => goal.UserId == userId)
            .OrderBy(goal => goal.Deadline)
            .ThenByDescending(goal => goal.Id)
            // US12 creates goals with no deposits. US13 will derive this total from owned deposits.
            .Select(goal => new SavingsGoalItem(goal.Id, goal.Name, goal.TargetAmount, goal.Deadline, 0m))
            .ToListAsync(cancellationToken);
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
}
