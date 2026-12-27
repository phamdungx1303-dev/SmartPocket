using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPocket.Web.Data;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Tests;

public class SavingsDepositTests : AuthenticatedWebTests
{
    private const string ListPath = "/SavingsGoals";
    private const string CreateGoalPath = "/SavingsGoals/Create";
    private const string DepositPath = "/SavingsGoals/Deposit";

    [Fact]
    public async Task Deposit_GuestsMustSignIn()
    {
        using var client = CreateClient();
        using var response = await client.PostAsync(DepositPath, new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", response.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task Deposit_UpdatesGoalContributionAndAvailableBalanceAfterReload_WithoutCreatingExpense()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        await SeedTransactionAsync(userId, TransactionType.Income, 1_000_000m, "Lương");
        var goal = await CreateGoalViaHttpAsync(client, userId, "Laptop", "5.000.000", "2027-12-31");

        var beforeHtml = WebUtility.HtmlDecode(await client.GetStringAsync(ListPath));
        Assert.Contains("1.000.000 ₫", beforeHtml);
        Assert.Contains(">0 ₫<", beforeHtml);

        var requestKey = await GetDepositRequestKeyAsync(client, goal.Id);
        using var response = await SubmitDepositAsync(client, goal.Id, "400.000", requestKey);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(ListPath, response.Headers.Location!.OriginalString);

        var feedbackHtml = WebUtility.HtmlDecode(await client.GetStringAsync(response.Headers.Location));
        Assert.Contains("Đã góp 400.000 ₫", feedbackHtml);

        var reloadedHtml = WebUtility.HtmlDecode(await client.GetStringAsync(ListPath));
        Assert.Contains("400.000 ₫", reloadedHtml);
        Assert.Contains("600.000 ₫", reloadedHtml);

        await using var db = _database.CreateContext();
        var deposit = Assert.Single(await db.SavingsDeposits.AsNoTracking().ToListAsync());
        Assert.Equal(userId, deposit.UserId);
        Assert.Equal(goal.Id, deposit.SavingsGoalId);
        Assert.Equal(400_000m, deposit.Amount);
        Assert.Equal(requestKey, deposit.RequestKey);
        Assert.True(deposit.CreatedAt <= DateTime.UtcNow.AddMinutes(1));

        // Savings deposit must NEVER double-count as an Expense transaction.
        var transactions = await db.Transactions.AsNoTracking().ToListAsync();
        Assert.Single(transactions);
        Assert.Equal(TransactionType.Income, transactions[0].Type);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("1.100.000")]
    public async Task Deposit_RejectsInvalidAmountsAndInsufficientBalance(string amount)
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        await SeedTransactionAsync(userId, TransactionType.Income, 1_000_000m, "Lương");
        var goal = await CreateGoalViaHttpAsync(client, userId, "Laptop", "5.000.000", "2027-12-31");

        using var response = await SubmitDepositAsync(client, goal.Id, amount, Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("field-validation-error", html);
        Assert.Contains("data-valmsg-for=\"Deposit.Amount\"", html);
        Assert.Contains("1.000.000 ₫", html);

        await using var db = _database.CreateContext();
        Assert.Empty(await db.SavingsDeposits.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Deposit_RejectsOtherUsersGoalAndTamperedFields()
    {
        using var clientA = CreateClient();
        using var clientB = CreateClient();
        var userA = await RegisterAndSignInAsync(clientA, "user_a");
        var userB = await RegisterAndSignInAsync(clientB, "user_b");
        await SeedTransactionAsync(userA, TransactionType.Income, 1_000_000m, "Lương A");
        var goalB = await CreateGoalViaHttpAsync(clientB, userB, "Xe đạp", "2.000.000", "2027-12-31");

        var token = await GetAntiforgeryTokenAsync(clientA, ListPath);
        using var response = await clientA.PostAsync(DepositPath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Deposit.SavingsGoalId"] = goalB.Id.ToString(),
            ["Deposit.Amount"] = "400.000",
            ["Deposit.RequestKey"] = Guid.NewGuid().ToString("N"),
            ["UserId"] = userB,
            ["Deposit.UserId"] = userB,
            ["Deposit.AmountVnd"] = "1",
            ["CreatedAt"] = "2020-01-01T00:00:00Z"
        }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Không tìm thấy mục tiêu tiết kiệm hợp lệ.", html);

        await using var db = _database.CreateContext();
        Assert.Empty(await db.SavingsDeposits.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Deposit_DuplicateRequestKeyDoesNotDoubleInsert_AndKeysAreScopedPerUser()
    {
        using var clientA = CreateClient();
        using var clientB = CreateClient();
        var userA = await RegisterAndSignInAsync(clientA, "user_a");
        var userB = await RegisterAndSignInAsync(clientB, "user_b");
        await SeedTransactionAsync(userA, TransactionType.Income, 1_000_000m, "Lương A");
        await SeedTransactionAsync(userB, TransactionType.Income, 1_000_000m, "Lương B");
        var goalA = await CreateGoalViaHttpAsync(clientA, userA, "Laptop", "5.000.000", "2027-12-31");
        var goalB = await CreateGoalViaHttpAsync(clientB, userB, "Tai nghe", "1.000.000", "2027-12-31");

        const string sharedKey = "idem-key-shared-001";

        using var first = await SubmitDepositAsync(clientA, goalA.Id, "400.000", sharedKey);
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);

        // Repeat with same amount
        using var second = await SubmitDepositAsync(clientA, goalA.Id, "400.000", sharedKey);
        Assert.Equal(HttpStatusCode.Redirect, second.StatusCode);
        var noticeHtml = WebUtility.HtmlDecode(await clientA.GetStringAsync(second.Headers.Location!));
        Assert.Contains("không ghi trùng", noticeHtml);

        // Repeat with different amount still must not double insert
        using var third = await SubmitDepositAsync(clientA, goalA.Id, "200.000", sharedKey);
        Assert.Equal(HttpStatusCode.Redirect, third.StatusCode);

        // Another user may reuse the exact same RequestKey string
        using var otherUserDeposit = await SubmitDepositAsync(clientB, goalB.Id, "300.000", sharedKey);
        Assert.Equal(HttpStatusCode.Redirect, otherUserDeposit.StatusCode);

        await using var db = _database.CreateContext();
        var depositsA = await db.SavingsDeposits.AsNoTracking().Where(d => d.UserId == userA).ToListAsync();
        var depositA = Assert.Single(depositsA);
        Assert.Equal(400_000m, depositA.Amount);

        var depositsB = await db.SavingsDeposits.AsNoTracking().Where(d => d.UserId == userB).ToListAsync();
        var depositB = Assert.Single(depositsB);
        Assert.Equal(300_000m, depositB.Amount);
    }

    [Fact]
    public async Task Deposit_MissingAntiforgeryTokenIsRejected()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        await SeedTransactionAsync(userId, TransactionType.Income, 1_000_000m, "Lương");
        var goal = await CreateGoalViaHttpAsync(client, userId, "Laptop", "5.000.000", "2027-12-31");

        using var response = await client.PostAsync(DepositPath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Deposit.SavingsGoalId"] = goal.Id.ToString(),
            ["Deposit.Amount"] = "400.000",
            ["Deposit.RequestKey"] = Guid.NewGuid().ToString("N")
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var db = _database.CreateContext();
        Assert.Empty(await db.SavingsDeposits.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Deposit_ConcurrentRequestsSerializeAtomicallyWithoutOverdraft()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        await SeedTransactionAsync(userId, TransactionType.Income, 1_000_000m, "Lương");
        var goal = await CreateGoalViaHttpAsync(client, userId, "Laptop", "5.000.000", "2027-12-31");

        // Two concurrent 600k deposits against 1M balance -> exactly one succeeds and one fails balance check.
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var task1 = Task.Run(async () =>
        {
            await barrier.Task;
            await using var ctx = _database.CreateContext();
            var service = new SavingsGoalService(ctx);
            return await service.DepositAsync(userId, goal.Id, 600_000m, "concurrent-a", CancellationToken.None);
        });
        var task2 = Task.Run(async () =>
        {
            await barrier.Task;
            await using var ctx = _database.CreateContext();
            var service = new SavingsGoalService(ctx);
            return await service.DepositAsync(userId, goal.Id, 600_000m, "concurrent-b", CancellationToken.None);
        });

        barrier.SetResult();
        var results = await Task.WhenAll(task1, task2);

        Assert.Equal(1, results.Count(r => r.Status == SavingsDepositStatus.Succeeded));
        Assert.Equal(1, results.Count(r => r.Status == SavingsDepositStatus.InsufficientBalance));

        await using (var db = _database.CreateContext())
        {
            var deposit = Assert.Single(await db.SavingsDeposits.AsNoTracking().ToListAsync());
            Assert.Equal(600_000m, deposit.Amount);
            var available = await new SavingsGoalService(db).GetAvailableBalanceAsync(userId, CancellationToken.None);
            Assert.Equal(0, available.CompareTo(ExactDecimal.FromDecimal(400_000m)));
        }

        // Two concurrent deposits with the SAME RequestKey -> exactly one succeeds and one is DuplicateRequest.
        var dupBarrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dup1 = Task.Run(async () =>
        {
            await dupBarrier.Task;
            await using var ctx = _database.CreateContext();
            return await new SavingsGoalService(ctx).DepositAsync(userId, goal.Id, 200_000m, "same-race-key", CancellationToken.None);
        });
        var dup2 = Task.Run(async () =>
        {
            await dupBarrier.Task;
            await using var ctx = _database.CreateContext();
            return await new SavingsGoalService(ctx).DepositAsync(userId, goal.Id, 200_000m, "same-race-key", CancellationToken.None);
        });

        dupBarrier.SetResult();
        var dupResults = await Task.WhenAll(dup1, dup2);

        Assert.Equal(1, dupResults.Count(r => r.Status == SavingsDepositStatus.Succeeded));
        Assert.Equal(1, dupResults.Count(r => r.Status == SavingsDepositStatus.DuplicateRequest));

        await using var finalDb = _database.CreateContext();
        Assert.Equal(2, await finalDb.SavingsDeposits.AsNoTracking().CountAsync());
        var finalAvailable = await new SavingsGoalService(finalDb).GetAvailableBalanceAsync(userId, CancellationToken.None);
        Assert.Equal(0, finalAvailable.CompareTo(ExactDecimal.FromDecimal(200_000m)));
    }

    [Fact]
    public async Task Deposit_AllowsOverTargetAndFractionalVnd()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        await SeedTransactionAsync(userId, TransactionType.Income, 1_500_000.5m, "Thu nhập");
        var goal = await CreateGoalViaHttpAsync(client, userId, "Khóa học", "1.000.000", "2027-12-31");

        using var response = await SubmitDepositAsync(client, goal.Id, "1.200.000,25", Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync(ListPath));
        Assert.Contains("1.200.000,25 ₫", html);
        Assert.Contains("300.000,25 ₫", html);
    }

    [Fact]
    public async Task Deposit_NegativeAvailableBalanceDisplaysAndBlocksDeposits()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        await SeedTransactionAsync(userId, TransactionType.Income, 500_000m, "Lương");
        await SeedTransactionAsync(userId, TransactionType.Expense, 700_000m, "Ăn uống");
        var goal = await CreateGoalViaHttpAsync(client, userId, "Quỹ dự phòng", "1.000.000", "2027-12-31");

        var initialHtml = WebUtility.HtmlDecode(await client.GetStringAsync(ListPath));
        Assert.Contains("-200.000 ₫", initialHtml);
        Assert.Contains("available-amount--negative", initialHtml);

        using var response = await SubmitDepositAsync(client, goal.Id, "1", Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var errorHtml = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Số dư khả dụng không đủ. Hiện còn -200.000 ₫.", errorHtml);

        await using var db = _database.CreateContext();
        Assert.Empty(await db.SavingsDeposits.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Deposit_HandlesSumsExceedingDecimalMaxValueWithoutOverflow()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        await SeedTransactionAsync(userId, TransactionType.Income, decimal.MaxValue, "Lương lớn 1");
        await SeedTransactionAsync(userId, TransactionType.Income, 1m, "Lương lớn 2");
        var goal = await CreateGoalViaHttpAsync(client, userId, "Quỹ lớn", "1.000.000", "2027-12-31");

        using var first = await SubmitDepositAsync(
            client, goal.Id, decimal.MaxValue.ToString("0"), Guid.NewGuid().ToString("N"));
        using var second = await SubmitDepositAsync(
            client, goal.Id, "1", Guid.NewGuid().ToString("N"));

        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, second.StatusCode);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync(ListPath));
        Assert.Contains("79.228.162.514.264.337.593.543.950.336 ₫", html);
        Assert.Contains(">0 ₫<", html);
    }

    [Theory]
    [InlineData(0, "valid-key", false)]
    [InlineData(-1, "valid-key", false)]
    [InlineData(100, "   ", false)]
    [InlineData(100, "cross-owner-key", true)]
    public async Task SavingsDeposits_SqliteConstraintsRejectInvalidRows(
        int amount, string requestKey, bool useWrongOwner)
    {
        using var clientA = CreateClient();
        using var clientB = CreateClient();
        var userA = await RegisterAndSignInAsync(clientA, "owner_a");
        var userB = await RegisterAndSignInAsync(clientB, "owner_b");
        var goalA = await CreateGoalViaHttpAsync(clientA, userA, "Laptop", "5.000.000", "2027-12-31");

        await using var db = _database.CreateContext();
        db.SavingsDeposits.Add(new SavingsDeposit
        {
            UserId = useWrongOwner ? userB : userA,
            SavingsGoalId = goalA.Id,
            Amount = amount,
            CreatedAt = DateTime.UtcNow,
            RequestKey = requestKey
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Empty(await db.SavingsDeposits.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task SavingsDeposits_SqliteUniqueIndexRejectsDuplicateRequestKeyForSameUser()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "owner");
        var goal = await CreateGoalViaHttpAsync(client, userId, "Laptop", "5.000.000", "2027-12-31");

        await using var db = _database.CreateContext();
        db.SavingsDeposits.Add(new SavingsDeposit
        {
            UserId = userId,
            SavingsGoalId = goal.Id,
            Amount = 100_000m,
            CreatedAt = DateTime.UtcNow,
            RequestKey = "dup-sqlite-key"
        });
        await db.SaveChangesAsync();

        db.SavingsDeposits.Add(new SavingsDeposit
        {
            UserId = userId,
            SavingsGoalId = goal.Id,
            Amount = 50_000m,
            CreatedAt = DateTime.UtcNow,
            RequestKey = "dup-sqlite-key"
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Migration_UpgradesFromAddSavingsGoalsToAddSavingsDeposits_AndHasNoPendingModelChanges()
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), $"smartpocket-mig-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDirectory);
        var dbPath = Path.Combine(tempDirectory, "upgrade.db");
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

            string userId;
            int goalId;
            await using (var preContext = new ApplicationDbContext(options))
            {
                var migrator = preContext.GetService<IMigrator>();
                await migrator.MigrateAsync("20261227061155_AddSavingsGoals");

                var user = new ApplicationUser { UserName = "upgrade_user", NormalizedUserName = "UPGRADE_USER" };
                preContext.Users.Add(user);
                await preContext.SaveChangesAsync();
                userId = user.Id;

                var goal = new SavingsGoal
                {
                    UserId = userId,
                    Name = "Existing Goal",
                    TargetAmount = 5_000_000m,
                    Deadline = new DateOnly(2027, 12, 31)
                };
                preContext.SavingsGoals.Add(goal);
                await preContext.SaveChangesAsync();
                goalId = goal.Id;
            }

            await using (var upgradedContext = new ApplicationDbContext(options))
            {
                await upgradedContext.Database.MigrateAsync();
                Assert.False(upgradedContext.Database.HasPendingModelChanges());

                var existingGoal = await upgradedContext.SavingsGoals.SingleAsync(g => g.Id == goalId);
                Assert.Equal("Existing Goal", existingGoal.Name);

                upgradedContext.SavingsDeposits.Add(new SavingsDeposit
                {
                    UserId = userId,
                    SavingsGoalId = goalId,
                    Amount = 250_000m,
                    CreatedAt = DateTime.UtcNow,
                    RequestKey = "upgrade-deposit-1"
                });
                await upgradedContext.SaveChangesAsync();

                Assert.Equal(1, await upgradedContext.SavingsDeposits.CountAsync());
            }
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

    [Fact]
    public async Task Deposit_IgnoresFutureIncomeAndFutureExpense_IncludesToday()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        var today = DateOnly.FromDateTime(DateTime.Today);
        await SeedTransactionAsync(userId, TransactionType.Income, 300_000m, "Lương hôm nay", today);
        await SeedTransactionAsync(userId, TransactionType.Income, 1_000_000m, "Lương ngày mai", today.AddDays(1));
        await SeedTransactionAsync(userId, TransactionType.Income, 1_000_000m, "Lương tương lai", new DateOnly(2027, 12, 31));
        await SeedTransactionAsync(userId, TransactionType.Expense, 200_000m, "Chi ngày mai", today.AddDays(1));
        var goal = await CreateGoalViaHttpAsync(client, userId, "Laptop", "5.000.000", "2027-12-31");

        var initialHtml = WebUtility.HtmlDecode(await client.GetStringAsync(ListPath));
        Assert.Contains("300.000 ₫", initialHtml);
        Assert.DoesNotContain("1.300.000 ₫", initialHtml);
        Assert.DoesNotContain("100.000 ₫", initialHtml);

        using var rejected = await SubmitDepositAsync(client, goal.Id, "400.000", Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        var errorHtml = WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync());
        Assert.Contains("Số dư khả dụng không đủ. Hiện còn 300.000 ₫.", errorHtml);

        await using (var db = _database.CreateContext())
        {
            Assert.Empty(await db.SavingsDeposits.AsNoTracking().ToListAsync());
        }

        using var accepted = await SubmitDepositAsync(client, goal.Id, "300.000", Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);

        var afterHtml = WebUtility.HtmlDecode(await client.GetStringAsync(ListPath));
        Assert.Contains("300.000 ₫", afterHtml);
        Assert.Contains(">0 ₫<", afterHtml);

        await using var finalDb = _database.CreateContext();
        var available = await new SavingsGoalService(finalDb).GetAvailableBalanceAsync(userId, CancellationToken.None);
        Assert.Equal(0, available.CompareTo(ExactDecimal.Zero));
    }

    [Theory]
    [InlineData("1.000.000,000000000000000000000001")]
    [InlineData("0,00000000000000000000000000001")]
    [InlineData("79228162514264337593543950336")]
    public async Task Deposit_RejectsPrecisionOverflowWithoutRoundingOrChangingBalance(string amount)
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        await SeedTransactionAsync(userId, TransactionType.Income, 1_000_000m, "Lương");
        var goal = await CreateGoalViaHttpAsync(client, userId, "Laptop", "5.000.000", "2027-12-31");

        using var response = await SubmitDepositAsync(client, goal.Id, amount, Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("data-valmsg-for=\"Deposit.Amount\"", html);
        Assert.Contains("vượt quá độ chính xác", html);
        Assert.Contains("1.000.000 ₫", html);

        await using var db = _database.CreateContext();
        Assert.Empty(await db.SavingsDeposits.AsNoTracking().ToListAsync());
        var available = await new SavingsGoalService(db).GetAvailableBalanceAsync(userId, CancellationToken.None);
        Assert.Equal(0, available.CompareTo(ExactDecimal.FromDecimal(1_000_000m)));
    }

    [Fact]
    public async Task Deposit_RejectsTinyExactExcessOverBalance_AndAllowsExactTrailingZeros()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "student");
        await SeedTransactionAsync(userId, TransactionType.Income, 1_000_000m, "Lương");
        var goal = await CreateGoalViaHttpAsync(client, userId, "Laptop", "5.000.000", "2027-12-31");

        // 29 significant digits -> fits losslessly in decimal and is strictly greater than 1.000.000.
        using var excess = await SubmitDepositAsync(
            client, goal.Id, "1.000.000,0000000000000000000001", Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.OK, excess.StatusCode);
        var excessHtml = WebUtility.HtmlDecode(await excess.Content.ReadAsStringAsync());
        Assert.Contains("Số dư khả dụng không đủ", excessHtml);

        await using (var db = _database.CreateContext())
        {
            Assert.Empty(await db.SavingsDeposits.AsNoTracking().ToListAsync());
            var available = await new SavingsGoalService(db).GetAvailableBalanceAsync(userId, CancellationToken.None);
            Assert.Equal(0, available.CompareTo(ExactDecimal.FromDecimal(1_000_000m)));
        }

        // Trailing zeros equal exact 1.000.000 -> accepted.
        using var exact = await SubmitDepositAsync(
            client, goal.Id, "1.000.000,000000000000000000000000000000", Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.Redirect, exact.StatusCode);

        await using var finalDb = _database.CreateContext();
        var deposit = Assert.Single(await finalDb.SavingsDeposits.AsNoTracking().ToListAsync());
        Assert.Equal(1_000_000m, deposit.Amount);
        var finalAvailable = await new SavingsGoalService(finalDb).GetAvailableBalanceAsync(userId, CancellationToken.None);
        Assert.Equal(0, finalAvailable.CompareTo(ExactDecimal.Zero));
    }

    private async Task SeedTransactionAsync(
        string userId, TransactionType type, decimal amount, string categoryName, DateOnly? occurredOn = null)
    {
        await using var db = _database.CreateContext();
        var category = await db.Categories
            .SingleOrDefaultAsync(c => c.UserId == userId && c.Type == type && c.Name == categoryName);
        if (category is null)
        {
            category = new Category
            {
                UserId = userId,
                Name = categoryName,
                NormalizedName = categoryName.Trim().ToUpperInvariant(),
                Type = type,
                Icon = "bi-wallet2",
                Color = "#0b6e4f"
            };
            db.Categories.Add(category);
            await db.SaveChangesAsync();
        }

        db.Transactions.Add(new Transaction
        {
            UserId = userId,
            CategoryId = category.Id,
            Type = type,
            Amount = amount,
            OccurredOn = occurredOn ?? DateOnly.FromDateTime(DateTime.Today),
            Note = "Seed"
        });
        await db.SaveChangesAsync();
    }

    private async Task<SavingsGoal> CreateGoalViaHttpAsync(
        HttpClient client, string userId, string name, string targetAmount, string deadline)
    {
        var token = await GetAntiforgeryTokenAsync(client, ListPath);
        using var response = await client.PostAsync(CreateGoalPath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Form.Name"] = name,
            ["Form.TargetAmount"] = targetAmount,
            ["Form.Deadline"] = deadline
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        await using var db = _database.CreateContext();
        return await db.SavingsGoals.AsNoTracking()
            .Where(g => g.UserId == userId && g.Name == name)
            .OrderByDescending(g => g.Id)
            .FirstAsync();
    }

    private static async Task<string> GetDepositRequestKeyAsync(HttpClient client, int goalId)
    {
        var html = await client.GetStringAsync(ListPath);
        var match = Regex.Match(
            html,
            $"""name="Deposit\.SavingsGoalId"\s+value="{goalId}"\s*/>\s*<input[^>]*name="Deposit\.RequestKey"\s+value="([^"]+)""");
        Assert.True(match.Success, $"Missing deposit RequestKey for goal {goalId}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> SubmitDepositAsync(
        HttpClient client, int goalId, string amount, string requestKey)
    {
        return await client.PostAsync(DepositPath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, ListPath),
            ["Deposit.SavingsGoalId"] = goalId.ToString(),
            ["Deposit.Amount"] = amount,
            ["Deposit.RequestKey"] = requestKey
        }));
    }
}
