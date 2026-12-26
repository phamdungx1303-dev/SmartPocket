using System.Net;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Models;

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
