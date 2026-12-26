using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartPocket.Tests.Data;

namespace SmartPocket.Tests;

public abstract class AuthenticatedWebTests : IAsyncLifetime
{
    protected SqliteTestDatabase _database = null!;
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

    protected HttpClient CreateClient() => _app.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    protected static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string path)
    {
        var html = await client.GetStringAsync(path);
        var match = Regex.Match(html, """name="__RequestVerificationToken"[^>]*value="([^"]+)""");
        Assert.True(match.Success, $"Missing antiforgery token on {path}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    protected async Task<string> RegisterAndSignInAsync(HttpClient client, string userName)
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

    protected static async Task<HttpResponseMessage> PostCreateCategoryAsync(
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

}
