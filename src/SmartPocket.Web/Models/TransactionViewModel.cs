using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Models;

public sealed class TransactionViewModel : IValidatableObject
{
    [Display(Name = "Số tiền (VND)")]
    [Required(ErrorMessage = "Vui lòng nhập số tiền.")]
    public string? Amount { get; set; }

    [Display(Name = "Ngày giao dịch")]
    [Required(ErrorMessage = "Vui lòng chọn ngày giao dịch.")]
    [DataType(DataType.Date)]
    public DateOnly? OccurredOn { get; set; }

    [Display(Name = "Danh mục")]
    [Required(ErrorMessage = "Vui lòng chọn danh mục.")]
    public int? CategoryId { get; set; }

    [Display(Name = "Ghi chú")]
    public string? Note { get; set; }

    public decimal AmountVnd { get; private set; }
    public IReadOnlyList<CategoryOptionDto> Categories { get; private set; } = [];

    public void SetCategories(IReadOnlyList<CategoryOptionDto> categories) => Categories = categories;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var input = Amount?.Trim() ?? "";
        if (!Regex.IsMatch(input, @"^(?:[0-9]+|[0-9]{1,3}(?:\.[0-9]{3})+)(?:,[0-9]+)?$") ||
            !decimal.TryParse(input, NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint,
                CultureInfo.GetCultureInfo("vi-VN"), out var amount) || amount <= 0)
        {
            yield return new ValidationResult("Số tiền phải lớn hơn 0 VND. Ví dụ 45.000.", [nameof(Amount)]);
            yield break;
        }

        AmountVnd = amount;
    }
}

public sealed record IncomeReceiptViewModel(
    Transaction Transaction,
    MonthlyTotalsDto MonthlyTotals);
