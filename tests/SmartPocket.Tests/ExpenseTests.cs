using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPocket.Web.Models;

namespace SmartPocket.Tests;

public class ExpenseTests : AuthenticatedWebTests
{
    private const string Path = "/Transactions/CreateExpense";

    private async Task<int> AddCategoryAsync(HttpClient client, string name, TransactionType type)
    {
        using var response = await PostCreateCategoryAsync(client, name, type.ToString(), "bi-cup-hot", "#0B6B55");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var context = _database.CreateContext();
        return await context.Categories.Where(c => c.Name == name).Select(c => c.Id).SingleAsync();
    }

    private static async Task<HttpResponseMessage> SubmitAsync(
        HttpClient client, int? categoryId, string amount, string? note = null, string date = "2026-12-24")
    {
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, Path),
            ["Amount"] = amount,
            ["OccurredOn"] = date,
            ["Note"] = note ?? "",
            ["UserId"] = "another-user",
            ["Type"] = "Income"
        };
        if (categoryId.HasValue)
            fields["CategoryId"] = categoryId.Value.ToString();

        return await client.PostAsync(Path, new FormUrlEncodedContent(fields));
    }

    [Fact]
    public async Task Migration_UpgradesExistingCategoriesAndPreservesExactAmounts()
    {
        await using var context = _database.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync("AddCategories");
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        var categoryId = await AddCategoryAsync(client, "Food", TransactionType.Expense);
        await context.Database.MigrateAsync();
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        var entry = new Transaction
        {
            CategoryId = categoryId,
            UserId = userId,
            Type = TransactionType.Expense,
            Amount = 45000m,
            OccurredOn = new DateOnly(2026, 12, 24)
        };
        context.Transactions.Add(entry);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        Assert.Equal(45000m, await context.Transactions.SumAsync(t => t.Amount));
        Assert.Equal("Food", await context.Transactions.Select(t => t.Category.Name).SingleAsync());
    }

    [Fact]
    public async Task CreateExpense_AnonymousVisitor_RedirectsToLogin()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(Path);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", new Uri(client.BaseAddress!, response.Headers.Location!).AbsolutePath);
    }

    [Fact]
    public async Task CreateExpense_MissingToken_RejectsPost()
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student");
        using var response = await client.PostAsync(Path, new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
