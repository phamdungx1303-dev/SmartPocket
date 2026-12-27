using System.Net;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Models;

namespace SmartPocket.Tests;

public class SavingsGoalTests : AuthenticatedWebTests
{
    private const string List = "/SavingsGoals";
    private const string Create = "/SavingsGoals/Create";

    [Fact]
    public async Task Goals_GuestsMustSignInToListOrCreate()
    {
        using var client = CreateClient();
        using var list = await client.GetAsync(List);
        using var create = await client.PostAsync(Create, new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.Redirect, list.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, create.StatusCode);
        Assert.StartsWith("/Account/Login", list.Headers.Location!.AbsolutePath);
        Assert.StartsWith("/Account/Login", create.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task CreateGoal_PersistsOneOwnedGoalAndZeroInitialContributionAfterReload()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        var empty = WebUtility.HtmlDecode(await client.GetStringAsync(List));
        Assert.Contains("Chưa có mục tiêu", empty);

        using var created = await SubmitAsync(client, "  Laptop  ", "5.000.000", "2027-12-31");
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        Assert.Equal(List, created.Headers.Location!.OriginalString);
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(created.Headers.Location));
        Assert.Contains("Đã tạo mục tiêu", html);
        var reloaded = WebUtility.HtmlDecode(await client.GetStringAsync(List));
        Assert.Contains("<h3>Laptop</h3>", reloaded);
        Assert.Contains("5.000.000 ₫", reloaded);
        Assert.Contains("31/12/2027", reloaded);
        Assert.Contains("Đã góp", reloaded);
        Assert.Contains(">0 ₫<", reloaded);
        await using var db = _database.CreateContext();
        var goal = Assert.Single(await db.SavingsGoals.ToListAsync());
        Assert.Equal(userId, goal.UserId);
        Assert.Equal("Laptop", goal.Name);
        Assert.Equal(5000000m, goal.TargetAmount);
        Assert.Equal(new DateOnly(2027, 12, 31), goal.Deadline);
    }

    [Theory]
    [InlineData("", "1", "2027-12-31", "Name")]
    [InlineData("  ", "1", "2027-12-31", "Name")]
    [InlineData("Laptop", "", "2027-12-31", "TargetAmount")]
    [InlineData("Laptop", "0", "2027-12-31", "TargetAmount")]
    [InlineData("Laptop", "-1", "2027-12-31", "TargetAmount")]
    [InlineData("Laptop", "abc", "2027-12-31", "TargetAmount")]
    [InlineData("Laptop", "1", "", "Deadline")]
    [InlineData("Laptop", "1", "2026-02-30", "Deadline")]
    [InlineData("Laptop", "1", "yesterday", "Deadline")]
    public async Task CreateGoal_RejectsInvalidFieldsWithoutSaving(
        string name, string amount, string date, string field)
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student");
        if (date == "yesterday")
            date = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");

        using var response = await SubmitAsync(client, name, amount, date);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains($"data-valmsg-for=\"Form.{field}\"", html);
        Assert.Contains("field-validation-error", html);
        await using var db = _database.CreateContext();
        Assert.Empty(await db.SavingsGoals.ToListAsync());
    }

    [Fact]
    public async Task CreateGoal_AllowsTodayAndPreservesFractionalVndAndEncodedName()
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student");
        using var response = await SubmitAsync(client, "<b>Máy tính</b>", "1.000,25", DateTime.Today.ToString("yyyy-MM-dd"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var html = await client.GetStringAsync(List);
        Assert.DoesNotContain("<b>Máy tính</b>", html);
        Assert.Contains("<b>Máy tính</b>", WebUtility.HtmlDecode(html));
        Assert.Contains("1.000,25 ₫", WebUtility.HtmlDecode(html));
    }

    [Fact]
    public async Task Goals_IgnorePostedOwnerAndHideOtherUsersGoals()
    {
        using var client = CreateClient();
        using var other = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        var otherId = await RegisterAndSignInAsync(other, "other");
        using var first = await SubmitAsync(client, "Laptop", "5.000.000", "2027-12-31", otherId);
        using var second = await SubmitAsync(other, "Xe đạp", "2.000.000", "2027-12-31");
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, second.StatusCode);

        var mine = WebUtility.HtmlDecode(await client.GetStringAsync($"{List}?userId={otherId}"));
        Assert.Contains("<h3>Laptop</h3>", mine);
        Assert.DoesNotContain("<h3>Xe đạp</h3>", mine);
        var theirs = WebUtility.HtmlDecode(await other.GetStringAsync(List));
        Assert.Contains("<h3>Xe đạp</h3>", theirs);
        Assert.DoesNotContain("<h3>Laptop</h3>", theirs);

        await using var db = _database.CreateContext();
        Assert.Equal(userId, (await db.SavingsGoals.SingleAsync(g => g.Name == "Laptop")).UserId);
        Assert.Equal(otherId, (await db.SavingsGoals.SingleAsync(g => g.Name == "Xe đạp")).UserId);
    }

    [Fact]
    public async Task CreateGoal_MissingAntiforgeryTokenIsRejected()
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "student");
        using var response = await client.PostAsync(Create, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Form.Name"] = "Laptop",
            ["Form.TargetAmount"] = "5000000",
            ["Form.Deadline"] = "2027-12-31"
        }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var db = _database.CreateContext();
        Assert.Empty(await db.SavingsGoals.ToListAsync());
    }

    [Theory]
    [InlineData("  ", 1, false)]
    [InlineData("Laptop", 0, false)]
    [InlineData("Laptop", -1, false)]
    [InlineData("Laptop", 1, true)]
    public async Task SavingsGoals_SqliteRejectsInvalidNamesTargetsAndUnknownOwners(
        string name, int target, bool unknownOwner)
    {
        using var client = CreateClient();
        var owner = await RegisterAndSignInAsync(client, "student");
        await using var db = _database.CreateContext();
        db.SavingsGoals.Add(new SavingsGoal
        {
            UserId = unknownOwner ? "missing-owner" : owner,
            Name = name,
            TargetAmount = target,
            Deadline = DateOnly.FromDateTime(DateTime.Today)
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Empty(await db.SavingsGoals.AsNoTracking().ToListAsync());
    }

    private static async Task<HttpResponseMessage> SubmitAsync(
        HttpClient client, string name, string amount, string date, string? userId = null)
    {
        return await client.PostAsync(Create, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, List),
            ["Form.Name"] = name,
            ["Form.TargetAmount"] = amount,
            ["Form.Deadline"] = date,
            ["UserId"] = userId ?? "",
            ["Form.UserId"] = userId ?? "",
            ["Form.TargetAmountVnd"] = "0",
            ["Id"] = "999",
            ["TotalContributed"] = "1000000"
        }));
    }
}
