using System.Net;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Tests;

public class SavingsGoalProgressTests : AuthenticatedWebTests
{
    private const string ListPath = "/SavingsGoals";

    [Theory]
    [InlineData(0, "0%", 0, 1000000, false)]
    [InlineData(500000, "50%", 50, 500000, false)]
    [InlineData(1000000, "100%", 100, 0, true)]
    [InlineData(1200000, "120%", 100, 0, true)]
    public void Progress_ReportsActualPercentageAndCapsOnlyTheBar(
        int contributed, string percentage, int barValue, int remaining, bool completed)
    {
        var progress = SavingsGoalProgress.Calculate(1000000m, ExactDecimal.FromDecimal(contributed));
        Assert.Equal(percentage, progress.PercentageText);
        Assert.Equal(barValue, progress.BarValue);
        Assert.Equal(ExactDecimal.FromDecimal(remaining), progress.Remaining);
        Assert.Equal(completed, progress.IsCompleted);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Progress_NonPositiveTargetNeverDividesOrCompletes(int target)
    {
        var progress = SavingsGoalProgress.Calculate(target, ExactDecimal.FromDecimal(500m));
        Assert.Equal("0%", progress.PercentageText);
        Assert.Equal(0m, progress.BarValue);
        Assert.Equal(ExactDecimal.Zero, progress.Remaining);
        Assert.False(progress.IsCompleted);
    }

    [Fact]
    public void Progress_FractionalAmountsPreserveRemainingAndCompletionBoundary()
    {
        var partial = SavingsGoalProgress.Calculate(3m, ExactDecimal.FromDecimal(1m));
        Assert.Equal("33,33%", partial.PercentageText);
        Assert.Equal(33.33m, partial.BarValue);

        var below = SavingsGoalProgress.Calculate(1000000m, ExactDecimal.FromDecimal(999999.99m));
        Assert.Equal("< 100%", below.PercentageText);
        Assert.True(below.BarValue < 100m);
        Assert.Equal("0,01", below.Remaining.FormatVnd());
        Assert.False(below.IsCompleted);

        var above = SavingsGoalProgress.Calculate(1000000m, ExactDecimal.FromDecimal(1000000.01m));
        Assert.Equal("> 100%", above.PercentageText);
        Assert.True(above.IsCompleted);
        Assert.Equal(100m, above.BarValue);
    }

    [Fact]
    public void Progress_UsesExactTotalBeyondDecimalRange()
    {
        var total = new ExactDecimal(new BigInteger(decimal.MaxValue) + 1, 0);
        var goal = new SavingsGoalItem(1, "Laptop", 1m, new DateOnly(2027, 12, 31), decimal.MaxValue)
        {
            ExactTotalContributed = total
        };
        Assert.Equal("7.922.816.251.426.433.759.354.395.033.600%", goal.Progress.PercentageText);
        Assert.Equal(100m, goal.Progress.BarValue);
        Assert.True(goal.Progress.IsCompleted);
    }

    [Fact]
    public async Task Progress_UpdatesAfterEachDepositAndReload_AndIsolatesOwnersAndGoals()
    {
        using var client = CreateClient();
        using var other = CreateClient();
        var owner = await RegisterAndSignInAsync(client, "student");
        var otherId = await RegisterAndSignInAsync(other, "other");
        await using var db = _database.CreateContext();
        var target = new SavingsGoal
        {
            UserId = owner,
            Name = "Laptop",
            TargetAmount = 1000000m,
            Deadline = DateOnly.FromDateTime(DateTime.Today).AddYears(1)
        };
        var otherGoal = new SavingsGoal
        {
            UserId = otherId,
            Name = "Xe đạp",
            TargetAmount = 2000000m,
            Deadline = target.Deadline
        };
        db.SavingsGoals.AddRange(target, otherGoal);
        var salary = new Category
        {
            UserId = owner,
            Name = "Lương",
            NormalizedName = "LƯƠNG",
            Type = TransactionType.Income,
            Color = "#08734D",
            Icon = "bi-cash-stack"
        };
        db.Transactions.Add(new Transaction
        {
            UserId = owner,
            Category = salary,
            Amount = 1200000m,
            Type = TransactionType.Income,
            OccurredOn = DateOnly.FromDateTime(DateTime.Today)
        });
        await db.SaveChangesAsync();

        async Task CheckAsync(string percent, int bar, string remaining, bool completed)
        {
            var html = WebUtility.HtmlDecode(await client.GetStringAsync($"{ListPath}?userId={otherId}"));
            Assert.Contains("<progress", html);
            Assert.Contains($"max=\"100\" value=\"{bar}\"", html);
            Assert.Contains($">{percent}<", html);
            Assert.Matches($@"<dt>Còn thiếu</dt>\s*<dd>{System.Text.RegularExpressions.Regex.Escape(remaining)} ₫</dd>", html);
            Assert.Equal(completed, html.Contains("Đã hoàn thành"));
            Assert.DoesNotContain("<h3>Xe đạp</h3>", html);
        }

        await CheckAsync("0%", 0, "1.000.000", false);
        foreach (var (amount, percent, bar, remaining) in new[]
        {
            ("500.000", "50%", 50, "500.000"),
            ("500.000", "100%", 100, "0"),
            ("200.000", "120%", 100, "0")
        })
        {
            using var response = await client.PostAsync("/SavingsGoals/Deposit",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, ListPath),
                    ["Deposit.SavingsGoalId"] = target.Id.ToString(),
                    ["Deposit.Amount"] = amount,
                    ["Deposit.RequestKey"] = Guid.NewGuid().ToString("N")
                }));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            await CheckAsync(percent, bar, remaining, bar == 100);
        }

        var otherHtml = WebUtility.HtmlDecode(await other.GetStringAsync(ListPath));
        Assert.Contains("Xe đạp", otherHtml);
        Assert.Contains(">0%<", otherHtml);
        Assert.DoesNotContain("<h3>Laptop</h3>", otherHtml);
        Assert.DoesNotContain("Đã hoàn thành", otherHtml);
        Assert.Equal(3, await db.SavingsDeposits.CountAsync());
    }
}
