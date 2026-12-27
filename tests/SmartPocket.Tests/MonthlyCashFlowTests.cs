using System.Net;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Tests;

public class MonthlyCashFlowTests : AuthenticatedWebTests
{
    private const string CashFlowPath = "/CashFlow";

    [Fact]
    public async Task CashFlow_AnonymousVisitor_RedirectsToLogin()
    {
        using var guest = CreateClient();
        using var response = await guest.GetAsync(CashFlowPath);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", new Uri(guest.BaseAddress!, response.Headers.Location!).AbsolutePath);
    }

    [Fact]
    public async Task CashFlow_ThreeMonthRange_OrdersChronologicallyFillsMissingMonthWithZeroAndMatchesTotals()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_cf");
        var salary = await AddCategoryAsync(client, userId, "Salary", TransactionType.Income);
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        await using (var context = _database.CreateContext())
        {
            context.Transactions.AddRange(
                // Month 1 (2026-01): Income 500.000, Expense 200.000 (split across boundaries)
                Entry(salary, new DateOnly(2026, 1, 1), 300_000m),
                Entry(salary, new DateOnly(2026, 1, 31), 200_000m),
                Entry(food, new DateOnly(2026, 1, 1), 80_000m),
                Entry(food, new DateOnly(2026, 1, 31), 120_000m),
                // Month 2 (2026-02): intentionally empty -> must fill 0
                // Month 3 (2026-03): Income 100.000, Expense 50.000
                Entry(salary, new DateOnly(2026, 3, 15), 100_000m),
                Entry(food, new DateOnly(2026, 3, 20), 50_000m),
                // Outside range -> must be excluded
                Entry(salary, new DateOnly(2025, 12, 31), 999_000m),
                Entry(food, new DateOnly(2026, 4, 1), 888_000m));
            await context.SaveChangesAsync();

            var service = new CashFlowReportService(context);
            var report = await service.GetMonthlyComparisonAsync(userId, 2026, 1, 2026, 3);
            Assert.Equal(3, report.Months.Count);
            Assert.Equal(["01/2026", "02/2026", "03/2026"], report.Months.Select(m => m.MonthLabel).ToArray());
            Assert.Equal([500_000m, 0m, 100_000m], report.Months.Select(m => m.IncomeAmount).ToArray());
            Assert.Equal([200_000m, 0m, 50_000m], report.Months.Select(m => m.ExpenseAmount).ToArray());
            Assert.Equal("600.000", report.FormattedTotalIncome);
            Assert.Equal("250.000", report.FormattedTotalExpense);
            Assert.Equal("+350.000", report.FormattedNetBalance);
            Assert.True(report.HasAnyData);
        }

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/CashFlow?fromMonth=2026-01&toMonth=2026-03"));
        var idxJan = html.IndexOf("data-month=\"01/2026\"", StringComparison.Ordinal);
        var idxFeb = html.IndexOf("data-month=\"02/2026\"", StringComparison.Ordinal);
        var idxMar = html.IndexOf("data-month=\"03/2026\"", StringComparison.Ordinal);
        Assert.True(idxJan >= 0 && idxJan < idxFeb && idxFeb < idxMar);

