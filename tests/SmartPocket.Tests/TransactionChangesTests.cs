using System.Net;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Tests;

public class TransactionChangesTests : AuthenticatedWebTests
{
    private async Task<Transaction> SeedAsync(HttpClient client, string name, TransactionType type = TransactionType.Expense)
    {
        var userId = await RegisterAndSignInAsync(client, name);
        using var response = await PostCreateCategoryAsync(client, "Food", type.ToString(), "bi-cup-hot", "#0B6B55");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var context = _database.CreateContext();
        var category = await context.Categories.SingleAsync(c => c.UserId == userId);
        var entry = new Transaction
        {
            UserId = userId,
            CategoryId = category.Id,
            Type = type,
            Amount = 50000m,
            OccurredOn = new DateOnly(2026, 12, 24),
            Note = "Lunch"
        };
        context.Transactions.Add(entry);
        await context.SaveChangesAsync();
        return entry;
    }

    [Theory]
    [InlineData("Edit")]
    [InlineData("Delete")]
    public async Task Changes_AnonymousVisitors_RedirectToLogin(string action)
    {
        using var guest = CreateClient();
        var path = $"/Transactions/{action}/1";
        using var get = await guest.GetAsync(path);
        using var post = await guest.PostAsync(path, new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.Redirect, get.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal("/Account/Login", new Uri(guest.BaseAddress!, get.Headers.Location!).AbsolutePath);
        Assert.Equal("/Account/Login", new Uri(guest.BaseAddress!, post.Headers.Location!).AbsolutePath);
    }

    [Theory]
    [InlineData("Edit")]
    [InlineData("Delete")]
    public async Task Changes_RejectPostsWithoutAntiforgery(string action)
    {
        using var client = CreateClient();
        var entry = await SeedAsync(client, "student");
        using var response = await client.PostAsync($"/Transactions/{action}/{entry.Id}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["confirm"] = "true" }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var context = _database.CreateContext();
        Assert.Equal(50000m, (await context.Transactions.SingleAsync()).Amount);
    }

    [Fact]
    public async Task Expense_EditCancelAndDelete_RecalculatesTotalsAndBudget()
    {
        using var client = CreateClient();
        var entry = await SeedAsync(client, "student");
        await using var context = _database.CreateContext();
        context.Budgets.Add(new Budget
        {
            UserId = entry.UserId,
            CategoryId = entry.CategoryId,
            CategoryType = TransactionType.Expense,
            MonthStart = new DateOnly(2026, 12, 1),
            LimitAmount = 100000m
        });
        await context.SaveChangesAsync();
        var categories = new CategoryService(context);
        var transactions = new TransactionService(context, categories);
        var budgets = new BudgetService(context, categories);

        async Task VerifyAsync(decimal expected)
        {
            var totals = await transactions.GetMonthlyTotalsAsync(entry.UserId, 2026, 12);
            Assert.Equal(expected, totals.TotalExpense);
            var progress = Assert.Single(await budgets.GetMonthlyProgressAsync(entry.UserId, 2026, 12));
            Assert.Equal(expected, progress.SpentAmount);
            Assert.Equal(100000m - expected, progress.RemainingAmount);
        }

        await VerifyAsync(50000m);
        var edit = $"/Transactions/Edit/{entry.Id}";
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(edit));
        Assert.Contains("50.000", html);
        Assert.Contains("Lunch", html);
        Assert.Contains("2026-12-24", html);
        using var updated = await EditAsync(client, entry, "70.000", entry.CategoryId, "2026-12-24");
        Assert.Equal(HttpStatusCode.Redirect, updated.StatusCode);
        Assert.Contains("Đã cập nhật giao dịch", WebUtility.HtmlDecode(await client.GetStringAsync(updated.Headers.Location!)));
        await VerifyAsync(70000m);
        var row = await context.Transactions.AsNoTracking().SingleAsync();
        Assert.Equal(entry.Id, row.Id);
        Assert.Equal(entry.UserId, row.UserId);
        Assert.Equal(TransactionType.Expense, row.Type);

        foreach (var amount in new[] { 80000, 79000 })
        {
            using var changed = await EditAsync(client, entry, amount.ToString(), entry.CategoryId, "2026-12-24");
            Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);
            await VerifyAsync(amount);
        }
        using var restored = await EditAsync(client, entry, "70000", entry.CategoryId, "2026-12-24");
        Assert.Equal(HttpStatusCode.Redirect, restored.StatusCode);

        var delete = $"/Transactions/Delete/{entry.Id}";
        var confirmation = WebUtility.HtmlDecode(await client.GetStringAsync(delete));
        Assert.Contains("70.000", confirmation);
        Assert.Contains("Hủy", confirmation);
        Assert.Contains("Xác nhận xóa", confirmation);
        await client.GetStringAsync("/Transactions/History");
        await VerifyAsync(70000m);
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, delete)
        };
        using var withoutConfirmation = await client.PostAsync(delete, new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.BadRequest, withoutConfirmation.StatusCode);
        await VerifyAsync(70000m);
        fields["confirm"] = "true";
        using var removed = await client.PostAsync(delete, new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.Redirect, removed.StatusCode);
        Assert.Contains("Đã xóa giao dịch", WebUtility.HtmlDecode(await client.GetStringAsync(removed.Headers.Location!)));
        await VerifyAsync(0m);
        Assert.Empty(await context.Transactions.ToListAsync());
        using var repeated = await client.PostAsync(delete, new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.NotFound, repeated.StatusCode);
    }

    [Fact]
    public async Task Income_ChangingMonthAndCategory_UpdatesBothMonthlyTotals()
    {
        using var client = CreateClient();
        var entry = await SeedAsync(client, "student", TransactionType.Income);
        using var category = await PostCreateCategoryAsync(client, "Salary", "Income", "bi-cash-stack", "#08734D");
        Assert.Equal(HttpStatusCode.Redirect, category.StatusCode);
        await using var context = _database.CreateContext();
        var salary = await context.Categories.SingleAsync(c => c.Name == "Salary");
        using var updated = await EditAsync(client, entry, "100.000", salary.Id, "2027-01-01");
        Assert.Equal(HttpStatusCode.Redirect, updated.StatusCode);
        var row = await context.Transactions.AsNoTracking().SingleAsync();
        Assert.Equal(salary.Id, row.CategoryId);
        Assert.Equal(TransactionType.Income, row.Type);
        Assert.Equal("Updated", row.Note);
        var service = new TransactionService(context, new CategoryService(context));
        Assert.Equal(0m, (await service.GetMonthlyTotalsAsync(entry.UserId, 2026, 12)).TotalIncome);
        Assert.Equal(100000m, (await service.GetMonthlyTotalsAsync(entry.UserId, 2027, 1)).TotalIncome);
        var delete = $"/Transactions/Delete/{entry.Id}";
        using var removed = await client.PostAsync(delete, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, delete),
            ["confirm"] = "true"
        }));
        Assert.Equal(HttpStatusCode.Redirect, removed.StatusCode);
        Assert.Equal(0m, (await service.GetMonthlyTotalsAsync(entry.UserId, 2027, 1)).TotalIncome);
    }

    [Theory]
    [InlineData("0", "2026-12-24")]
    [InlineData("-1", "2026-12-24")]
    [InlineData("70000", "2026-02-30")]
    public async Task Edit_InvalidInput_PreservesOriginal(string amount, string date)
    {
        using var client = CreateClient();
        var entry = await SeedAsync(client, "student");
        using var response = await EditAsync(client, entry, amount, entry.CategoryId, date);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("field-validation-error", await response.Content.ReadAsStringAsync());
        await using var context = _database.CreateContext();
        var row = await context.Transactions.SingleAsync();
        Assert.Equal(50000m, row.Amount);
        Assert.Equal(entry.OccurredOn, row.OccurredOn);
        Assert.Equal("Lunch", row.Note);
    }

    [Fact]
    public async Task Edit_RejectsWrongTypeAndForeignCategory()
    {
        using var client = CreateClient();
        using var other = CreateClient();
        var entry = await SeedAsync(client, "studentA");
        var foreign = await SeedAsync(other, "studentB");
        using var income = await PostCreateCategoryAsync(client, "Salary", "Income", "bi-cash-stack", "#08734D");
        Assert.Equal(HttpStatusCode.Redirect, income.StatusCode);
        await using var context = _database.CreateContext();
        var salary = await context.Categories.SingleAsync(c => c.Name == "Salary");
        foreach (var id in new[] { salary.Id, foreign.CategoryId, 99999 })
        {
            using var response = await EditAsync(client, entry, "70000", id, "2026-12-24");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Danh mục không hợp lệ", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        }
        var own = await context.Transactions.SingleAsync(t => t.Id == entry.Id);
        Assert.Equal(entry.CategoryId, own.CategoryId);
        Assert.Equal(50000m, own.Amount);
    }

    private static async Task<HttpResponseMessage> EditAsync(
        HttpClient client, Transaction entry, string amount, int category, string date)
    {
        var path = $"/Transactions/Edit/{entry.Id}";
        return await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, path),
            ["Amount"] = amount,
            ["CategoryId"] = category.ToString(),
            ["OccurredOn"] = date,
            ["Note"] = " Updated ",
            ["Type"] = entry.Type == TransactionType.Expense ? "Income" : "Expense",
            ["UserId"] = "another-user",
            ["Id"] = "99999"
        }));
    }

    [Theory]
    [InlineData("Edit")]
    [InlineData("Delete")]
    public async Task Changes_RejectOtherUsersOnGetAndPost(string action)
    {
        using var owner = CreateClient();
        using var other = CreateClient();
        var entry = await SeedAsync(owner, "studentA");
        var outsider = await SeedAsync(other, "studentB");
        var path = $"/Transactions/{action}/{entry.Id}";
        using var get = await other.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);

        var token = await GetAntiforgeryTokenAsync(other, $"/Transactions/{action}/{outsider.Id}");
        using var post = await other.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["UserId"] = entry.UserId,
            ["CategoryId"] = entry.CategoryId.ToString(),
            ["OccurredOn"] = "2026-12-24",
            ["Amount"] = "70000",
            ["confirm"] = "true"
        }));
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        await using var context = _database.CreateContext();
        var unchanged = await context.Transactions.SingleAsync(t => t.Id == entry.Id);
        Assert.Equal(50000m, unchanged.Amount);
        Assert.Equal("Lunch", unchanged.Note);
    }
}
