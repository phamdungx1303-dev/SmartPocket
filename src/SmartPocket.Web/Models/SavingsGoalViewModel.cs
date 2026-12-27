using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Models;

public sealed class SavingsGoalForm : IValidatableObject
{
    [Display(Name = "Tên mục tiêu")]
    [Required(ErrorMessage = "Vui lòng nhập tên mục tiêu.")]
    public string? Name { get; set; }

    [Display(Name = "Số tiền mục tiêu (VND)")]
    [Required(ErrorMessage = "Vui lòng nhập số tiền mục tiêu.")]
    public string? TargetAmount { get; set; }

    [Display(Name = "Hạn hoàn thành")]
    [Required(ErrorMessage = "Vui lòng chọn hạn hoàn thành.")]
    [DataType(DataType.Date)]
    public DateOnly? Deadline { get; set; }

    [BindNever]
    public decimal TargetAmountVnd { get; private set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!VndAmountParser.TryParsePositive(TargetAmount, out var amount))
        {
            yield return new ValidationResult(
                "Số tiền mục tiêu phải lớn hơn 0 VND. Ví dụ 5.000.000.", [nameof(TargetAmount)]);
        }
        else
        {
            TargetAmountVnd = amount;
        }

        if (Deadline < DateOnly.FromDateTime(DateTime.Today))
        {
            yield return new ValidationResult("Hạn hoàn thành không được trước hôm nay.", [nameof(Deadline)]);
        }
    }
}

public sealed record SavingsGoalViewModel(SavingsGoalForm Form, IReadOnlyList<SavingsGoalItem> Goals);
