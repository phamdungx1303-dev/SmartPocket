using System.Globalization;
using System.Text;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Services;

public interface ITransactionCsvExportService
{
    Task<byte[]> ExportMonthlyCsvAsync(
        string userId,
        int year,
        int month,
        CancellationToken cancellationToken = default);
}

public sealed class TransactionCsvExportService(ITransactionService transactions) : ITransactionCsvExportService
{
    private const string HeaderRow = "Ngày,Loại,Danh mục,Số tiền (VND),Ghi chú";
    private static readonly UTF8Encoding Utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);
    private static readonly char[] CsvSpecialCharacters = [',', '"', '\r', '\n'];

    public async Task<byte[]> ExportMonthlyCsvAsync(
        string userId,
        int year,
        int month,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || year is < 1 or > 9999 || month is < 1 or > 12)
        {
            return BuildCsvBytes([]);
        }

        var start = new DateOnly(year, month, 1);
        var end = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        var items = await transactions.GetHistoryAsync(userId, start, end, categoryId: null, cancellationToken);
        return BuildCsvBytes(items);
    }

    public static byte[] BuildCsvBytes(IReadOnlyList<TransactionHistoryItem> items)
    {
        var builder = new StringBuilder();
        builder.Append(HeaderRow).Append("\r\n");

        foreach (var item in items)
        {
            builder.Append(item.OccurredOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            builder.Append(',');
            builder.Append(item.Type == TransactionType.Income ? "Thu" : "Chi");
            builder.Append(',');
            builder.Append(FormatTextCell(item.CategoryName));
            builder.Append(',');
            builder.Append(item.Amount.ToString("0.############################", CultureInfo.InvariantCulture));
            builder.Append(',');
            builder.Append(FormatTextCell(item.Note));
            builder.Append("\r\n");
        }

        var preamble = Utf8WithBom.GetPreamble();
        var body = Utf8WithBom.GetBytes(builder.ToString());
        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }

    public static string FormatTextCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sanitized = NeedsFormulaNeutralization(value) ? "'" + value : value;
        if (sanitized.IndexOfAny(CsvSpecialCharacters) < 0)
        {
            return sanitized;
        }

        return "\"" + sanitized.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static bool NeedsFormulaNeutralization(string value)
    {
        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            return true;
        }

        var trimmed = value.TrimStart(' ', '\t', '\r', '\n');
        return trimmed.Length > 0 && trimmed[0] is '=' or '+' or '-' or '@';
    }
}
