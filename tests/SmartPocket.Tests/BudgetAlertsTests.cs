using System.Net;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Models;

namespace SmartPocket.Tests;

public class BudgetAlertsTests : AuthenticatedWebTests
{
    [Theory]
    [InlineData(null, "50000", BudgetAlertLevel.None)]
    [InlineData("0", "50000", BudgetAlertLevel.None)]
    [InlineData("100000", "0", BudgetAlertLevel.None)]
    [InlineData("100000", "79000", BudgetAlertLevel.None)]
    [InlineData("100000", "79999.99", BudgetAlertLevel.None)]
    [InlineData("100000", "80000", BudgetAlertLevel.Near)]
    [InlineData("100000", "99000", BudgetAlertLevel.Near)]
    [InlineData("100000", "99999.99", BudgetAlertLevel.Near)]
    [InlineData("100000", "100000", BudgetAlertLevel.Exceeded)]
    [InlineData("100000", "101000", BudgetAlertLevel.Exceeded)]
    public void EvaluateBudgetAlert_BoundaryThresholds_ReturnsExpectedLevel(
        string? limitText,
        string spentText,
        BudgetAlertLevel expected)
    {
        decimal? limit = limitText is null ? null : decimal.Parse(limitText, System.Globalization.CultureInfo.InvariantCulture);
        var spent = decimal.Parse(spentText, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(expected, VndAmountParser.EvaluateBudgetAlert(limit, spent));
    }

    [Fact]
    public void EvaluateBudgetAlert_ExtremeDecimalValues_NeverOverflows()
    {
        Assert.Equal(BudgetAlertLevel.Exceeded, VndAmountParser.EvaluateBudgetAlert(decimal.MaxValue, decimal.MaxValue));
        Assert.Equal(BudgetAlertLevel.Near, VndAmountParser.EvaluateBudgetAlert(decimal.MaxValue, decimal.MaxValue - 1m));
        Assert.Equal(BudgetAlertLevel.Exceeded, VndAmountParser.EvaluateBudgetAlert(1m, decimal.MaxValue));
        Assert.Equal(BudgetAlertLevel.None, VndAmountParser.EvaluateBudgetAlert(decimal.MaxValue, 1m));
    }

    [Fact]
    public async Task Alerts_CreateEditAndDeleteExpense_UpdatesAlertsAndIsolatesMonthsAndUsers()
    {
        using var u1 = CreateClient();
        using var u2 = CreateClient();
        var user1Id = await RegisterAndSignInAsync(u1, "student_u1");
        var user2Id = await RegisterAndSignInAsync(u2, "student_u2");

        var food1 = await AddCategoryAsync(u1, user1Id, "Food", TransactionType.Expense);
        var salary1 = await AddCategoryAsync(u1, user1Id, "Salary", TransactionType.Income);
        var food2 = await AddCategoryAsync(u2, user2Id, "Food", TransactionType.Expense);

        // u1 sets Food budget 100.000 for both 11/2026 and 12/2026; u2 sets 100.000 for 12/2026
        Assert.Equal(HttpStatusCode.Redirect, (await SaveBudgetAsync(u1, food1.Id, 2026, 11, "100.000")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await SaveBudgetAsync(u1, food1.Id, 2026, 12, "100.000")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await SaveBudgetAsync(u2, food2.Id, 2026, 12, "100.000")).StatusCode);

        // Seed 11/2026 expense for u1 (80.000 -> Near) and 12/2026 expense for u2 (100.000 -> Exceeded)
        Assert.Equal(HttpStatusCode.Redirect, (await CreateTransactionAsync(u1, "/Transactions/CreateExpense", food1.Id, "80.000", "2026-11-15")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await CreateTransactionAsync(u2, "/Transactions/CreateExpense", food2.Id, "100.000", "2026-12-15")).StatusCode);

        // 1. u1 creates Expense 80.000 in 12/2026 -> receipt and /Budgets show Near (80%)
        using var expenseResp = await CreateTransactionAsync(u1, "/Transactions/CreateExpense", food1.Id, "80.000", "2026-12-15");
        Assert.Equal(HttpStatusCode.Redirect, expenseResp.StatusCode);
        var expenseLocation = expenseResp.Headers.Location!;
        var expenseId = int.Parse(expenseLocation.OriginalString.Split('/').Last());

        var receiptHtml = WebUtility.HtmlDecode(await u1.GetStringAsync(expenseLocation));
        Assert.Contains("Cảnh báo gần ngưỡng", receiptHtml);
        Assert.Contains("80%", receiptHtml);
        Assert.Contains("Xem ngân sách tháng 12/2026", receiptHtml);

        var decHtml = WebUtility.HtmlDecode(await u1.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("Cảnh báo ngân sách tháng 12/2026", decHtml);
        Assert.Contains("Cảnh báo gần ngưỡng", decHtml);
        Assert.Contains("80%", decHtml);

        // 2. u1 adds Income 500.000 in 12/2026 -> Food alert stays Near (80%), Income ignored
        Assert.Equal(HttpStatusCode.Redirect, (await CreateTransactionAsync(u1, "/Transactions/CreateIncome", salary1.Id, "500.000", "2026-12-16")).StatusCode);
        var afterIncomeHtml = WebUtility.HtmlDecode(await u1.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("Cảnh báo gần ngưỡng", afterIncomeHtml);
        Assert.DoesNotContain("Cảnh báo đạt hạn mức", afterIncomeHtml);
        Assert.DoesNotContain("Cảnh báo vượt hạn mức", afterIncomeHtml);

        // 3. u1 edits Expense from 80.000 down to 79.000 -> alert disappears
        Assert.Equal(HttpStatusCode.Redirect, (await EditExpenseAsync(u1, expenseId, food1.Id, "79.000", "2026-12-15")).StatusCode);
        var html79 = WebUtility.HtmlDecode(await u1.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.DoesNotContain("Cảnh báo ngân sách tháng 12/2026", html79);
        Assert.DoesNotContain("Cảnh báo gần ngưỡng", html79);
        Assert.DoesNotContain("Cảnh báo đạt hạn mức", html79);
        Assert.DoesNotContain("Cảnh báo vượt hạn mức", html79);
        Assert.Contains("79.000 ₫", html79);

        // 4. u1 edits Expense up to 100.000 -> exact 100% triggers Exceeded ("đạt hạn mức")
        Assert.Equal(HttpStatusCode.Redirect, (await EditExpenseAsync(u1, expenseId, food1.Id, "100.000", "2026-12-15")).StatusCode);
        var html100 = WebUtility.HtmlDecode(await u1.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("Cảnh báo đạt hạn mức", html100);
        Assert.Contains("100%", html100);
        Assert.Contains("max=\"100\" value=\"100\"", html100);

        // 5. u1 edits Expense up to 101.000 -> over 100% triggers Exceeded ("vượt hạn mức")
        Assert.Equal(HttpStatusCode.Redirect, (await EditExpenseAsync(u1, expenseId, food1.Id, "101.000", "2026-12-15")).StatusCode);
        var html101 = WebUtility.HtmlDecode(await u1.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("Cảnh báo vượt hạn mức", html101);
        Assert.Contains("101%", html101);
        Assert.Contains("1.000 ₫", html101);

        // 6. u1 deletes Expense -> alert disappears, spent returns to 0
        Assert.Equal(HttpStatusCode.Redirect, (await DeleteTransactionAsync(u1, expenseId)).StatusCode);
        var htmlAfterDelete = WebUtility.HtmlDecode(await u1.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.DoesNotContain("Cảnh báo ngân sách tháng 12/2026", htmlAfterDelete);
        Assert.DoesNotContain("Cảnh báo gần ngưỡng", htmlAfterDelete);
        Assert.DoesNotContain("Cảnh báo đạt hạn mức", htmlAfterDelete);
        Assert.DoesNotContain("Cảnh báo vượt hạn mức", htmlAfterDelete);
        Assert.Contains("Đã chi <strong>0 ₫</strong>", htmlAfterDelete);

        // 7. Month isolation: u1's 11/2026 still shows Near alert
        var novHtml = WebUtility.HtmlDecode(await u1.GetStringAsync("/Budgets?year=2026&month=11"));
        Assert.Contains("Cảnh báo ngân sách tháng 11/2026", novHtml);
        Assert.Contains("Cảnh báo gần ngưỡng", novHtml);

        // 8. User isolation: u2's 12/2026 still shows Exceeded ("đạt hạn mức")
        var u2DecHtml = WebUtility.HtmlDecode(await u2.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("Cảnh báo ngân sách tháng 12/2026", u2DecHtml);
        Assert.Contains("Cảnh báo đạt hạn mức", u2DecHtml);
    }

    [Fact]
    public async Task Alerts_NoBudgetSet_ShowsNoAlertEvenWithHighSpending()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_nobudget");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        using var created = await CreateTransactionAsync(client, "/Transactions/CreateExpense", food.Id, "500.000", "2026-12-10");
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

        var receiptHtml = WebUtility.HtmlDecode(await client.GetStringAsync(created.Headers.Location!));
        Assert.DoesNotContain("Cảnh báo gần ngưỡng", receiptHtml);
        Assert.DoesNotContain("Cảnh báo đạt hạn mức", receiptHtml);
        Assert.DoesNotContain("Cảnh báo vượt hạn mức", receiptHtml);

        var budgetsHtml = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.DoesNotContain("Cảnh báo ngân sách", budgetsHtml);
        Assert.Contains("Chưa đặt hạn mức", budgetsHtml);
        Assert.Contains("500.000 ₫", budgetsHtml);
    }

    [Fact]
    public async Task Alerts_HtmlEncodesCategoryNameInAlertBanner()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_xss");
        var xssCategory = await AddCategoryAsync(client, userId, "<b>Food</b>", TransactionType.Expense);

        Assert.Equal(HttpStatusCode.Redirect, (await SaveBudgetAsync(client, xssCategory.Id, 2026, 12, "100.000")).StatusCode);
        using var created = await CreateTransactionAsync(client, "/Transactions/CreateExpense", xssCategory.Id, "100.000", "2026-12-10");
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

        var rawBudgetsHtml = await client.GetStringAsync("/Budgets?year=2026&month=12");
        Assert.Contains("&lt;b&gt;Food&lt;/b&gt;", rawBudgetsHtml);
        Assert.DoesNotContain("<b>Food</b>", rawBudgetsHtml);

        var rawReceiptHtml = await client.GetStringAsync(created.Headers.Location!);
        Assert.Contains("&lt;b&gt;Food&lt;/b&gt;", rawReceiptHtml);
        Assert.DoesNotContain("<b>Food</b>", rawReceiptHtml);
    }

    [Fact]
    public async Task Alerts_ExtremeExpenseRatio_RendersAlertWithoutOverflow()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_extreme");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        Assert.Equal(HttpStatusCode.Redirect, (await SaveBudgetAsync(client, food.Id, 2026, 12, "1")).StatusCode);
        using var created = await CreateTransactionAsync(
            client, "/Transactions/CreateExpense", food.Id, "79228162514264337593543950335", "2026-12-31");
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

        using var receiptResp = await client.GetAsync(created.Headers.Location!);
        Assert.Equal(HttpStatusCode.OK, receiptResp.StatusCode);
        var receiptHtml = WebUtility.HtmlDecode(await receiptResp.Content.ReadAsStringAsync());
        Assert.Contains("Cảnh báo vượt hạn mức", receiptHtml);
        Assert.Contains("7922816251426433759354395033500%", receiptHtml);

        using var budgetsResp = await client.GetAsync("/Budgets?year=2026&month=12");
        Assert.Equal(HttpStatusCode.OK, budgetsResp.StatusCode);
        var budgetsHtml = WebUtility.HtmlDecode(await budgetsResp.Content.ReadAsStringAsync());
        Assert.Contains("Cảnh báo vượt hạn mức", budgetsHtml);
        Assert.Contains("7922816251426433759354395033500%", budgetsHtml);
    }

    private async Task<Category> AddCategoryAsync(HttpClient client, string userId, string name, TransactionType type)
    {
        using var response = await PostCreateCategoryAsync(client, name, type.ToString(), "bi-cup-hot", "#0B6B55");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var context = _database.CreateContext();
        return await context.Categories.SingleAsync(c => c.UserId == userId && c.Name == name);
    }

    private static async Task<HttpResponseMessage> SaveBudgetAsync(
        HttpClient client, int categoryId, int year, int month, string limitAmount)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Budgets");
        return await client.PostAsync("/Budgets/Save", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["CategoryId"] = categoryId.ToString(),
            ["Year"] = year.ToString(),
            ["Month"] = month.ToString(),
            ["LimitAmount"] = limitAmount
        }));
    }

    private static async Task<HttpResponseMessage> CreateTransactionAsync(
        HttpClient client, string path, int categoryId, string amount, string occurredOn)
    {
        var token = await GetAntiforgeryTokenAsync(client, path);
        return await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["CategoryId"] = categoryId.ToString(),
            ["Amount"] = amount,
            ["OccurredOn"] = occurredOn
        }));
    }

    private static async Task<HttpResponseMessage> EditExpenseAsync(
        HttpClient client, int id, int categoryId, string amount, string occurredOn)
    {
        var path = $"/Transactions/Edit/{id}";
        var token = await GetAntiforgeryTokenAsync(client, path);
        return await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["CategoryId"] = categoryId.ToString(),
            ["Amount"] = amount,
            ["OccurredOn"] = occurredOn
        }));
    }

    private static async Task<HttpResponseMessage> DeleteTransactionAsync(HttpClient client, int id)
    {
        var path = $"/Transactions/Delete/{id}";
        var token = await GetAntiforgeryTokenAsync(client, path);
        return await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["confirm"] = "true"
        }));
    }
}
