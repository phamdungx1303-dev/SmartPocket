using System.Net;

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
        await RegisterAndSignInAsync(client, "student");
        var html = await ReadHistoryAsync(client, "?FromDate=2026-12-31&ToDate=2026-12-01");
        Assert.Contains("Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.", html);
        Assert.DoesNotContain("Không có giao dịch", html);
    }

    private static async Task<string> ReadHistoryAsync(HttpClient client, string query = "")
    {
        return WebUtility.HtmlDecode(await client.GetStringAsync(Path + query));
    }
}
