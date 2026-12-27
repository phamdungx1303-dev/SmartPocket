using System.Net;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Models;

namespace SmartPocket.Tests;

public class ExpenseChartTests : AuthenticatedWebTests
{
    private const string Chart = "/Dashboard/Expenses?year=2026&month=12";

    [Fact]
    public async Task Expenses_RequiresSignIn()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(Chart);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", response.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task Expenses_GroupsOnlyOwnersExpensesWithinBothMonthBoundaries()
    {
        using var client = CreateClient();
        using var other = CreateClient();
        var owner = await RegisterAndSignInAsync(client, "student");
        var stranger = await RegisterAndSignInAsync(other, "other");
        await using var db = _database.CreateContext();
        var food = CategoryFor(owner, "Food");
        var rent = CategoryFor(owner, "Rent");
        var salary = CategoryFor(owner, "Salary", TransactionType.Income);
        var privateCategory = CategoryFor(stranger, "Private");
        db.Transactions.AddRange(
            Entry(food, 20000m, new DateOnly(2026, 12, 1)),
            Entry(food, 40000m, new DateOnly(2026, 12, 31)),
            Entry(rent, 40000m, new DateOnly(2026, 12, 20)),
            Entry(salary, 200000m, new DateOnly(2026, 12, 20)),
            Entry(food, 1m, new DateOnly(2026, 11, 30)),
            Entry(food, 2m, new DateOnly(2027, 1, 1)),
            Entry(privateCategory, 700000m, new DateOnly(2026, 12, 20)));
        await db.SaveChangesAsync();

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"{Chart}&userId={stranger}"));
        Assert.Contains("100.000 ₫", html);
        Assert.Contains("60.000 ₫", html);
        Assert.Contains("40.000 ₫", html);
        Assert.Contains("60%", html);
        Assert.Contains("40%", html);
        Assert.Contains("Food", html);
        Assert.Contains("Rent", html);
        Assert.Contains("<canvas", html);
        Assert.DoesNotContain("Salary", html);
        Assert.DoesNotContain("Private", html);
        Assert.DoesNotContain("700.000", html);

        var otherHtml = WebUtility.HtmlDecode(await other.GetStringAsync(Chart));
        Assert.Contains("700.000 ₫", otherHtml);
        Assert.DoesNotContain("Food", otherHtml);
        Assert.DoesNotContain("Rent", otherHtml);
    }

    [Fact]
    public async Task Expenses_IncomeOnlyMonthShowsEmptyStateWithoutChart()
    {
        using var client = CreateClient();
        var owner = await RegisterAndSignInAsync(client, "student");
        await using var db = _database.CreateContext();
        db.Transactions.Add(Entry(CategoryFor(owner, "Salary", TransactionType.Income), 200000m, new DateOnly(2026, 12, 1)));
        await db.SaveChangesAsync();

        var html = WebUtility.HtmlDecode(await client.GetStringAsync(Chart));
        Assert.Contains("Chưa có khoản chi", html);
        Assert.DoesNotContain("<canvas", html);
        Assert.DoesNotContain("chart.umd", html);
        Assert.DoesNotContain("Salary", html);
    }

    [Theory]
    [InlineData("month=13")]
    [InlineData("month=abc")]
    [InlineData("year=0")]
    [InlineData("year=10000")]
    public async Task Expenses_InvalidPeriodShowsValidationMessage(string query)
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student");
        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/Dashboard/Expenses?" + query));
        Assert.Contains("Tháng hoặc năm không hợp lệ", html);
    }

    [Fact]
    public async Task Expenses_ReflectsEditAndDeleteOnNextRequest()
    {
        using var client = CreateClient();
        var owner = await RegisterAndSignInAsync(client, "student");
        await using var db = _database.CreateContext();
        var entry = Entry(CategoryFor(owner, "Food"), 80000m, new DateOnly(2026, 12, 24));
        db.Transactions.Add(entry);
        await db.SaveChangesAsync();
        Assert.Contains("80.000 ₫", WebUtility.HtmlDecode(await client.GetStringAsync(Chart)));

        var edit = $"/Transactions/Edit/{entry.Id}";
        using var updated = await client.PostAsync(edit, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, edit),
            ["CategoryId"] = entry.CategoryId.ToString(),
            ["Amount"] = "79.000",
            ["OccurredOn"] = "2026-12-24"
        }));
        Assert.Equal(HttpStatusCode.Redirect, updated.StatusCode);
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(Chart));
        Assert.Contains("79.000 ₫", html);
        Assert.DoesNotContain("80.000 ₫", html);

        var delete = $"/Transactions/Delete/{entry.Id}";
        using var removed = await client.PostAsync(delete, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, delete),
            ["confirm"] = "true"
        }));
        Assert.Equal(HttpStatusCode.Redirect, removed.StatusCode);
        Assert.Contains("Chưa có khoản chi", WebUtility.HtmlDecode(await client.GetStringAsync(Chart)));
    }

    [Fact]
    public async Task Expenses_PreservesExactTotalsAndEncodesCategoryName()
    {
        using var client = CreateClient();
        var owner = await RegisterAndSignInAsync(client, "student");
        await using var db = _database.CreateContext();
        var category = CategoryFor(owner, "<b>Food</b>");
        var date = new DateOnly(2026, 12, 1);
        db.Transactions.AddRange(
            Entry(category, decimal.MaxValue, date),
            Entry(category, 1m, date),
            Entry(CategoryFor(owner, "Rent"), 0.01m, date));
        await db.SaveChangesAsync();

        var html = await client.GetStringAsync(Chart);
        Assert.DoesNotContain("<b>Food</b>", html);
        Assert.Contains("&lt;b&gt;Food&lt;/b&gt;", html);
        var decoded = WebUtility.HtmlDecode(html);
        Assert.Contains("79.228.162.514.264.337.593.543.950.336,01 ₫", decoded);
        Assert.Contains("79.228.162.514.264.337.593.543.950.336 ₫", decoded);
        Assert.Contains("0,01 ₫", decoded);
    }

    private static Category CategoryFor(string owner, string name, TransactionType type = TransactionType.Expense) =>
        new()
        {
            UserId = owner,
            Type = type,
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Icon = "bi-cup-hot",
            Color = "#0B6B55"
        };

    private static Transaction Entry(Category category, decimal amount, DateOnly date) =>
        new()
        {
            UserId = category.UserId,
            Category = category,
            Type = category.Type,
            Amount = amount,
            OccurredOn = date
        };
}
