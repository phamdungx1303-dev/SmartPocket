using System.Net;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Models;

namespace SmartPocket.Tests;

public class HistoryTests : AuthenticatedWebTests
{
    private const string Path = "/Transactions/History";

    [Fact]
    public async Task History_AnonymousVisitor_RedirectsToLogin()
    {
        using var guest = CreateClient();
        using var response = await guest.GetAsync(Path);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var target = new Uri(guest.BaseAddress!, response.Headers.Location!);
        Assert.Equal("/Account/Login", target.AbsolutePath);
    }

    [Fact]
    public async Task History_ReversedDates_ShowsValidationAndHidesResults()
    {
        using var client = CreateClient();
        var user = await RegisterAndSignInAsync(client, "student");
        var category = await AddCategoryAsync(client, user, "Food", TransactionType.Expense);
        await using var context = _database.CreateContext();
        context.Transactions.Add(Entry(category, new DateOnly(2026, 12, 15), "Hidden entry"));
        await context.SaveChangesAsync();
        var html = await ReadHistoryAsync(client, "?FromDate=2026-12-31&ToDate=2026-12-01");
        Assert.Contains("Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.", html);
        Assert.DoesNotContain("Không có giao dịch", html);
        Assert.DoesNotContain("Hidden entry", html);
    }