        Assert.Contains("data-income-label=\"500.000 ₫\"", html);
        Assert.Contains("data-expense-label=\"200.000 ₫\"", html);
        Assert.Contains("data-income-label=\"0 ₫\"", html);
        Assert.Contains("data-expense-label=\"0 ₫\"", html);
        Assert.Contains("data-income-label=\"100.000 ₫\"", html);
        Assert.Contains("data-expense-label=\"50.000 ₫\"", html);
        Assert.Contains("600.000 ₫", html);
        Assert.Contains("250.000 ₫", html);
        Assert.Contains("+350.000 ₫", html);
        Assert.DoesNotContain("999.000 ₫", html);
        Assert.DoesNotContain("888.000 ₫", html);
        Assert.Contains("<canvas id=\"cashflow-bar-chart\"", html);
        Assert.Contains("cashflow-chart.js", html);
    }

    [Fact]
    public async Task CashFlow_OtherUsersDataAndTamperedUserId_AreStrictlyIsolated()
    {
        using var u1 = CreateClient();
        using var u2 = CreateClient();
        var user1Id = await RegisterAndSignInAsync(u1, "student_u1");
        var user2Id = await RegisterAndSignInAsync(u2, "student_u2");
        var salary1 = await AddCategoryAsync(u1, user1Id, "Salary", TransactionType.Income);
        var salary2 = await AddCategoryAsync(u2, user2Id, "Salary", TransactionType.Income);
        var food2 = await AddCategoryAsync(u2, user2Id, "Food", TransactionType.Expense);

        await using (var context = _database.CreateContext())
        {
            context.Transactions.AddRange(
                Entry(salary1, new DateOnly(2026, 1, 10), 150_000m),
                Entry(salary2, new DateOnly(2026, 1, 10), 900_000m),
                Entry(food2, new DateOnly(2026, 1, 12), 400_000m));
            await context.SaveChangesAsync();
        }

        var html1 = WebUtility.HtmlDecode(
            await u1.GetStringAsync($"/CashFlow?fromMonth=2026-01&toMonth=2026-03&userId={user2Id}"));
        Assert.Contains("150.000 ₫", html1);
        Assert.DoesNotContain("900.000 ₫", html1);
        Assert.DoesNotContain("400.000 ₫", html1);

        var html2 = WebUtility.HtmlDecode(await u2.GetStringAsync("/CashFlow?fromMonth=2026-01&toMonth=2026-03"));
        Assert.Contains("900.000 ₫", html2);
        Assert.Contains("400.000 ₫", html2);
        Assert.DoesNotContain("150.000 ₫", html2);
    }

    [Fact]
    public async Task CashFlow_ChangingRangeCrossYearAndBoundaries_UpdatesChartWithoutOverflow()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_bounds");
        var salary = await AddCategoryAsync(client, userId, "Salary", TransactionType.Income);
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        await using (var context = _database.CreateContext())
        {
            context.Transactions.AddRange(
                Entry(salary, new DateOnly(2026, 12, 31), 250_000m),
                Entry(food, new DateOnly(2027, 2, 1), 75_000m),
                Entry(food, new DateOnly(2028, 2, 29), 30_000m),
                Entry(salary, new DateOnly(9999, 12, 31), 120_000m));
            await context.SaveChangesAsync();
        }

        var crossYear = WebUtility.HtmlDecode(await client.GetStringAsync("/CashFlow?fromMonth=2026-12&toMonth=2027-02"));
        Assert.Contains("data-month=\"12/2026\"", crossYear);
        Assert.Contains("data-month=\"01/2027\"", crossYear);
        Assert.Contains("data-month=\"02/2027\"", crossYear);
        Assert.Contains("250.000 ₫", crossYear);
        Assert.Contains("75.000 ₫", crossYear);

        var leap = WebUtility.HtmlDecode(await client.GetStringAsync("/CashFlow?fromMonth=2028-02&toMonth=2028-02"));
        Assert.Contains("30.000 ₫", leap);

        var maxBound = WebUtility.HtmlDecode(await client.GetStringAsync("/CashFlow?fromMonth=9999-10&toMonth=9999-12"));
        Assert.Contains("data-month=\"12/9999\"", maxBound);
        Assert.Contains("120.000 ₫", maxBound);

        using var minBound = await client.GetAsync("/CashFlow?fromMonth=0001-01&toMonth=0001-03");
        Assert.Equal(HttpStatusCode.OK, minBound.StatusCode);

        // Default range (no query) returns 200 OK
        using var defaultResp = await client.GetAsync("/CashFlow");
        Assert.Equal(HttpStatusCode.OK, defaultResp.StatusCode);
    }

    [Fact]
    public async Task CashFlow_EmptyRange_ShowsEmptyStateWithoutChartScript()
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student_empty");

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/CashFlow?fromMonth=2026-05&toMonth=2026-07"));
        Assert.Contains("Chưa có giao dịch thu hoặc chi trong khoảng tháng đã chọn.", html);
        Assert.Contains("data-month=\"05/2026\"", html);
        Assert.Contains("data-month=\"06/2026\"", html);
        Assert.Contains("data-month=\"07/2026\"", html);
        Assert.DoesNotContain("<canvas id=\"cashflow-bar-chart\"", html);
        Assert.DoesNotContain("cashflow-chart.js", html);
    }

    [Theory]
    [InlineData("fromMonth=2026-03&toMonth=2026-01", "Tháng bắt đầu phải trước hoặc bằng tháng kết thúc.")]
    [InlineData("fromMonth=2026-01", "Vui lòng chọn cả tháng bắt đầu và tháng kết thúc.")]
    [InlineData("toMonth=2026-03", "Vui lòng chọn cả tháng bắt đầu và tháng kết thúc.")]
    [InlineData("fromMonth=2026-13&toMonth=2026-12", "Khoảng tháng không hợp lệ.")]
    [InlineData("fromMonth=abc&toMonth=2026-03", "Khoảng tháng không hợp lệ.")]
    [InlineData("fromMonth=0000-01&toMonth=0000-02", "Khoảng tháng không hợp lệ.")]
    [InlineData("fromMonth=2024-01&toMonth=2026-12", "Khoảng thời gian tối đa là 24 tháng.")]
    [InlineData("fromMonth=0001-01&toMonth=9999-12", "Khoảng thời gian tối đa là 24 tháng.")]
    public async Task CashFlow_InvalidRanges_ShowValidationErrorAndHideChart(string query, string expectedError)
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_invalid");
        var salary = await AddCategoryAsync(client, userId, "Salary", TransactionType.Income);
        await using (var context = _database.CreateContext())
        {
            context.Transactions.Add(Entry(salary, new DateOnly(2026, 2, 10), 777_000m));
            await context.SaveChangesAsync();
        }

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/CashFlow?{query}"));
        Assert.Contains("role=\"alert\"", html);
        Assert.Contains(expectedError, html);
        Assert.DoesNotContain("<canvas id=\"cashflow-bar-chart\"", html);
        Assert.DoesNotContain("777.000 ₫", html);
    }

    [Fact]
    public async Task CashFlow_OverflowMonthlySums_RendersExactTotalsWithoutHttp500()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_overflow");
        var salary = await AddCategoryAsync(client, userId, "Salary", TransactionType.Income);
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        await using (var context = _database.CreateContext())
        {
            context.Transactions.AddRange(
                Entry(salary, new DateOnly(2026, 1, 10), decimal.MaxValue),
                Entry(salary, new DateOnly(2026, 1, 11), 1m),
                Entry(food, new DateOnly(2026, 1, 12), decimal.MaxValue),
                Entry(food, new DateOnly(2026, 1, 13), 2m));
            await context.SaveChangesAsync();
        }

        foreach (var _ in new[] { 1, 2 })
        {
            using var resp = await client.GetAsync("/CashFlow?fromMonth=2026-01&toMonth=2026-01");
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var html = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
            Assert.Contains("79.228.162.514.264.337.593.543.950.336 ₫", html);
            Assert.Contains("79.228.162.514.264.337.593.543.950.337 ₫", html);
            Assert.Contains("−1 ₫", html);
            Assert.DoesNotContain("NaN", html);
            Assert.DoesNotContain("Infinity", html);
        }
    }

    [Fact]
    public async Task CashFlow_EditAndDeleteTransactions_UpdatesComparisonImmediately()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_sync");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        var createToken = await GetAntiforgeryTokenAsync(client, "/Transactions/CreateExpense");
        using var created = await client.PostAsync("/Transactions/CreateExpense", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = createToken,
                ["CategoryId"] = food.Id.ToString(),
                ["Amount"] = "50.000",
                ["OccurredOn"] = "2026-02-15"
            }));
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var id = int.Parse(created.Headers.Location!.OriginalString.Split('/').Last());

        var html1 = WebUtility.HtmlDecode(await client.GetStringAsync("/CashFlow?fromMonth=2026-01&toMonth=2026-03"));
        Assert.Contains("data-expense-label=\"50.000 ₫\"", html1);

        // Edit to 120.000 in 2026-03
        var editPath = $"/Transactions/Edit/{id}";
        var editToken = await GetAntiforgeryTokenAsync(client, editPath);
        using var edited = await client.PostAsync(editPath, new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = editToken,
                ["CategoryId"] = food.Id.ToString(),
                ["Amount"] = "120.000",
                ["OccurredOn"] = "2026-03-05"
            }));
        Assert.Equal(HttpStatusCode.Redirect, edited.StatusCode);

        var html2 = WebUtility.HtmlDecode(await client.GetStringAsync("/CashFlow?fromMonth=2026-01&toMonth=2026-03"));
        Assert.DoesNotContain("data-expense-label=\"50.000 ₫\"", html2);
        Assert.Contains("data-expense-label=\"120.000 ₫\"", html2);

        // Delete -> range becomes empty state
        var deletePath = $"/Transactions/Delete/{id}";
        var deleteToken = await GetAntiforgeryTokenAsync(client, deletePath);
        using var deleted = await client.PostAsync(deletePath, new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = deleteToken,
                ["confirm"] = "true"
            }));
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);

        var html3 = WebUtility.HtmlDecode(await client.GetStringAsync("/CashFlow?fromMonth=2026-01&toMonth=2026-03"));
        Assert.Contains("Chưa có giao dịch thu hoặc chi trong khoảng tháng đã chọn.", html3);
    }

    [Fact]
    public async Task CashFlow_SmallFractionalAmounts_PreservesExactDataAttributesAndLabels()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_small_frac");
        var salary = await AddCategoryAsync(client, userId, "Salary", TransactionType.Income);
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        await using (var context = _database.CreateContext())
        {
            context.Transactions.AddRange(
                Entry(salary, new DateOnly(2026, 1, 10), 0.02m),
                Entry(food, new DateOnly(2026, 1, 12), 0.01m),
                Entry(salary, new DateOnly(2026, 2, 10), 0.002m),
                Entry(food, new DateOnly(2026, 2, 12), 0.001m));
            await context.SaveChangesAsync();
        }

        var janHtml = WebUtility.HtmlDecode(await client.GetStringAsync("/CashFlow?fromMonth=2026-01&toMonth=2026-01"));
        Assert.Contains("data-income-value=\"0.02\"", janHtml);
        Assert.Contains("data-expense-value=\"0.01\"", janHtml);
        Assert.Contains("data-income-label=\"0,02 ₫\"", janHtml);
        Assert.Contains("data-expense-label=\"0,01 ₫\"", janHtml);
        Assert.Contains("+0,01 ₫", janHtml);

        var febHtml = WebUtility.HtmlDecode(await client.GetStringAsync("/CashFlow?fromMonth=2026-02&toMonth=2026-02"));
        Assert.Contains("data-income-value=\"0.002\"", febHtml);
        Assert.Contains("data-expense-value=\"0.001\"", febHtml);
        Assert.Contains("data-income-label=\"0,002 ₫\"", febHtml);
        Assert.Contains("data-expense-label=\"0,001 ₫\"", febHtml);
        Assert.Contains("+0,001 ₫", febHtml);
    }

    private async Task<Category> AddCategoryAsync(HttpClient client, string userId, string name, TransactionType type)
    {
        using var response = await PostCreateCategoryAsync(client, name, type.ToString(), "bi-cup-hot", "#0B6B55");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var context = _database.CreateContext();
        return await context.Categories.SingleAsync(c => c.UserId == userId && c.Name == name);
    }

    private static Transaction Entry(Category category, DateOnly date, decimal amount) => new()
    {
        UserId = category.UserId,
        CategoryId = category.Id,
        Type = category.Type,
        OccurredOn = date,
        Amount = amount
    };
}
