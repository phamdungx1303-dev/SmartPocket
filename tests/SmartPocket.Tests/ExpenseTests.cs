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
    public async Task CreateExpense_ValidEntry_SavesOnceAndSurvivesReload()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        var category = await AddCategoryAsync(client, "Food", TransactionType.Expense);
        await AddCategoryAsync(client, "Salary", TransactionType.Income);
        Assert.DoesNotContain("Salary", await client.GetStringAsync(Path));

        using var response = await SubmitAsync(client, category, "45.000", "Lunch");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var url = response.Headers.Location!;
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(url));
        Assert.Contains("Đã lưu khoản chi", html);
        Assert.Contains("45.000", html);
        Assert.Contains("Lunch", html);
        Assert.Contains("Food", html);
        var reloaded = WebUtility.HtmlDecode(await client.GetStringAsync(url));
        Assert.Contains("45.000", reloaded);
        Assert.Contains("Lunch", reloaded);
        Assert.Contains("Food", reloaded);
        Assert.Contains("24/12/2026", reloaded);

        await using var context = _database.CreateContext();
        var entry = await context.Transactions.SingleAsync();
        Assert.Equal(userId, entry.UserId);
        Assert.Equal(TransactionType.Expense, entry.Type);
        Assert.Equal(category, entry.CategoryId);
        Assert.Equal(45000m, entry.Amount);
        Assert.Equal(new DateOnly(2026, 12, 24), entry.OccurredOn);
        Assert.Equal("Lunch", entry.Note);
    }

    [Theory]
    [InlineData("0", true, "2026-12-24", "Amount")]
    [InlineData("-15000", true, "2026-12-24", "Amount")]
    [InlineData("abc", true, "2026-12-24", "Amount")]
    [InlineData("", true, "2026-12-24", "Amount")]
    [InlineData("45000", false, "2026-12-24", "CategoryId")]
    [InlineData("45000", true, "2026-02-30", "OccurredOn")]
    [InlineData("45000", true, "", "OccurredOn")]
    public async Task CreateExpense_InvalidInput_ShowsFieldErrorWithoutWriting(
        string amount, bool includeCategory, string date, string field)
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student");
        var category = await AddCategoryAsync(client, "Food", TransactionType.Expense);
        using var response = await SubmitAsync(client, includeCategory ? category : null, amount, date: date);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains($"field-validation-error\" data-valmsg-for=\"{field}\"", html);
        if (field == "Amount")
        {
            Assert.Contains("2026-12-24", html);
            Assert.Contains("selected=\"selected\"", html);
        }
        await using var context = _database.CreateContext();
        Assert.Empty(await context.Transactions.ToListAsync());
    }

    [Fact]
    public async Task CreateExpense_NoteIsEncodedAndOptional()
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student");
        var category = await AddCategoryAsync(client, "Food", TransactionType.Expense);
        const string note = "<script>alert(1)</script> Bún chả";
        using var first = await SubmitAsync(client, category, "35000", note);
        using var second = await SubmitAsync(client, category, "20000");
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, second.StatusCode);
        var html = await client.GetStringAsync(first.Headers.Location!);
        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains(note, WebUtility.HtmlDecode(html));
        await using var context = _database.CreateContext();
        Assert.Equal(2, await context.Transactions.CountAsync());
        Assert.Equal(55000m, await context.Transactions.SumAsync(t => t.Amount));
        Assert.Null((await context.Transactions.SingleAsync(t => t.Amount == 20000m)).Note);
    }

    [Fact]
    public async Task CreateExpense_RejectsForeignMissingAndIncomeCategoriesAndHidesOtherUsersReceipt()
    {
        using var a = CreateClient();
        using var b = CreateClient();
        await RegisterAndSignInAsync(a, "studentA");
        await RegisterAndSignInAsync(b, "studentB");
        await AddCategoryAsync(a, "Food", TransactionType.Expense);
        var income = await AddCategoryAsync(a, "Salary", TransactionType.Income);
        var foreign = await AddCategoryAsync(b, "Private", TransactionType.Expense);
        foreach (var id in new[] { foreign, 99999, income })
        {
            using var rejected = await SubmitAsync(a, id, "45000");
            Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
            var html = WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync());
            Assert.Contains("Danh mục chi không hợp lệ", html);
            Assert.DoesNotContain("Private", html);
        }
        await using var context = _database.CreateContext();
        Assert.Empty(await context.Transactions.ToListAsync());
        using var saved = await SubmitAsync(b, foreign, "45000");
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        using var forbidden = await a.GetAsync(saved.Headers.Location!);
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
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