    [Fact]
    public async Task History_EncodesNotesAndCategoryNames()
    {
        using var client = CreateClient();
        var user = await RegisterAndSignInAsync(client, "student");
        var category = await AddCategoryAsync(client, user, "<b>Food</b>", TransactionType.Expense);
        await using var context = _database.CreateContext();
        context.Transactions.Add(Entry(category, new DateOnly(2026, 12, 15), "<script>alert(1)</script>"));
        await context.SaveChangesAsync();

        var html = await client.GetStringAsync(Path);
        Assert.Contains("&lt;b&gt;Food&lt;/b&gt;", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.DoesNotContain("<script>alert(1)</script>", html);
    }

    [Fact]
    public async Task History_CombinedFilters_IncludeBothBoundariesAndOnlyOwnedCategory()
    {
        using var a = CreateClient();
        using var b = CreateClient();
        var userA = await RegisterAndSignInAsync(a, "studentA");
        var userB = await RegisterAndSignInAsync(b, "studentB");
        var food = await AddCategoryAsync(a, userA, "Food", TransactionType.Expense);
        var salary = await AddCategoryAsync(a, userA, "Salary", TransactionType.Income);
        var other = await AddCategoryAsync(b, userB, "Food", TransactionType.Expense);
        await using var context = _database.CreateContext();
        var first = new DateOnly(2026, 12, 1);
        var middle = new DateOnly(2026, 12, 15);
        var last = new DateOnly(2026, 12, 31);
        context.Transactions.AddRange(
            Entry(food, last, "Last day"),
            Entry(food, first, "First day"),
            Entry(food, middle, "Earlier entry"),
            Entry(food, middle, "Later entry"),
            Entry(food, first.AddDays(-1), "Previous month"),
            Entry(food, last.AddDays(1), "Next month"),
            Entry(salary, middle, "Scholarship"),
            Entry(other, first, "Private first"),
            Entry(other, middle, "Private middle"),
            Entry(other, last, "Private last"));
        await context.SaveChangesAsync();

        var filtered = await ReadHistoryAsync(a,
            $"?FromDate=2026-12-01&ToDate=2026-12-31&CategoryId={food.Id}&UserId={userB}");
        Assert.Contains("Last day", filtered);
        Assert.Contains("Earlier entry", filtered);
        Assert.Contains("Later entry", filtered);
        Assert.Contains("First day", filtered);
        Assert.True(filtered.IndexOf("Last day", StringComparison.Ordinal) <
                    filtered.IndexOf("Later entry", StringComparison.Ordinal));
        Assert.True(filtered.IndexOf("Later entry", StringComparison.Ordinal) <
                    filtered.IndexOf("Earlier entry", StringComparison.Ordinal));
        Assert.True(filtered.IndexOf("Earlier entry", StringComparison.Ordinal) <
                    filtered.IndexOf("First day", StringComparison.Ordinal));
        Assert.DoesNotContain("Private", filtered);
        Assert.DoesNotContain("Previous month", filtered);
        Assert.DoesNotContain("Next month", filtered);
        Assert.DoesNotContain("Scholarship", filtered);

        var all = await ReadHistoryAsync(a);
        Assert.Contains("Scholarship", all);
        Assert.Contains("Next month", all);
        Assert.Contains("Previous month", all);
        Assert.DoesNotContain("Private", all);
        Assert.Contains("+45.000 ₫", all);
        Assert.Contains("−45.000 ₫", all);
        var onlyIncome = await ReadHistoryAsync(a, $"?CategoryId={salary.Id}");
        Assert.Contains("Scholarship", onlyIncome);
        Assert.DoesNotContain("First day", onlyIncome);
        Assert.DoesNotContain("Private", onlyIncome);
        var foreign = await ReadHistoryAsync(a, $"?CategoryId={other.Id}");
        Assert.Contains("Danh mục không hợp lệ.", foreign);
        Assert.DoesNotContain("Private", foreign);
        Assert.DoesNotContain("Scholarship", foreign);
    }

    [Fact]
    public async Task History_EmptyMonth_ShowsMessageAndSingleBoundFiltersWork()
    {
        using var client = CreateClient();
        var user = await RegisterAndSignInAsync(client, "student");
        var category = await AddCategoryAsync(client, user, "Food", TransactionType.Expense);
        await using var context = _database.CreateContext();
        context.Transactions.AddRange(
            Entry(category, new DateOnly(2026, 12, 31), "December"),
            Entry(category, new DateOnly(2027, 1, 1), "January"));
        await context.SaveChangesAsync();

        var empty = await ReadHistoryAsync(client, "?FromDate=2026-11-01&ToDate=2026-11-30");
        Assert.Contains("Không có giao dịch nào", empty);
        Assert.DoesNotContain("December", empty);
        var from = await ReadHistoryAsync(client, "?FromDate=2027-01-01");
        Assert.Contains("January", from);
        Assert.DoesNotContain("December", from);
        var to = await ReadHistoryAsync(client, "?ToDate=2026-12-31");
        Assert.Contains("December", to);
        Assert.DoesNotContain("January", to);
    }

    [Theory]
    [InlineData("FromDate=2026-02-30")]
    [InlineData("ToDate=invalid")]
    [InlineData("CategoryId=invalid")]
    [InlineData("CategoryId=99999")]
    public async Task History_InvalidFilters_DoNotFallBackToUnfilteredResults(string query)
    {
        using var client = CreateClient();
        var user = await RegisterAndSignInAsync(client, "student");
        var category = await AddCategoryAsync(client, user, "Food", TransactionType.Expense);
        await using var context = _database.CreateContext();
        context.Transactions.Add(Entry(category, new DateOnly(2026, 12, 24), "Unfiltered entry"));
        await context.SaveChangesAsync();
        var html = await ReadHistoryAsync(client, "?" + query);
        Assert.Contains("field-validation-error", html);
        Assert.DoesNotContain("Unfiltered entry", html);
        Assert.DoesNotContain("Không có giao dịch", html);
    }

    private async Task<Category> AddCategoryAsync(HttpClient client, string userId, string name, TransactionType type)
    {
        using var response = await PostCreateCategoryAsync(client, name, type.ToString(), "bi-cup-hot", "#0B6B55");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var context = _database.CreateContext();
        return await context.Categories.SingleAsync(c => c.UserId == userId && c.Name == name);
    }

    private static Transaction Entry(Category category, DateOnly date, string note) => new()
    {
        UserId = category.UserId,
        CategoryId = category.Id,
        Type = category.Type,
        OccurredOn = date,
        Amount = 45000m,
        Note = note
    };

    private static async Task<string> ReadHistoryAsync(HttpClient client, string query = "")
    {
        return WebUtility.HtmlDecode(await client.GetStringAsync(Path + query));
    }
}
