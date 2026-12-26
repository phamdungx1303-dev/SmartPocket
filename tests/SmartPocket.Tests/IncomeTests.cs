using System.Net;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Tests;

public class IncomeTests : AuthenticatedWebTests
{
    private const string IncomePath = "/Transactions/CreateIncome";
    private const string ExpensePath = "/Transactions/CreateExpense";

    private async Task<int> AddCategoryAsync(HttpClient client, string name, TransactionType type)
    {
        using var response = await PostCreateCategoryAsync(client, name, type.ToString(), "bi-cash-stack", "#08734D");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var context = _database.CreateContext();
        return await context.Categories
            .Where(c => c.Name == name && c.Type == type)
            .OrderByDescending(c => c.Id)
            .Select(c => c.Id)
            .FirstAsync();
    }

    private static async Task<HttpResponseMessage> SubmitAsync(
        HttpClient client,
        string path,
        int? categoryId,
        string amount,
        string? note = null,
        string date = "2026-12-24",
        string? tamperedType = "Expense")
    {
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, path),
            ["Amount"] = amount,
            ["OccurredOn"] = date,
            ["Note"] = note ?? "",
            ["UserId"] = "another-user"
        };
        if (tamperedType is not null)
            fields["Type"] = tamperedType;
        if (categoryId.HasValue)
            fields["CategoryId"] = categoryId.Value.ToString();

        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    [Fact]
    public async Task CreateIncome_ValidEntry_SavesOnceUpdatesMonthlyIncomeAndPreservesExpenseAfterReload()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        var foodId = await AddCategoryAsync(client, "Food", TransactionType.Expense);
        var salaryId = await AddCategoryAsync(client, "Salary", TransactionType.Income);

        Assert.Equal(HttpStatusCode.Redirect, (await SubmitAsync(client, ExpensePath, foodId, "150000", "Ăn tháng 12", "2026-12-10", "Income")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await SubmitAsync(client, ExpensePath, foodId, "50000", "Ăn tháng 11", "2026-11-15", "Income")).StatusCode);

        var formHtml = await client.GetStringAsync(IncomePath);
        Assert.Contains("Salary", formHtml);
        Assert.DoesNotContain("Food", formHtml);

        using var firstResponse = await SubmitAsync(client, IncomePath, salaryId, "2.000.000", "Lương tháng 12", "2026-12-24");
        Assert.Equal(HttpStatusCode.Redirect, firstResponse.StatusCode);
        var receiptUrl = firstResponse.Headers.Location!;

        var firstHtml = WebUtility.HtmlDecode(await client.GetStringAsync(receiptUrl));
        Assert.Contains("Đã lưu khoản thu", firstHtml);
        Assert.Contains("2.000.000", firstHtml);
        Assert.Contains("Salary", firstHtml);
        Assert.Contains("24/12/2026", firstHtml);
        Assert.Contains("Lương tháng 12", firstHtml);
        Assert.Contains("data-testid=\"monthly-income-total\">2.000.000 ₫", firstHtml);
        Assert.Contains("data-testid=\"monthly-expense-total\">150.000 ₫", firstHtml);

        // Reload (F5) preserves data and totals without duplicating records
        var reloadedHtml = WebUtility.HtmlDecode(await client.GetStringAsync(receiptUrl));
        Assert.Contains("data-testid=\"monthly-income-total\">2.000.000 ₫", reloadedHtml);
        Assert.Contains("data-testid=\"monthly-expense-total\">150.000 ₫", reloadedHtml);

        using var secondResponse = await SubmitAsync(client, IncomePath, salaryId, "500000", "Thưởng cuối năm", "2026-12-31");
        Assert.Equal(HttpStatusCode.Redirect, secondResponse.StatusCode);
        var secondHtml = WebUtility.HtmlDecode(await client.GetStringAsync(secondResponse.Headers.Location!));
        Assert.Contains("data-testid=\"monthly-income-total\">2.500.000 ₫", secondHtml);
        Assert.Contains("data-testid=\"monthly-expense-total\">150.000 ₫", secondHtml);

        await using var context = _database.CreateContext();
        var incomes = await context.Transactions
            .Where(t => t.UserId == userId && t.Type == TransactionType.Income)
            .OrderBy(t => t.OccurredOn)
            .ToListAsync();
        Assert.Equal(2, incomes.Count);
        Assert.Equal(2_500_000m, incomes.Sum(t => t.Amount));
        Assert.Equal(200_000m, await context.Transactions
            .Where(t => t.UserId == userId && t.Type == TransactionType.Expense)
            .SumAsync(t => t.Amount));
    }

    [Theory]
    [InlineData("0", true, "2026-12-24", "Amount")]
    [InlineData("-50000", true, "2026-12-24", "Amount")]
    [InlineData("abc", true, "2026-12-24", "Amount")]
    [InlineData("", true, "2026-12-24", "Amount")]
    [InlineData("2000000", false, "2026-12-24", "CategoryId")]
    [InlineData("2000000", true, "2026-02-30", "OccurredOn")]
    [InlineData("2000000", true, "", "OccurredOn")]
    public async Task CreateIncome_InvalidInput_ShowsFieldErrorWithoutWriting(
        string amount, bool includeCategory, string date, string field)
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student");
        var salaryId = await AddCategoryAsync(client, "Salary", TransactionType.Income);

        using var response = await SubmitAsync(client, IncomePath, includeCategory ? salaryId : null, amount, date: date);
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
    public async Task CreateIncome_NoteIsEncodedAndOptional()
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student");
        var salaryId = await AddCategoryAsync(client, "Scholarship", TransactionType.Income);

        const string note = "<script>alert(1)</script> Học bổng";
        using var first = await SubmitAsync(client, IncomePath, salaryId, "1500000", note);
        using var second = await SubmitAsync(client, IncomePath, salaryId, "500000", "   ");
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, second.StatusCode);

        var html = await client.GetStringAsync(first.Headers.Location!);
        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains(note, WebUtility.HtmlDecode(html));

        await using var context = _database.CreateContext();
        Assert.Equal(2, await context.Transactions.CountAsync());
        Assert.Null((await context.Transactions.SingleAsync(t => t.Amount == 500000m)).Note);
    }

    [Fact]
    public async Task CreateIncome_RejectsExpenseForeignAndMissingCategoriesAndIsolatesMonthlyTotalsAcrossUsers()
    {
        using var u1 = CreateClient();
        using var u2 = CreateClient();
        await RegisterAndSignInAsync(u1, "studentA");
        await RegisterAndSignInAsync(u2, "studentB");

        var u1Salary = await AddCategoryAsync(u1, "Salary", TransactionType.Income);
        var u1ExpenseCat = await AddCategoryAsync(u1, "Food", TransactionType.Expense);
        var u2Salary = await AddCategoryAsync(u2, "PrivateSalary", TransactionType.Income);
        var u2ExpenseCat = await AddCategoryAsync(u2, "PrivateRent", TransactionType.Expense);

        using var u2IncomePost = await SubmitAsync(u2, IncomePath, u2Salary, "9000000", date: "2026-12-05");
        using var u2ExpensePost = await SubmitAsync(u2, ExpensePath, u2ExpenseCat, "300000", date: "2026-12-06");
        Assert.Equal(HttpStatusCode.Redirect, u2IncomePost.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, u2ExpensePost.StatusCode);

        foreach (var invalidCategoryId in new[] { u2Salary, 99999, u1ExpenseCat })
        {
            using var rejected = await SubmitAsync(u1, IncomePath, invalidCategoryId, "2000000");
            Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
            var body = WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync());
            Assert.Contains("Danh mục thu không hợp lệ", body);
            Assert.DoesNotContain("PrivateSalary", body);
        }

        // u1 cannot view u2's income receipt
        using var crossUserReceipt = await u1.GetAsync(u2IncomePost.Headers.Location!);
        Assert.Equal(HttpStatusCode.NotFound, crossUserReceipt.StatusCode);

        // u1 cannot view an Expense transaction via /Transactions/Income/{id}
        using var u1ExpensePost = await SubmitAsync(u1, ExpensePath, u1ExpenseCat, "100000", date: "2026-12-07");
        Assert.Equal(HttpStatusCode.Redirect, u1ExpensePost.StatusCode);
        int u1ExpenseId;
        await using (var context = _database.CreateContext())
        {
            u1ExpenseId = await context.Transactions
                .Where(t => t.Type == TransactionType.Expense && t.Amount == 100000m)
                .Select(t => t.Id)
                .SingleAsync();
        }
        using var wrongTypeReceipt = await u1.GetAsync($"/Transactions/Income/{u1ExpenseId}");
        Assert.Equal(HttpStatusCode.NotFound, wrongTypeReceipt.StatusCode);

        // u1's monthly totals must not include u2's transactions
        using var u1IncomePost = await SubmitAsync(u1, IncomePath, u1Salary, "1000000", date: "2026-12-20");
        Assert.Equal(HttpStatusCode.Redirect, u1IncomePost.StatusCode);
        var u1Html = WebUtility.HtmlDecode(await u1.GetStringAsync(u1IncomePost.Headers.Location!));
        Assert.Contains("data-testid=\"monthly-income-total\">1.000.000 ₫", u1Html);
        Assert.Contains("data-testid=\"monthly-expense-total\">100.000 ₫", u1Html);
    }

    [Fact]
    public async Task CreateIncome_AnonymousAndMissingCsrf_AreRejected()
    {
        using var anonymous = CreateClient();
        using var getResponse = await anonymous.GetAsync(IncomePath);
        Assert.Equal(HttpStatusCode.Redirect, getResponse.StatusCode);
        Assert.Equal("/Account/Login", new Uri(anonymous.BaseAddress!, getResponse.Headers.Location!).AbsolutePath);

        using var authenticated = CreateClient();
        await RegisterAndSignInAsync(authenticated, "student");
        using var postResponse = await authenticated.PostAsync(IncomePath, new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, postResponse.StatusCode);
    }

    [Fact]
    public async Task GetMonthlyTotalsAsync_RespectsExactMonthBoundariesAndReturnsZeroWhenEmpty()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "boundary_user");
        var salaryId = await AddCategoryAsync(client, "Salary", TransactionType.Income);
        var foodId = await AddCategoryAsync(client, "Food", TransactionType.Expense);

        await using var context = _database.CreateContext();
        context.Transactions.AddRange(
            new Transaction { UserId = userId, CategoryId = salaryId, Type = TransactionType.Income, Amount = 100_000m, OccurredOn = new DateOnly(2026, 11, 30) },
            new Transaction { UserId = userId, CategoryId = salaryId, Type = TransactionType.Income, Amount = 200_000m, OccurredOn = new DateOnly(2026, 12, 1) },
            new Transaction { UserId = userId, CategoryId = salaryId, Type = TransactionType.Income, Amount = 300_000m, OccurredOn = new DateOnly(2026, 12, 31) },
            new Transaction { UserId = userId, CategoryId = salaryId, Type = TransactionType.Income, Amount = 400_000m, OccurredOn = new DateOnly(2027, 1, 1) },
            new Transaction { UserId = userId, CategoryId = foodId, Type = TransactionType.Expense, Amount = 50_000m, OccurredOn = new DateOnly(2026, 12, 15) });
        await context.SaveChangesAsync();

        var service = new TransactionService(context, new CategoryService(context));
        var december = await service.GetMonthlyTotalsAsync(userId, 2026, 12);
        Assert.Equal(500_000m, december.TotalIncome);
        Assert.Equal(50_000m, december.TotalExpense);

        var october = await service.GetMonthlyTotalsAsync(userId, 2026, 10);
        Assert.Equal(0m, october.TotalIncome);
        Assert.Equal(0m, october.TotalExpense);
    }

    [Fact]
    public async Task CreateIncome_MaxDateDecember9999_RedirectsAndRendersReceiptWithoutError()
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "max_date_user");
        var salaryId = await AddCategoryAsync(client, "Salary", TransactionType.Income);

        using var postResponse = await SubmitAsync(client, IncomePath, salaryId, "1000", "Biên ngày tối đa", "9999-12-31");
        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);

        using var receiptResponse = await client.GetAsync(postResponse.Headers.Location!);
        Assert.Equal(HttpStatusCode.OK, receiptResponse.StatusCode);
        var html = WebUtility.HtmlDecode(await receiptResponse.Content.ReadAsStringAsync());
        Assert.Contains("Đã lưu khoản thu", html);
        Assert.Contains("31/12/9999", html);
        Assert.Contains("data-testid=\"monthly-income-total\">1.000 ₫", html);
        Assert.Contains("data-testid=\"monthly-expense-total\">0 ₫", html);
    }
}
