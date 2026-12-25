using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Data;

namespace SmartPocket.Tests.Data;

public sealed class SqliteTestDatabase : IAsyncDisposable
{
    private readonly SqliteConnection? _keepAliveConnection;
    private readonly string? _tempDirectory;

    private SqliteTestDatabase(
        string connectionString,
        SqliteConnection? keepAliveConnection,
        string? tempDirectory)
    {
        ConnectionString = connectionString;
        _keepAliveConnection = keepAliveConnection;
        _tempDirectory = tempDirectory;
    }

    public string ConnectionString { get; }

    public string? DatabaseFilePath => _tempDirectory is null
        ? null
        : Path.Combine(_tempDirectory, "smartpocket-test.db");

    public static async Task<SqliteTestDatabase> CreateInMemoryAsync()
    {
        const string connectionString = "Data Source=:memory:;Foreign Keys=True";
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();

        var database = new SqliteTestDatabase(connectionString, connection, null);
        await using var context = database.CreateContext();
        await context.Database.MigrateAsync();
        return database;
    }

    public static async Task<SqliteTestDatabase> CreateTempFileAsync()
    {
        var tempDirectory = Path.Combine(
            Path.GetTempPath(),
            $"smartpocket-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDirectory);

        var filePath = Path.Combine(tempDirectory, "smartpocket-test.db");
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = filePath,
            ForeignKeys = true
        }.ToString();

        var database = new SqliteTestDatabase(connectionString, null, tempDirectory);
        await using var context = database.CreateContext();
        await context.Database.MigrateAsync();
        return database;
    }

    public ApplicationDbContext CreateContext()
    {
        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
        if (_keepAliveConnection is not null)
        {
            optionsBuilder.UseSqlite(_keepAliveConnection);
        }
        else
        {
            optionsBuilder.UseSqlite(ConnectionString);
        }

        return new ApplicationDbContext(optionsBuilder.Options);
    }

    public async ValueTask DisposeAsync()
    {
        if (_keepAliveConnection is not null)
        {
            await _keepAliveConnection.DisposeAsync();
        }

        if (_tempDirectory is not null)
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, recursive: true);
            }
        }
    }
}
