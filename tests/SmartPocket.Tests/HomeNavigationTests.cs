using System.Net;

namespace SmartPocket.Tests;

public class HomeNavigationTests : AuthenticatedWebTests
{
    [Fact]
    public async Task Home_GuestSeesProductIntroductionAndAccountActions()
    {
        using var client = CreateClient();
        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/"));
        Assert.Contains("Ví dụ minh họa", html);
        Assert.Contains("ngân sách", html);
        Assert.Contains("danh mục", html);
        Assert.Contains("lịch sử", html);
        Assert.Contains("Báo cáo tháng", html);
        Assert.Contains("href=\"/Account/Register\"", html);
        Assert.Contains("href=\"/Account/Login\"", html);
        Assert.DoesNotContain("href=\"/Transactions/CreateExpense\"", html);
        Assert.DoesNotContain("/Account/Logout", html);
        Assert.DoesNotContain("Sprint", html);
        Assert.DoesNotContain("US01", html);
        Assert.DoesNotContain("US02", html);
        Assert.DoesNotContain("US05", html);
        Assert.DoesNotContain("ICTU", html);
        Assert.DoesNotContain("Group 9", html);
        Assert.DoesNotContain("/health", html);
    }

    [Fact]
    public async Task Home_SignedInUserCanRecordTransactionsAndLogOutWithAntiforgery()
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student");
        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/"));
        Assert.Contains("href=\"/Transactions/CreateExpense\"", html);
        Assert.Contains("href=\"/Transactions/CreateIncome\"", html);
        Assert.Contains("action=\"/Account/Logout\"", html);
        Assert.DoesNotContain("href=\"/Account/Register\"", html);
        Assert.DoesNotContain("href=\"/Account/Login\"", html);
        Assert.DoesNotContain("Ví dụ minh họa", html);
        var token = await GetAntiforgeryTokenAsync(client, "/");
        using var logout = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        using var profile = await client.GetAsync("/Account/Profile");
        Assert.Equal(HttpStatusCode.Redirect, profile.StatusCode);
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData("/Categories", "/Categories")]
    [InlineData("/Transactions/CreateExpense", "/Transactions/CreateExpense")]
    [InlineData("/Transactions/CreateIncome", "/Transactions/CreateIncome")]
    [InlineData("/Transactions/History", "/Transactions/History")]
    [InlineData("/Dashboard/Expenses", "/Transactions/History")]
    [InlineData("/Budgets", "/Budgets")]
    [InlineData("/CashFlow", "/CashFlow")]
    [InlineData("/Account/Profile", "/Account/Profile")]
    [InlineData("/SavingsGoals", "/Account/Profile")]
    public async Task Navigation_HighlightsTheCurrentSection(string path, string currentLink)
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student");
        var html = await client.GetStringAsync(path);
        Assert.Contains($"aria-current=\"page\" href=\"{currentLink}\"", html);
        Assert.Single(html.Split("aria-current=\"page\"").Skip(1));
    }
}
