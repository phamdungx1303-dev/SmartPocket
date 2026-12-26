using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Models;

public sealed class HistoryViewModel : IValidatableObject
{
    [Display(Name = "Từ ngày")]
    [DataType(DataType.Date)]
    public DateOnly? FromDate { get; set; }

    [Display(Name = "Đến ngày")]
    [DataType(DataType.Date)]
    public DateOnly? ToDate { get; set; }

    [Display(Name = "Danh mục")]
    public int? CategoryId { get; set; }

    [BindNever]
    public IReadOnlyList<Category> Categories { get; set; } = [];

    [BindNever]
    public IReadOnlyList<TransactionHistoryItem> Transactions { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FromDate > ToDate)
        {
            yield return new ValidationResult(
                "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.", [nameof(ToDate)]);
        }
    }
}
