using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging;
using SmartPocket.Tests.Data;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Tests;

public class CategoriesTests : IAsyncLifetime
{
    private SqliteTestDatabase _database = null!;
    private WebApplicationFactory<Program> _app = null!;

    public async Task InitializeAsync()
    {
        _database = await SqliteTestDatabase.CreateTempFileAsync();
        _app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", _database.ConnectionString);
            builder.ConfigureLogging(logging => logging.ClearProviders());
        });
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        await _database.DisposeAsync();
    }

    private HttpClient CreateClient() => _app.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string path)
    {
        var html = await client.GetStringAsync(path);
        var match = Regex.Match(html, """name="__RequestVerificationToken"[^>]*value="([^"]+)""");
        Assert.True(match.Success, $"Missing antiforgery token on {path}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static string ExtractSelectHtml(string html, string selectId)
    {
        var match = Regex.Match(
            html,
            $@"<select[^>]*id=""{Regex.Escape(selectId)}""[^>]*>(.*?)</select>",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);
        Assert.True(match.Success, $"Missing select element '{selectId}'.");
        return match.Groups[1].Value;
    }

    private async Task<string> RegisterAndSignInAsync(HttpClient client, string userName)
    {
        var password = Guid.NewGuid().ToString("N") + "Aa1!";
        var token = await GetAntiforgeryTokenAsync(client, "/Account/Register");
        using var response = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["UserName"] = userName,
                ["Password"] = password,
                ["ConfirmPassword"] = password
            }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        await using var context = _database.CreateContext();
        return await context.Users
            .Where(u => u.UserName == userName)
            .Select(u => u.Id)
            .SingleAsync();
    }

    private static async Task<HttpResponseMessage> PostCreateCategoryAsync(
        HttpClient client,
        string name,
        string type,
        string icon,
        string color,
        Dictionary<string, string>? extraFields = null)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Categories");
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Name"] = name,
            ["Type"] = type,
            ["Icon"] = icon,
            ["Color"] = color
        };

        if (extraFields is not null)
        {
            foreach (var (key, value) in extraFields)
            {
                fields[key] = value;
            }
        }

        return await client.PostAsync("/Categories/Create", new FormUrlEncodedContent(fields));
    }

    [Fact]
    public async Task CreateCategory_ValidExpensePreset_PersistsAndAppearsInExpenseDropdownAfterReload()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student_u1");

        using var createResponse = await PostCreateCategoryAsync(
            client, "Food", nameof(TransactionType.Expense), "bi-cup-hot", "#0b6b55");

        Assert.Equal(HttpStatusCode.Redirect, createResponse.StatusCode);
        Assert.Equal("/Categories", createResponse.Headers.Location?.OriginalString);

        var reloadedHtml = WebUtility.HtmlDecode(await client.GetStringAsync("/Categories"));
        Assert.Contains("Đã tạo danh mục \"Food\"", reloadedHtml);

        var expenseSelect = ExtractSelectHtml(reloadedHtml, "expense-category-select");
        var incomeSelect = ExtractSelectHtml(reloadedHtml, "income-category-select");
        Assert.Contains("Food", expenseSelect);
        Assert.DoesNotContain("Food", incomeSelect);

        await using var context = _database.CreateContext();
        var stored = await context.Categories.SingleAsync();
        Assert.Equal(userId, stored.UserId);
        Assert.Equal("Food", stored.Name);
        Assert.Equal("FOOD", stored.NormalizedName);
        Assert.Equal(TransactionType.Expense, stored.Type);
        Assert.Equal("bi-cup-hot", stored.Icon);
        Assert.Equal("#0B6B55", stored.Color);
    }

    [Fact]
    public async Task CreateCategory_IncomeAndExpense_AreStrictlySeparatedInDropdowns()
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student_sep");

        using var expensePost = await PostCreateCategoryAsync(
            client, "Ăn uống", nameof(TransactionType.Expense), "bi-cup-hot", "#B42337");
        using var incomePost = await PostCreateCategoryAsync(
            client, "Lương", nameof(TransactionType.Income), "bi-cash-stack", "#08734D");
        Assert.Equal(HttpStatusCode.Redirect, expensePost.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, incomePost.StatusCode);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/Categories"));
        var expenseSelect = ExtractSelectHtml(html, "expense-category-select");
        var incomeSelect = ExtractSelectHtml(html, "income-category-select");
        Assert.Contains("Ăn uống", expenseSelect);
        Assert.DoesNotContain("Lương", expenseSelect);
        Assert.Contains("Lương", incomeSelect);
        Assert.DoesNotContain("Ăn uống", incomeSelect);

        var expenseOptions = await client.GetFromJsonAsync<List<CategoryOptionDto>>("/Categories/Options?type=Expense");
        var incomeOptions = await client.GetFromJsonAsync<List<CategoryOptionDto>>("/Categories/Options?type=Income");
        Assert.NotNull(expenseOptions);
        Assert.NotNull(incomeOptions);
        Assert.Single(expenseOptions);
        Assert.Equal("Ăn uống", expenseOptions[0].Name);
        Assert.Single(incomeOptions);
        Assert.Equal("Lương", incomeOptions[0].Name);
    }

    [Fact]
    public async Task CreateCategory_DuplicateNameSameUserAndType_RejectsCaseInsensitiveAndVietnamese()
    {
        using var u1 = CreateClient();
        using var u2 = CreateClient();
        await RegisterAndSignInAsync(u1, "dup_u1");
        await RegisterAndSignInAsync(u2, "dup_u2");

        Assert.Equal(HttpStatusCode.Redirect, (await PostCreateCategoryAsync(
            u1, "Food", nameof(TransactionType.Expense), "bi-cup-hot", "#0B6B55")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await PostCreateCategoryAsync(
            u1, "Ăn uống", nameof(TransactionType.Expense), "bi-cup-hot", "#0B6B55")).StatusCode);

        foreach (var duplicate in new[] { "food", "  FOOD  ", "ăn uống" })
        {
            using var response = await PostCreateCategoryAsync(
                u1, duplicate, nameof(TransactionType.Expense), "bi-cup-hot", "#0B6B55");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Contains("Danh mục này đã tồn tại", body);
        }

        // Same name allowed for a different transaction type on the same user
        Assert.Equal(HttpStatusCode.Redirect, (await PostCreateCategoryAsync(
            u1, "Food", nameof(TransactionType.Income), "bi-cash-stack", "#08734D")).StatusCode);

        // Same name and type allowed for another user
        Assert.Equal(HttpStatusCode.Redirect, (await PostCreateCategoryAsync(
            u2, "Food", nameof(TransactionType.Expense), "bi-cup-hot", "#0B6B55")).StatusCode);

        await using var context = _database.CreateContext();
        Assert.Equal(4, await context.Categories.CountAsync());
    }

    [Theory]
    [InlineData("", "Expense", "bi-cup-hot", "#0B6B55")]
    [InlineData("   ", "Expense", "bi-cup-hot", "#0B6B55")]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901", "Expense", "bi-cup-hot", "#0B6B55")]
    [InlineData("Food", "Expense", "bi-unknown-icon", "#0B6B55")]
    [InlineData("Food", "Expense", "bi-cup-hot", "#123456")]
    [InlineData("Food", "999", "bi-cup-hot", "#0B6B55")]
    public async Task CreateCategory_InvalidInputOrOutsidePreset_IsRejectedWithoutWritingDb(
        string name,
        string type,
        string icon,
        string color)
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "invalid_u1");

        using var response = await PostCreateCategoryAsync(client, name, type, icon, color);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var context = _database.CreateContext();
        Assert.Empty(await context.Categories.ToListAsync());
    }

    [Theory]
    [InlineData("Type", "Vui lòng chọn loại danh mục.")]
    [InlineData("Icon", "Vui lòng chọn biểu tượng.")]
    [InlineData("Color", "Vui lòng chọn màu sắc.")]
    public async Task CreateCategory_MissingRequiredFormField_ReturnsValidationErrorWithoutWritingDb(
        string missingField,
        string expectedMessage)
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "missing_field_u1");

        var token = await GetAntiforgeryTokenAsync(client, "/Categories");
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Name"] = "Food",
            ["Type"] = nameof(TransactionType.Expense),
            ["Icon"] = "bi-cup-hot",
            ["Color"] = "#0B6B55"
        };
        Assert.True(fields.Remove(missingField));

        using var response = await client.PostAsync("/Categories/Create", new FormUrlEncodedContent(fields));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains(expectedMessage, html);

        await using var context = _database.CreateContext();
        Assert.Empty(await context.Categories.ToListAsync());
    }

    [Fact]
    public async Task Categories_TwoUsersIsolation_RejectsCrossUserDetailsAndIgnoresTamperedUserId()
    {
        using var u1 = CreateClient();
        using var u2 = CreateClient();
        var u1Id = await RegisterAndSignInAsync(u1, "iso_u1");
        var u2Id = await RegisterAndSignInAsync(u2, "iso_u2");

        Assert.Equal(HttpStatusCode.Redirect, (await PostCreateCategoryAsync(
            u2, "Bí mật U2", nameof(TransactionType.Expense), "bi-tag", "#49625C")).StatusCode);

        int u2CategoryId;
        await using (var context = _database.CreateContext())
        {
            u2CategoryId = await context.Categories
                .Where(c => c.UserId == u2Id)
                .Select(c => c.Id)
                .SingleAsync();
        }

        // u1 cannot view u2's category list or tampered options query
        var u1Html = WebUtility.HtmlDecode(await u1.GetStringAsync("/Categories"));
        Assert.DoesNotContain("Bí mật U2", u1Html);

        var options = await u1.GetFromJsonAsync<List<CategoryOptionDto>>(
            $"/Categories/Options?type=Expense&userId={Uri.EscapeDataString(u2Id)}");
        Assert.NotNull(options);
        Assert.Empty(options);

        // u1 cannot access u2's Details endpoint
        using var detailsResponse = await u1.GetAsync($"/Categories/Details/{u2CategoryId}");
        Assert.Equal(HttpStatusCode.NotFound, detailsResponse.StatusCode);
        var detailsBody = WebUtility.HtmlDecode(await detailsResponse.Content.ReadAsStringAsync());
        Assert.DoesNotContain("Bí mật U2", detailsBody);

        // Tampered UserId and Id during POST Create are ignored; owner stays u1
        using var tamperPost = await PostCreateCategoryAsync(
            u1,
            "Danh mục U1",
            nameof(TransactionType.Expense),
            "bi-book",
            "#176CC0",
            new Dictionary<string, string>
            {
                ["UserId"] = u2Id,
                ["Id"] = u2CategoryId.ToString()
            });
        Assert.Equal(HttpStatusCode.Redirect, tamperPost.StatusCode);

        await using var verifyContext = _database.CreateContext();
        var u2Record = await verifyContext.Categories.SingleAsync(c => c.Id == u2CategoryId);
        Assert.Equal(u2Id, u2Record.UserId);
        Assert.Equal("Bí mật U2", u2Record.Name);

        var u1Record = await verifyContext.Categories.SingleAsync(c => c.Name == "Danh mục U1");
        Assert.Equal(u1Id, u1Record.UserId);
        Assert.NotEqual(u2CategoryId, u1Record.Id);
    }

    [Fact]
    public async Task Categories_AnonymousAndMissingCsrf_AreRejected()
    {
        using var anonymous = CreateClient();
        using var getResponse = await anonymous.GetAsync("/Categories");
        Assert.Equal(HttpStatusCode.Redirect, getResponse.StatusCode);
        Assert.Equal("/Account/Login", new Uri(anonymous.BaseAddress!, getResponse.Headers.Location!).AbsolutePath);

        using var authenticated = CreateClient();
        await RegisterAndSignInAsync(authenticated, "csrf_u1");
        using var postWithoutToken = await authenticated.PostAsync("/Categories/Create", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Name"] = "NoToken",
                ["Type"] = nameof(TransactionType.Expense),
                ["Icon"] = "bi-cup-hot",
                ["Color"] = "#0B6B55"
            }));
        Assert.Equal(HttpStatusCode.BadRequest, postWithoutToken.StatusCode);

        await using var context = _database.CreateContext();
        Assert.Empty(await context.Categories.ToListAsync());
    }

    [Fact]
    public async Task CreateCategory_HtmlInName_IsHtmlEncodedSafely()
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "xss_u1");

        const string rawName = "<script>alert(1)</script>";
        using var response = await PostCreateCategoryAsync(
            client, rawName, nameof(TransactionType.Expense), "bi-tag", "#0B6B55");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var html = await client.GetStringAsync("/Categories");
        Assert.DoesNotContain(rawName, html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
    }

    [Fact]
    public async Task Migration_AddIdentityToAddCategories_EnforcesUniqueIndexInSqlite()
    {
        await using var context = _database.CreateContext();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("AddIdentity");
        await context.Database.MigrateAsync();
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());

        var user = new ApplicationUser { UserName = "unique_idx_user" };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        context.Categories.Add(new Category
        {
            UserId = user.Id,
            Name = "Food",
            NormalizedName = "FOOD",
            Type = TransactionType.Expense,
            Icon = "bi-cup-hot",
            Color = "#0B6B55"
        });
        await context.SaveChangesAsync();

        context.Categories.Add(new Category
        {
            UserId = user.Id,
            Name = "food",
            NormalizedName = "FOOD",
            Type = TransactionType.Expense,
            Icon = "bi-cup-hot",
            Color = "#0B6B55"
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }
}
