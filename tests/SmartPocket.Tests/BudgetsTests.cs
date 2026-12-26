using System.Net;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPocket.Web.Data;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Tests;

public class BudgetsTests : AuthenticatedWebTests
{
    private const string BudgetsPath = "/Budgets";
    private const string SavePath = "/Budgets/Save";

    [Fact]
    public async Task Progress_LargeExpenseWithSmallLimit_RendersWithoutOverflow()
    {
        using var client = CreateClient();
        var user = await RegisterAndSignInAsync(client, "student");
        var food = await AddCategoryAsync(client, user, "Food", TransactionType.Expense);
        using var saved = await PostSaveBudgetAsync(client, food.Id.ToString(), "2026", "12", "1");
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using var context = _database.CreateContext();
        context.Transactions.Add(Entry(food, new DateOnly(2026, 12, 31), decimal.MaxValue));
        await context.SaveChangesAsync();

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("7922816251426433759354395033500%", html);
        Assert.Contains("max=\"100\" value=\"100\"", html);
    }

    [Fact]
    public async Task Progress_WithoutLimit_ShowsSpendingAndInstructions()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);
        await using var context = _database.CreateContext();
        context.Transactions.Add(new Transaction
        {
            UserId = userId,
            CategoryId = food.Id,
            Type = TransactionType.Expense,
            Amount = 80000m,
            OccurredOn = new DateOnly(2026, 12, 31)
        });
        await context.SaveChangesAsync();

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("80.000 ₫", html);
        Assert.Contains("Chưa đặt hạn mức", html);
        Assert.DoesNotContain("<progress", html);
    }

    [Fact]
    public async Task Progress_UpdatesAfterExpensesAndIgnoresIncomeAndOtherUsers()
    {
        using var a = CreateClient();
        using var b = CreateClient();
        var userA = await RegisterAndSignInAsync(a, "studentA");
        var userB = await RegisterAndSignInAsync(b, "studentB");
        var food = await AddCategoryAsync(a, userA, "Food", TransactionType.Expense);
        var salary = await AddCategoryAsync(a, userA, "Salary", TransactionType.Income);
        var other = await AddCategoryAsync(b, userB, "Private", TransactionType.Expense);
        using var budget = await PostSaveBudgetAsync(a, food.Id.ToString(), "2026", "12", "1.000.000");
        Assert.Equal(HttpStatusCode.Redirect, budget.StatusCode);

        await using var context = _database.CreateContext();
        context.Transactions.AddRange(
            Entry(food, new DateOnly(2026, 12, 1), 300000m),
            Entry(food, new DateOnly(2026, 12, 31), 500000m),
            Entry(food, new DateOnly(2026, 11, 30), 25000m),
            Entry(food, new DateOnly(2027, 1, 1), 35000m),
            Entry(salary, new DateOnly(2026, 12, 15), 100000m),
            Entry(other, new DateOnly(2026, 12, 31), 900000m));
        await context.SaveChangesAsync();

        const string path = "/Budgets?year=2026&month=12";
        var html = WebUtility.HtmlDecode(await a.GetStringAsync(path + "&userId=" + userB));
        Assert.Contains("800.000 ₫", html);
        Assert.Contains("200.000 ₫", html);
        Assert.Contains("80%", html);
        Assert.DoesNotContain("Salary", html);
        Assert.DoesNotContain("Private", html);
        Assert.DoesNotContain("900.000 ₫", html);

        const string expensePath = "/Transactions/CreateExpense";
        using var expense = await a.PostAsync(expensePath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(a, expensePath),
            ["CategoryId"] = food.Id.ToString(),
            ["Amount"] = "400.000",
            ["OccurredOn"] = "2026-12-24"
        }));
        Assert.Equal(HttpStatusCode.Redirect, expense.StatusCode);
        var refreshed = WebUtility.HtmlDecode(await a.GetStringAsync(path));
        Assert.Contains("1.200.000 ₫", refreshed);
        Assert.Contains("Vượt hạn mức", refreshed);
        Assert.Contains("200.000 ₫", refreshed);
        Assert.Contains("120%", refreshed);
        Assert.Contains("max=\"100\" value=\"100\"", refreshed);
        var otherPage = WebUtility.HtmlDecode(await b.GetStringAsync(path));
        Assert.Contains("900.000 ₫", otherPage);
        Assert.DoesNotContain("Food", otherPage);
    }

    [Theory]
    [InlineData(0, 1000000, 0, false)]
    [InlineData(800000, 200000, 80, false)]
    [InlineData(1000000, 0, 100, false)]
    [InlineData(1200000, -200000, 120, true)]
    public void Progress_ComputesRemainingAndActualPercentage(int spent, int remaining, int percent, bool exceeded)
    {
        var item = new BudgetProgressItemDto(1, "Food", "", "", 1000000m, spent);
        Assert.True(item.HasBudget);
        Assert.Equal((decimal)remaining, item.RemainingAmount);
        Assert.Equal((decimal)percent, item.UtilizationPercent);
        Assert.Equal(exceeded, item.IsExceeded);
    }

    [Theory]
    [InlineData(2028, 2, 29)]
    [InlineData(9999, 12, 31)]
    public async Task Progress_IncludesLastDayAndUnspentCategories(int year, int month, int day)
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);
        var travel = await AddCategoryAsync(client, userId, "Travel", TransactionType.Expense);
        await using var context = _database.CreateContext();
        context.Transactions.Add(Entry(food, new DateOnly(year, month, day), 45000m));
        await context.SaveChangesAsync();
        var service = new BudgetService(context, new CategoryService(context));
        var progress = await service.GetMonthlyProgressAsync(userId, year, month);
        Assert.Equal(2, progress.Count);
        var spent = progress.Single(item => item.CategoryId == food.Id);
        Assert.Equal(45000m, spent.SpentAmount);
        Assert.False(spent.HasBudget);
        Assert.Null(spent.LimitAmount);
        Assert.Null(spent.RemainingAmount);
        Assert.Null(spent.UtilizationPercent);
        Assert.False(spent.IsExceeded);
        Assert.Equal(0m, progress.Single(item => item.CategoryId == travel.Id).SpentAmount);
    }

    private static Transaction Entry(Category category, DateOnly date, decimal amount) => new()
    {
        CategoryId = category.Id,
        UserId = category.UserId,
        Type = category.Type,
        OccurredOn = date,
        Amount = amount
    };

    [Fact]
    public async Task Budgets_AnonymousVisitor_RedirectsToLogin()
    {
        using var guest = CreateClient();

        using var getResponse = await guest.GetAsync(BudgetsPath);
        Assert.Equal(HttpStatusCode.Redirect, getResponse.StatusCode);
        Assert.Equal("/Account/Login", new Uri(guest.BaseAddress!, getResponse.Headers.Location!).AbsolutePath);

        using var postResponse = await guest.PostAsync(SavePath, new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["CategoryId"] = "1",
                ["Year"] = "2026",
                ["Month"] = "12",
                ["LimitAmount"] = "1.000.000"
            }));
        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);
        Assert.Equal("/Account/Login", new Uri(guest.BaseAddress!, postResponse.Headers.Location!).AbsolutePath);
    }

    [Fact]
    public async Task SaveBudget_CreateThenUpdateSameCategoryAndMonth_UpdatesSingleRecordAndPersistsAfterReload()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_u1");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        using var createResponse = await PostSaveBudgetAsync(client, food.Id.ToString(), "2026", "12", "1.000.000");
        Assert.Equal(HttpStatusCode.Redirect, createResponse.StatusCode);
        Assert.Equal("/Budgets?year=2026&month=12", new Uri(client.BaseAddress!, createResponse.Headers.Location!).PathAndQuery);

        var htmlAfterCreate = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("Đã lưu hạn mức chi cho tháng 12/2026.", htmlAfterCreate);
        Assert.Contains("1.000.000 ₫", htmlAfterCreate);

        using var updateResponse = await PostSaveBudgetAsync(client, food.Id.ToString(), "2026", "12", "1.200.000");
        Assert.Equal(HttpStatusCode.Redirect, updateResponse.StatusCode);
        Assert.Equal("/Budgets?year=2026&month=12", new Uri(client.BaseAddress!, updateResponse.Headers.Location!).PathAndQuery);

        var htmlAfterUpdate = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("Đã cập nhật hạn mức chi cho tháng 12/2026.", htmlAfterUpdate);
        Assert.Contains("1.200.000 ₫", htmlAfterUpdate);

        // Simulate F5 reload
        var htmlAfterReload = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("Food", htmlAfterReload);
        Assert.Contains("1.200.000 ₫", htmlAfterReload);
        Assert.DoesNotContain("1.000.000 ₫", htmlAfterReload);

        await using var context = _database.CreateContext();
        var budgets = await context.Budgets
            .Where(b => b.UserId == userId && b.CategoryId == food.Id)
            .ToListAsync();
        var single = Assert.Single(budgets);
        Assert.Equal(new DateOnly(2026, 12, 1), single.MonthStart);
        Assert.Equal(1_200_000m, single.LimitAmount);
        Assert.Equal(TransactionType.Expense, single.CategoryType);
    }

    [Fact]
    public async Task SaveBudget_DifferentMonthsAndCategories_KeepSeparateBudgets()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_multi");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);
        var transport = await AddCategoryAsync(client, userId, "Transport", TransactionType.Expense);

        using var r1 = await PostSaveBudgetAsync(client, food.Id.ToString(), "2026", "11", "800.000");
        using var r2 = await PostSaveBudgetAsync(client, food.Id.ToString(), "2026", "12", "1.000.000");
        using var r3 = await PostSaveBudgetAsync(client, transport.Id.ToString(), "2026", "12", "300.000");

        Assert.Equal(HttpStatusCode.Redirect, r1.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, r2.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, r3.StatusCode);

        var decHtml = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("Food", decHtml);
        Assert.Contains("1.000.000 ₫", decHtml);
        Assert.Contains("Transport", decHtml);
        Assert.Contains("300.000 ₫", decHtml);
        Assert.Contains("1.300.000 ₫", decHtml);
        Assert.DoesNotContain("800.000 ₫", decHtml);

        var novHtml = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=2026&month=11"));
        Assert.Contains("800.000 ₫", novHtml);
        Assert.DoesNotContain("300.000 ₫", novHtml);
        var novListStart = novHtml.IndexOf("class=\"budgets-list\"", StringComparison.Ordinal);
        Assert.True(novListStart >= 0, "Expected November budgets list to render.");
        var novListSection = novHtml[novListStart..];
        Assert.Contains("Food", novListSection);
        // US07 lists every expense category, even when its limit belongs to another month.
        Assert.Contains("Transport", novListSection);
        Assert.Contains("Chưa đặt hạn mức", novListSection);
        Assert.Contains("1 danh mục đã đặt hạn mức", novHtml);
        Assert.DoesNotContain("300.000 ₫", novListSection);

        await using var context = _database.CreateContext();
        Assert.Equal(3, await context.Budgets.CountAsync(b => b.UserId == userId));
    }

    [Fact]
    public async Task SaveBudget_TwoCategoriesSumExceedingDecimalMaxValue_RendersExactTotalAndAllowsReloadAndEdit()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_overflow");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);
        var travel = await AddCategoryAsync(client, userId, "Travel", TransactionType.Expense);

        using var createFood = await PostSaveBudgetAsync(client, food.Id.ToString(), "2026", "12", "1.000.000");
        Assert.Equal(HttpStatusCode.Redirect, createFood.StatusCode);

        using var updateFood = await PostSaveBudgetAsync(client, food.Id.ToString(), "2026", "12", "1.200.000");
        Assert.Equal(HttpStatusCode.Redirect, updateFood.StatusCode);

        using var createTravel = await PostSaveBudgetAsync(
            client, travel.Id.ToString(), "2026", "12", "79228162514264337593543950335");
        Assert.Equal(HttpStatusCode.Redirect, createTravel.StatusCode);

        // GET immediately after POST returns 200 with exact total (no decimal overflow)
        using var getResponse = await client.GetAsync("/Budgets?year=2026&month=12");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var html = WebUtility.HtmlDecode(await getResponse.Content.ReadAsStringAsync());
        Assert.Contains("1.200.000 ₫", html);
        Assert.Contains("79.228.162.514.264.337.593.543.950.335 ₫", html);
        Assert.Contains("79.228.162.514.264.337.593.545.150.335 ₫", html);

        // F5 reload returns 200 with the same exact total
        using var reloadResponse = await client.GetAsync("/Budgets?year=2026&month=12");
        Assert.Equal(HttpStatusCode.OK, reloadResponse.StatusCode);
        var reloadHtml = WebUtility.HtmlDecode(await reloadResponse.Content.ReadAsStringAsync());
        Assert.Contains("79.228.162.514.264.337.593.545.150.335 ₫", reloadHtml);

        // User can still open edit form and update the large budget
        using var editGet = await client.GetAsync($"/Budgets?year=2026&month=12&editCategoryId={travel.Id}");
        Assert.Equal(HttpStatusCode.OK, editGet.StatusCode);

        using var updateTravel = await PostSaveBudgetAsync(client, travel.Id.ToString(), "2026", "12", "2.000.000");
        Assert.Equal(HttpStatusCode.Redirect, updateTravel.StatusCode);
        var afterEditHtml = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("3.200.000 ₫", afterEditHtml);
    }

    [Fact]
    public void FormatExactSum_HandlesEmptyFractionalAndOverflowWithoutRounding()
    {
        Assert.Equal("0", VndAmountParser.FormatExactSum([]));
        Assert.Equal(
            "79.228.162.514.264.337.593.544.950.335,5",
            VndAmountParser.FormatExactSum([1_000_000.50m, decimal.MaxValue]));
        Assert.Equal(
            "158.456.325.028.528.675.187.087.900.670",
            VndAmountParser.FormatExactSum([decimal.MaxValue, decimal.MaxValue]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("-50000")]
    [InlineData("abc")]
    [InlineData("12.34")]
    [InlineData("1..000")]
    public async Task SaveBudget_InvalidLimitAmounts_RejectedWithoutPersisting(string invalidAmount)
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_invalid");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        using var response = await PostSaveBudgetAsync(client, food.Id.ToString(), "2026", "12", invalidAmount);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("field-validation-error", html);

        await using var context = _database.CreateContext();
        Assert.Empty(await context.Budgets.Where(b => b.UserId == userId).ToListAsync());
    }

    [Theory]
    [InlineData("CategoryId")]
    [InlineData("Year")]
    [InlineData("Month")]
    [InlineData("LimitAmount")]
    public async Task SaveBudget_OmittedRequiredFields_RejectedWithoutPersisting(string omittedField)
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_missing");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);
        var token = await GetAntiforgeryTokenAsync(client, BudgetsPath);

        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["CategoryId"] = food.Id.ToString(),
            ["Year"] = "2026",
            ["Month"] = "12",
            ["LimitAmount"] = "1.000.000"
        };
        fields.Remove(omittedField);

        using var response = await client.PostAsync(SavePath, new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("field-validation-error", html);

        await using var context = _database.CreateContext();
        Assert.Empty(await context.Budgets.Where(b => b.UserId == userId).ToListAsync());
    }

    [Theory]
    [InlineData("2026", "0")]
    [InlineData("2026", "13")]
    [InlineData("0", "12")]
    [InlineData("10000", "12")]
    public async Task SaveBudget_OutOfRangePeriod_RejectedWithoutPersisting(string year, string month)
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_range");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        using var response = await PostSaveBudgetAsync(client, food.Id.ToString(), year, month, "500.000");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("field-validation-error", html);

        await using var context = _database.CreateContext();
        Assert.Empty(await context.Budgets.Where(b => b.UserId == userId).ToListAsync());
    }

    [Fact]
    public async Task SaveBudget_ForeignOrIncomeCategoryAndUserTampering_RejectedAndIsolated()
    {
        using var clientA = CreateClient();
        using var clientB = CreateClient();
        var userA = await RegisterAndSignInAsync(clientA, "student_a");
        var userB = await RegisterAndSignInAsync(clientB, "student_b");

        var foodA = await AddCategoryAsync(clientA, userA, "FoodA", TransactionType.Expense);
        var salaryA = await AddCategoryAsync(clientA, userA, "SalaryA", TransactionType.Income);
        var foodB = await AddCategoryAsync(clientB, userB, "FoodB", TransactionType.Expense);

        // u2 creates a legitimate budget for isolation check
        using var createB = await PostSaveBudgetAsync(clientB, foodB.Id.ToString(), "2026", "12", "2.000.000");
        Assert.Equal(HttpStatusCode.Redirect, createB.StatusCode);

        // u1 tries foreign category, own Income category, and nonexistent category + tampered payload
        foreach (var badCategoryId in new[] { foodB.Id, salaryA.Id, 99999 })
        {
            using var badResponse = await PostSaveBudgetAsync(
                clientA,
                badCategoryId.ToString(),
                "2026",
                "12",
                "500.000",
                new Dictionary<string, string>
                {
                    ["UserId"] = userB,
                    ["CategoryType"] = nameof(TransactionType.Income)
                });
            Assert.Equal(HttpStatusCode.OK, badResponse.StatusCode);
            var badHtml = WebUtility.HtmlDecode(await badResponse.Content.ReadAsStringAsync());
            Assert.Contains("Danh mục chi không hợp lệ.", badHtml);
        }

        // u1 posts valid category with tampered UserId -> still saved under u1 only
        using var okA = await PostSaveBudgetAsync(
            clientA,
            foodA.Id.ToString(),
            "2026",
            "12",
            "750.000",
            new Dictionary<string, string> { ["UserId"] = userB });
        Assert.Equal(HttpStatusCode.Redirect, okA.StatusCode);

        var htmlA = WebUtility.HtmlDecode(await clientA.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("FoodA", htmlA);
        Assert.Contains("750.000 ₫", htmlA);
        Assert.DoesNotContain("FoodB", htmlA);
        Assert.DoesNotContain("2.000.000 ₫", htmlA);

        var htmlB = WebUtility.HtmlDecode(await clientB.GetStringAsync("/Budgets?year=2026&month=12"));
        Assert.Contains("FoodB", htmlB);
        Assert.Contains("2.000.000 ₫", htmlB);
        Assert.DoesNotContain("FoodA", htmlB);
        Assert.DoesNotContain("750.000 ₫", htmlB);

        await using var context = _database.CreateContext();
        Assert.Single(await context.Budgets.Where(b => b.UserId == userA).ToListAsync());
        Assert.Single(await context.Budgets.Where(b => b.UserId == userB).ToListAsync());
    }

    [Fact]
    public async Task SaveBudget_WithoutAntiforgeryToken_ReturnsBadRequest()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_csrf");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        using var response = await client.PostAsync(SavePath, new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["CategoryId"] = food.Id.ToString(),
                ["Year"] = "2026",
                ["Month"] = "12",
                ["LimitAmount"] = "500.000"
            }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var context = _database.CreateContext();
        Assert.Empty(await context.Budgets.Where(b => b.UserId == userId).ToListAsync());
    }

    [Fact]
    public async Task SaveBudget_BoundaryMonthsDecember9999AndLeapFebruary_PersistWithoutError()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_bounds");
        var food = await AddCategoryAsync(client, userId, "Food", TransactionType.Expense);

        using var dec9999 = await PostSaveBudgetAsync(client, food.Id.ToString(), "9999", "12", "1.500.000");
        Assert.Equal(HttpStatusCode.Redirect, dec9999.StatusCode);

        var dec9999Html = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=9999&month=12"));
        Assert.Contains("1.500.000 ₫", dec9999Html);
        Assert.Contains("aria-disabled=\"true\"", dec9999Html);

        using var feb2028 = await PostSaveBudgetAsync(client, food.Id.ToString(), "2028", "2", "900.000");
        Assert.Equal(HttpStatusCode.Redirect, feb2028.StatusCode);

        var feb2028Html = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=2028&month=2"));
        Assert.Contains("900.000 ₫", feb2028Html);

        var jan0001Html = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=1&month=1"));
        Assert.Contains("Tháng 01/0001", jan0001Html);
        Assert.Contains("aria-disabled=\"true\"", jan0001Html);

        var invalidPeriodHtml = WebUtility.HtmlDecode(await client.GetStringAsync("/Budgets?year=abc&month=99"));
        Assert.Contains("Tháng hoặc năm không hợp lệ. Đang hiển thị tháng hiện tại.", invalidPeriodHtml);
    }

    [Fact]
    public async Task Budgets_EncodesCategoryNames_AndEditLinkOnlyPreFillsOwnedBudget()
    {
        using var clientA = CreateClient();
        using var clientB = CreateClient();
        var userA = await RegisterAndSignInAsync(clientA, "student_xss_a");
        var userB = await RegisterAndSignInAsync(clientB, "student_xss_b");

        var xssCategory = await AddCategoryAsync(clientA, userA, "<b>Food</b>", TransactionType.Expense);
        var foreignCategory = await AddCategoryAsync(clientB, userB, "SecretB", TransactionType.Expense);

        using var saveA = await PostSaveBudgetAsync(clientA, xssCategory.Id.ToString(), "2026", "12", "1.100.000");
        using var saveB = await PostSaveBudgetAsync(clientB, foreignCategory.Id.ToString(), "2026", "12", "9.999.999");
        Assert.Equal(HttpStatusCode.Redirect, saveA.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, saveB.StatusCode);

        var rawHtml = await clientA.GetStringAsync($"/Budgets?year=2026&month=12&editCategoryId={xssCategory.Id}");
        Assert.Contains("&lt;b&gt;Food&lt;/b&gt;", rawHtml);
        Assert.DoesNotContain("<b>Food</b>", rawHtml);
        Assert.Contains("value=\"1.100.000\"", rawHtml);
        Assert.Contains("Cập nhật hạn mức chi", WebUtility.HtmlDecode(rawHtml));

        var foreignEditHtml = WebUtility.HtmlDecode(
            await clientA.GetStringAsync($"/Budgets?year=2026&month=12&editCategoryId={foreignCategory.Id}"));
        Assert.DoesNotContain("SecretB", foreignEditHtml);
        Assert.DoesNotContain("9.999.999", foreignEditHtml);
        Assert.DoesNotContain("Cập nhật hạn mức chi", foreignEditHtml);
    }

    [Fact]
    public async Task AddBudgetsMigration_UpgradesFromAddTransactionsAndEnforcesSqliteConstraints()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"smartpocket-budget-mig-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var dbPath = Path.Combine(tempDir, "upgrade.db");
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            ForeignKeys = true
        }.ToString();

        try
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(connectionString)
                .Options;

            var user1Id = Guid.NewGuid().ToString();
            var user2Id = Guid.NewGuid().ToString();
            int expenseCatId;
            int incomeCatId;
            int foreignExpenseCatId;

            // Step 1: Migrate only up to AddTransactions and seed existing rows
            await using (var context = new ApplicationDbContext(options))
            {
                var migrator = context.Database.GetService<IMigrator>();
                await migrator.MigrateAsync("20261226020657_AddTransactions");

                context.Users.AddRange(
                    new ApplicationUser { Id = user1Id, UserName = "mig_u1", NormalizedUserName = "MIG_U1" },
                    new ApplicationUser { Id = user2Id, UserName = "mig_u2", NormalizedUserName = "MIG_U2" });

                var expenseCat = new Category
                {
                    UserId = user1Id,
                    Name = "Food",
                    NormalizedName = "FOOD",
                    Type = TransactionType.Expense,
                    Icon = "bi-cup-hot",
                    Color = "#0B6B55"
                };
                var incomeCat = new Category
                {
                    UserId = user1Id,
                    Name = "Salary",
                    NormalizedName = "SALARY",
                    Type = TransactionType.Income,
                    Icon = "bi-wallet2",
                    Color = "#0B6B55"
                };
                var foreignCat = new Category
                {
                    UserId = user2Id,
                    Name = "Food",
                    NormalizedName = "FOOD",
                    Type = TransactionType.Expense,
                    Icon = "bi-cup-hot",
                    Color = "#0B6B55"
                };

                context.Categories.AddRange(expenseCat, incomeCat, foreignCat);
                await context.SaveChangesAsync();

                expenseCatId = expenseCat.Id;
                incomeCatId = incomeCat.Id;
                foreignExpenseCatId = foreignCat.Id;

                context.Transactions.Add(new Transaction
                {
                    UserId = user1Id,
                    CategoryId = expenseCatId,
                    Type = TransactionType.Expense,
                    Amount = 45000m,
                    OccurredOn = new DateOnly(2026, 12, 10),
                    Note = "Pre-upgrade transaction"
                });
                await context.SaveChangesAsync();
            }

            // Step 2: Apply latest migration (AddBudgets) and verify existing data survived
            await using (var context = new ApplicationDbContext(options))
            {
                await context.Database.MigrateAsync();

                var applied = (await context.Database.GetAppliedMigrationsAsync()).ToList();
                Assert.Contains(applied, m => m.EndsWith("_AddBudgets", StringComparison.Ordinal));
                Assert.Single(await context.Transactions.Where(t => t.Note == "Pre-upgrade transaction").ToListAsync());

                // Valid budget insert works
                context.Budgets.Add(new Budget
                {
                    UserId = user1Id,
                    CategoryId = expenseCatId,
                    CategoryType = TransactionType.Expense,
                    MonthStart = new DateOnly(2026, 12, 1),
                    LimitAmount = 1_000_000m
                });
                await context.SaveChangesAsync();
            }

            // Step 3: Verify SQLite rejects invalid rows at the database layer
            await using (var conn = new SqliteConnection(connectionString))
            {
                await conn.OpenAsync();

                // Duplicate (UserId, CategoryId, MonthStart)
                await Assert.ThrowsAsync<SqliteException>(() =>
                    ExecAsync(conn,
                        "INSERT INTO Budgets (UserId, CategoryId, CategoryType, MonthStart, LimitAmount) VALUES ($u, $c, 'Expense', '2026-12-01', '500000')",
                        ("$u", user1Id), ("$c", expenseCatId)));

                // LimitAmount <= 0
                await Assert.ThrowsAsync<SqliteException>(() =>
                    ExecAsync(conn,
                        "INSERT INTO Budgets (UserId, CategoryId, CategoryType, MonthStart, LimitAmount) VALUES ($u, $c, 'Expense', '2026-11-01', '0')",
                        ("$u", user1Id), ("$c", expenseCatId)));
                await Assert.ThrowsAsync<SqliteException>(() =>
                    ExecAsync(conn,
                        "INSERT INTO Budgets (UserId, CategoryId, CategoryType, MonthStart, LimitAmount) VALUES ($u, $c, 'Expense', '2026-11-01', '-100')",
                        ("$u", user1Id), ("$c", expenseCatId)));

                // MonthStart day != '01'
                await Assert.ThrowsAsync<SqliteException>(() =>
                    ExecAsync(conn,
                        "INSERT INTO Budgets (UserId, CategoryId, CategoryType, MonthStart, LimitAmount) VALUES ($u, $c, 'Expense', '2026-11-15', '500000')",
                        ("$u", user1Id), ("$c", expenseCatId)));

                // CategoryType != 'Expense'
                await Assert.ThrowsAsync<SqliteException>(() =>
                    ExecAsync(conn,
                        "INSERT INTO Budgets (UserId, CategoryId, CategoryType, MonthStart, LimitAmount) VALUES ($u, $c, 'Income', '2026-11-01', '500000')",
                        ("$u", user1Id), ("$c", incomeCatId)));

                // Composite FK rejects Income category even if CategoryType claims 'Expense'
                await Assert.ThrowsAsync<SqliteException>(() =>
                    ExecAsync(conn,
                        "INSERT INTO Budgets (UserId, CategoryId, CategoryType, MonthStart, LimitAmount) VALUES ($u, $c, 'Expense', '2026-11-01', '500000')",
                        ("$u", user1Id), ("$c", incomeCatId)));

                // Composite FK rejects wrong owner category
                await Assert.ThrowsAsync<SqliteException>(() =>
                    ExecAsync(conn,
                        "INSERT INTO Budgets (UserId, CategoryId, CategoryType, MonthStart, LimitAmount) VALUES ($u, $c, 'Expense', '2026-11-01', '500000')",
                        ("$u", user1Id), ("$c", foreignExpenseCatId)));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private async Task<Category> AddCategoryAsync(HttpClient client, string userId, string name, TransactionType type)
    {
        using var response = await PostCreateCategoryAsync(client, name, type.ToString(), "bi-cup-hot", "#0B6B55");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var context = _database.CreateContext();
        return await context.Categories.SingleAsync(c => c.UserId == userId && c.Name == name);
    }

    private static async Task<HttpResponseMessage> PostSaveBudgetAsync(
        HttpClient client,
        string categoryId,
        string year,
        string month,
        string limitAmount,
        Dictionary<string, string>? extraFields = null)
    {
        var token = await GetAntiforgeryTokenAsync(client, BudgetsPath);
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["CategoryId"] = categoryId,
            ["Year"] = year,
            ["Month"] = month,
            ["LimitAmount"] = limitAmount
        };

        if (extraFields is not null)
        {
            foreach (var (key, value) in extraFields)
            {
                fields[key] = value;
            }
        }

        return await client.PostAsync(SavePath, new FormUrlEncodedContent(fields));
    }

    private static async Task ExecAsync(SqliteConnection conn, string sql, params (string Name, object Value)[] parameters)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            cmd.Parameters.AddWithValue(name, value);
        }

        await cmd.ExecuteNonQueryAsync();
    }
}
