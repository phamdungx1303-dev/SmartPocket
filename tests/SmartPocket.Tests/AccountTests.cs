using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using SmartPocket.Tests.Data;

namespace SmartPocket.Tests;

public class AccountTests : IAsyncLifetime
{
    private SqliteTestDatabase database = null!;
    private WebApplicationFactory<Program> app = null!;

    public async Task InitializeAsync()
    {
        database = await SqliteTestDatabase.CreateTempFileAsync();
        app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
            builder.ConfigureLogging(logging => logging.ClearProviders());
        });
    }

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
        Assert.StartsWith("/Account/Login?ReturnUrl=", response.Headers.Location!.OriginalString);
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
}
