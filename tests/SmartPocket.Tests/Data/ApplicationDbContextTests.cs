using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartPocket.Web.Data;

namespace SmartPocket.Tests.Data;

public class ApplicationDbContextTests
{
    [Fact]
    public async Task AddSmartPocketDatabase_ResolvesApplicationDbContext_AndConnectsToSqlite()
    {
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            $"smartpocket-di-test-{Guid.NewGuid():N}");
        var dbPath = Path.Combine(tempDirectory, "app.db");

        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={dbPath}"
                })
                .Build();

            var services = new ServiceCollection();
            services.AddSmartPocketDatabase(configuration);

            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            Assert.True(Directory.Exists(tempDirectory));
            await context.Database.MigrateAsync();
            Assert.True(await context.Database.CanConnectAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddSmartPocketDatabase_ThrowsWhenDefaultConnectionMissing(string? connectionString)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString
            })
            .Build();

        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() =>
            services.AddSmartPocketDatabase(configuration));
    }

    [Fact]
    public async Task MigrateAsync_AppliesInitialCreate_AndEnablesForeignKeys()
    {
        await using var database = await SqliteTestDatabase.CreateInMemoryAsync();
        await using var context = database.CreateContext();

        var applied = (await context.Database.GetAppliedMigrationsAsync()).ToList();
        var pending = (await context.Database.GetPendingMigrationsAsync()).ToList();

        Assert.Contains(applied, migration => migration.EndsWith("_InitialCreate", StringComparison.Ordinal));
        Assert.Empty(pending);

        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "PRAGMA foreign_keys;";
        var foreignKeysEnabled = Convert.ToInt64(await command.ExecuteScalarAsync());
        Assert.Equal(1L, foreignKeysEnabled);
    }

    [Fact]
    public async Task TempFileSqliteDatabase_PersistsRecordsAcrossContextRestart()
    {
        await using var database = await SqliteTestDatabase.CreateTempFileAsync();

        await using (var writerContext = database.CreateContext())
        {
            await writerContext.Database.ExecuteSqlRawAsync(
                "CREATE TABLE IF NOT EXISTS _SmokeRecords (Id INTEGER PRIMARY KEY AUTOINCREMENT, Label TEXT NOT NULL);");
            await writerContext.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO _SmokeRecords (Label) VALUES ({"Kiểm thử lưu trữ"});");
        }

        SqliteConnection.ClearAllPools();

        await using (var readerContext = database.CreateContext())
        {
            var connection = readerContext.Database.GetDbConnection();
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT Label FROM _SmokeRecords WHERE Id = 1;";
            var value = await command.ExecuteScalarAsync() as string;

            Assert.Equal("Kiểm thử lưu trữ", value);
        }
    }

    [Fact]
    public async Task IsolatedTestDatabases_DoNotShareState()
    {
        await using var dbA = await SqliteTestDatabase.CreateTempFileAsync();
        await using var dbB = await SqliteTestDatabase.CreateTempFileAsync();

        await using (var contextA = dbA.CreateContext())
        {
            await contextA.Database.ExecuteSqlRawAsync(
                "CREATE TABLE _IsolationProbe (Id INTEGER PRIMARY KEY);");
            await contextA.Database.ExecuteSqlRawAsync(
                "INSERT INTO _IsolationProbe (Id) VALUES (42);");
        }

        await using (var contextB = dbB.CreateContext())
        {
            var connection = contextB.Database.GetDbConnection();
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '_IsolationProbe';";
            var count = Convert.ToInt64(await command.ExecuteScalarAsync());

            Assert.Equal(0L, count);
        }
    }
}
