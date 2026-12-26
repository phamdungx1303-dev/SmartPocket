using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SmartPocket.Tests.Data;
using SmartPocket.Web.Models;

namespace SmartPocket.Tests;

public class AccountTests : IAsyncLifetime
{
    private SqliteTestDatabase database = null!;
    private WebApplicationFactory<Program> app = null!;

    public async Task InitializeAsync()
    {
        database = await SqliteTestDatabase.CreateTempFileAsync();
        app = CreateApp();
    }

    private WebApplicationFactory<Program> CreateApp() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureServices(services => services.AddControllers()
                .AddApplicationPart(typeof(SessionProbeController).Assembly));
        });

    public async Task DisposeAsync()
    {
        await app.DisposeAsync();
        await database.DisposeAsync();
    }

    private HttpClient CreateClient() => app.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    [Fact]
    public async Task Profile_AnonymousVisitor_RedirectsToLogin()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync("/Account/Profile");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var target = new Uri(client.BaseAddress!, response.Headers.Location!);
        Assert.Equal(client.BaseAddress!.Authority, target.Authority);
        Assert.Equal("/Account/Login", target.AbsolutePath);
        Assert.Equal("?ReturnUrl=%2FAccount%2FProfile", target.Query);
    }

    [Theory]
    [InlineData("Register")]
    [InlineData("Login")]
    public async Task AccountPost_MissingToken_ReturnsBadRequest(string action)
    {
        using var client = CreateClient();
        using var response = await client.PostAsync($"/Account/{action}", new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<string> TokenAsync(HttpClient client, string path)
    {
        var html = await client.GetStringAsync(path);
        var token = Regex.Match(html, """name="__RequestVerificationToken"[^>]*value="([^"]+)""");
        Assert.True(token.Success, "Missing antiforgery field.");
        return WebUtility.HtmlDecode(token.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> SubmitAsync(
        HttpClient client, string action, string name, string password,
        string? userId = null, string? returnUrl = null)
    {
        var path = $"/Account/{action}";
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await TokenAsync(client, path),
            ["UserName"] = name,
            ["Password"] = password,
            ["ConfirmPassword"] = password,
            ["UserId"] = userId ?? "",
            ["ReturnUrl"] = returnUrl ?? ""
        };
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    [Fact]
    public async Task Registration_TwoAccounts_UsesSeparateIdentitiesAndRejectsDuplicates()
    {
        using var a = CreateClient();
        using var b = CreateClient();
        var password = Guid.NewGuid().ToString("N") + "A1!";
        using var first = await SubmitAsync(a, "Register", "studentA", password);
        using var second = await SubmitAsync(b, "Register", "studentB", password);
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, second.StatusCode);
        Assert.Contains("studentA", await a.GetStringAsync("/Account/Profile"));
        Assert.Contains("studentB", await b.GetStringAsync("/Account/Profile"));
        var idA = await a.GetStringAsync("/test/session");
        var idB = await b.GetStringAsync("/test/session");
        Assert.NotEqual(idA, idB);

        using var guest = CreateClient();
        using var duplicate = await SubmitAsync(guest, "Register", "STUDENTA", password);
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Contains("Tên đăng nhập đã được sử dụng", WebUtility.HtmlDecode(await duplicate.Content.ReadAsStringAsync()));
        await using var context = database.CreateContext();
        Assert.Equal(2, await context.Users.CountAsync());
        var user = await context.Users.SingleAsync(u => u.Id == idA);
        Assert.Equal("studentA", user.UserName);
        Assert.NotNull(user.PasswordHash);
        Assert.NotEqual(password, user.PasswordHash);

        using var logout = await a.PostAsync("/Account/Logout", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = await TokenAsync(a, "/Account/Profile") }));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await a.GetAsync("/Account/Profile")).StatusCode);
        Assert.Equal(idB, await b.GetStringAsync("/test/session"));

        using var login = await SubmitAsync(a, "Login", "studentA", password, idB, "//example.invalid");
        Assert.Equal("/Account/Profile", login.Headers.Location!.OriginalString);
        Assert.Equal(idA, await a.GetStringAsync("/test/session"));
        Assert.Equal(idB, await b.GetStringAsync("/test/session"));
    }

    [Fact]
    public async Task Login_AfterRestart_RejectsWrongPasswordAndReturnsToLocalPage()
    {
        var password = Guid.NewGuid().ToString("N") + "Aa1!";
        using var first = CreateClient();
        using var registration = await SubmitAsync(first, "Register", "student", password);
        Assert.Equal(HttpStatusCode.Redirect, registration.StatusCode);
        await app.DisposeAsync();
        app = CreateApp();
        using var client = CreateClient();
        using var wrong = await SubmitAsync(client, "Login", "student", password + "x");
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        Assert.Contains("Tên đăng nhập hoặc mật khẩu không đúng", WebUtility.HtmlDecode(await wrong.Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Account/Profile")).StatusCode);
        using var correct = await SubmitAsync(client, "Login", "student", password, returnUrl: "/");
        Assert.Equal("/", correct.Headers.Location!.OriginalString);
        Assert.Contains("student", await client.GetStringAsync("/Account/Profile"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    public async Task Logout_InvalidToken_LeavesSessionActive(string? token)
    {
        using var client = CreateClient();
        using var register = await SubmitAsync(client, "Register", "student", Guid.NewGuid().ToString("N") + "Aa1!");
        Assert.Equal(HttpStatusCode.Redirect, register.StatusCode);
        var fields = new Dictionary<string, string>();
        if (token is not null)
            fields["__RequestVerificationToken"] = token;
        using var response = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("student", await client.GetStringAsync("/Account/Profile"));
    }

    [Fact]
    public async Task Register_InvalidPassword_ShowsValidationWithoutCreatingAccount()
    {
        using var client = CreateClient();
        using var response = await SubmitAsync(client, "Register", "student", "short");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Mật khẩu cần ít nhất 6 ký tự.", html);
        Assert.DoesNotContain("value=\"short\"", html);
        await using var context = database.CreateContext();
        Assert.Empty(await context.Users.ToListAsync());
    }

    [Fact]
    public async Task Migration_InitialCreateDatabase_AddsIdentityTables()
    {
        await using var context = database.CreateContext();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("InitialCreate");
        await context.Database.MigrateAsync();
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.Empty(await context.Users.ToListAsync());
    }
}

// Only the test host exposes this endpoint to inspect the authenticated principal.
[Authorize]
public sealed class SessionProbeController(UserManager<ApplicationUser> users) : ControllerBase
{
    [HttpGet("/test/session")]
    public string? CurrentId() => users.GetUserId(User);
}
