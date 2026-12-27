using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Tests;

public class TransactionCsvExportTests : AuthenticatedWebTests
{
    private const string ExportPath = "/Transactions/ExportCsv";
    private const string HistoryPath = "/Transactions/History";
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    [Fact]
    public async Task ExportCsv_GuestsMustSignIn()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync($"{ExportPath}?year=2026&month=12");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", response.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task ExportCsv_ExportsOnlyOwnedMonthTransactions_Utf8Bom_EscapedAndNeutralized()
    {
        using var clientA = CreateClient();
        using var clientB = CreateClient();
        var userA = await RegisterAndSignInAsync(clientA, "csv_user_a");
        var userB = await RegisterAndSignInAsync(clientB, "csv_user_b");

        const string quotedCategory = "Lương, \"thưởng\"";
        const string formulaCategory = "=HYPERLINK(\"http://evil\")";
        const string multilineNote = "Thưởng quý 4,\nnhận \"đủ\" tiền mặt";

        await SeedTransactionAsync(userA, TransactionType.Income, 5_000_000m, quotedCategory, new DateOnly(2026, 12, 31), multilineNote);
        await SeedTransactionAsync(userA, TransactionType.Expense, 150_000.25m, formulaCategory, new DateOnly(2026, 12, 15), "=SUM(1)");
        await SeedTransactionAsync(userA, TransactionType.Expense, 50_000m, "Ăn uống", new DateOnly(2026, 12, 1), null);
        // Out-of-month transactions for userA
        await SeedTransactionAsync(userA, TransactionType.Income, 900_000m, "Tháng trước", new DateOnly(2026, 11, 30), "Nov");
        await SeedTransactionAsync(userA, TransactionType.Expense, 800_000m, "Tháng sau", new DateOnly(2027, 1, 1), "Jan");
        // Same-month transaction belonging to userB
        await SeedTransactionAsync(userB, TransactionType.Income, 7_777_777m, "Bí mật B", new DateOnly(2026, 12, 15), "Secret B");

        using var response = await clientA.GetAsync($"{ExportPath}?year=2026&month=12&userId={userB}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("smartpocket-giao-dich-2026-12.csv", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.True(response.Headers.CacheControl?.NoStore);

        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length >= 3);
        Assert.Equal(Utf8Bom, bytes[..3]);

        var csv = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetString(bytes, 3, bytes.Length - 3);
        Assert.DoesNotContain("Bí mật B", csv);
        Assert.DoesNotContain("7777777", csv);
        Assert.DoesNotContain("Tháng trước", csv);
        Assert.DoesNotContain("Tháng sau", csv);

        var rows = ParseRfc4180(csv);
        Assert.Equal(4, rows.Count);
        Assert.Equal(["Ngày", "Loại", "Danh mục", "Số tiền (VND)", "Ghi chú"], rows[0]);

        Assert.Equal(["2026-12-31", "Thu", quotedCategory, "5000000", multilineNote], rows[1]);
        Assert.Equal(["2026-12-15", "Chi", "'" + formulaCategory, "150000.25", "'=SUM(1)"], rows[2]);
        Assert.Equal(["2026-12-01", "Chi", "Ăn uống", "50000", ""], rows[3]);

        // Totals and row count match History query for the exact same user and month.
        await using var db = _database.CreateContext();
        var history = await new TransactionService(db, new CategoryService(db)).GetHistoryAsync(
            userA, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), null);
        Assert.Equal(history.Count, rows.Count - 1);
        var csvTotal = rows.Skip(1).Sum(r => decimal.Parse(r[3], CultureInfo.InvariantCulture));
        Assert.Equal(history.Sum(h => h.Amount), csvTotal);
    }

    [Fact]
    public async Task ExportCsv_EmptyMonthReturnsHeaderOnlyWithUtf8Bom()
    {
        using var clientA = CreateClient();
        using var clientB = CreateClient();
        var userA = await RegisterAndSignInAsync(clientA, "empty_a");
        var userB = await RegisterAndSignInAsync(clientB, "other_b");

        await SeedTransactionAsync(userA, TransactionType.Income, 1_000_000m, "Lương", new DateOnly(2026, 12, 1), "Dec");
        await SeedTransactionAsync(userB, TransactionType.Expense, 200_000m, "Bí mật", new DateOnly(2026, 11, 10), "Nov B");

        using var response = await clientA.GetAsync($"{ExportPath}?year=2026&month=11");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(Utf8Bom, bytes[..3]);

        var csv = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetString(bytes, 3, bytes.Length - 3);
        var rows = ParseRfc4180(csv);
        var header = Assert.Single(rows);
        Assert.Equal(["Ngày", "Loại", "Danh mục", "Số tiền (VND)", "Ghi chú"], header);
    }

    [Theory]
    [InlineData("=1+1")]
    [InlineData("+1+1")]
    [InlineData("-1+1")]
    [InlineData("@SUM(A1)")]
    [InlineData("\t=cmd")]
    [InlineData("  =SUM(1)")]
    [InlineData("\r\n=SUM(1)")]
    public void BuildCsvBytes_NeutralizesAllFormulaInjectionPrefixesInNoteAndCategory(string dangerous)
    {
        var item = new TransactionHistoryItem(
            1, new DateOnly(2026, 12, 10), TransactionType.Expense, dangerous, 10_000m, dangerous);

        var bytes = TransactionCsvExportService.BuildCsvBytes([item]);
        Assert.Equal(Utf8Bom, bytes[..3]);

        var csv = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetString(bytes, 3, bytes.Length - 3);
        var rows = ParseRfc4180(csv);
        Assert.Equal(2, rows.Count);
        Assert.Equal("'" + dangerous, rows[1][2]);
        Assert.Equal("'" + dangerous, rows[1][4]);
    }

    [Fact]
    public async Task ExportCsv_HandlesLeapYearFebruaryBoundaries()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "leap_user");

        await SeedTransactionAsync(userId, TransactionType.Expense, 10_000m, "Jan", new DateOnly(2024, 1, 31), null);
        await SeedTransactionAsync(userId, TransactionType.Expense, 20_000m, "Feb1", new DateOnly(2024, 2, 1), null);
        await SeedTransactionAsync(userId, TransactionType.Expense, 30_000m, "Feb29", new DateOnly(2024, 2, 29), null);
        await SeedTransactionAsync(userId, TransactionType.Expense, 40_000m, "Mar1", new DateOnly(2024, 3, 1), null);

        using var response = await client.GetAsync($"{ExportPath}?year=2024&month=2");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var bytes = await response.Content.ReadAsByteArrayAsync();
        var csv = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetString(bytes, 3, bytes.Length - 3);
        var rows = ParseRfc4180(csv);

        Assert.Equal(3, rows.Count);
        Assert.Equal("2024-02-29", rows[1][0]);
        Assert.Equal("2024-02-01", rows[2][0]);
    }

    [Theory]
    [InlineData("?year=2026&month=0")]
    [InlineData("?year=2026&month=13")]
    [InlineData("?year=0&month=12")]
    [InlineData("?year=10000&month=12")]
    [InlineData("?year=abc&month=12")]
    [InlineData("?year=2026&month=abc")]
    public async Task ExportCsv_RejectsInvalidYearOrMonth(string query)
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "invalid_period_user");

        using var response = await client.GetAsync($"{ExportPath}{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ExportCsv_DefaultsToCurrentMonthWhenOmitted()
    {
        using var client = CreateClient();
        var userId = await RegisterAndSignInAsync(client, "default_month_user");
        var today = DateOnly.FromDateTime(DateTime.Today);
        await SeedTransactionAsync(userId, TransactionType.Income, 123_000m, "Hôm nay", today, "Test");

        using var response = await client.GetAsync(ExportPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            $"smartpocket-giao-dich-{today.Year:D4}-{today.Month:D2}.csv",
            response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));

        var bytes = await response.Content.ReadAsByteArrayAsync();
        var csv = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetString(bytes, 3, bytes.Length - 3);
        var rows = ParseRfc4180(csv);
        Assert.Equal(2, rows.Count);
        Assert.Equal("123000", rows[1][3]);
    }

    [Fact]
    public async Task History_RendersCsvExportFormWithFilteredMonthDefault()
    {
        using var client = CreateClient();
        await RegisterAndSignInAsync(client, "history_ui_user");

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"{HistoryPath}?FromDate=2026-12-01&ToDate=2026-12-31"));
        Assert.Contains("Xuất CSV theo tháng", html);
        Assert.Contains("action=\"/Transactions/ExportCsv\"", html);
        Assert.Contains("<option value=\"12\" selected=\"selected\">Tháng 12</option>", html);
        Assert.Contains("name=\"year\" type=\"number\" min=\"1\" max=\"9999\" value=\"2026\"", html);
    }

    private async Task SeedTransactionAsync(
        string userId, TransactionType type, decimal amount, string categoryName, DateOnly occurredOn, string? note)
    {
        await using var db = _database.CreateContext();
        var normalized = categoryName.Trim().ToUpperInvariant();
        var category = await db.Categories
            .SingleOrDefaultAsync(c => c.UserId == userId && c.Type == type && c.NormalizedName == normalized);
        if (category is null)
        {
            category = new Category
            {
                UserId = userId,
                Name = categoryName,
                NormalizedName = normalized,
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
            OccurredOn = occurredOn,
            Note = note
        });
        await db.SaveChangesAsync();
    }

    private static List<string[]> ParseRfc4180(string csv)
    {
        var rows = new List<string[]>();
        var currentRow = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < csv.Length; i++)
        {
            var ch = csv[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < csv.Length && csv[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(ch);
                }
            }
            else if (ch == '"')
            {
                inQuotes = true;
            }
            else if (ch == ',')
            {
                currentRow.Add(field.ToString());
                field.Clear();
            }
            else if (ch == '\r' || ch == '\n')
            {
                if (ch == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n')
                {
                    i++;
                }

                currentRow.Add(field.ToString());
                field.Clear();
                rows.Add(currentRow.ToArray());
                currentRow.Clear();
            }
            else
            {
                field.Append(ch);
            }
        }

        if (field.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(field.ToString());
            rows.Add(currentRow.ToArray());
        }

        Assert.False(inQuotes, "Unterminated quoted field in CSV.");
        return rows;
    }
}
