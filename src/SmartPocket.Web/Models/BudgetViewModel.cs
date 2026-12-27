using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Models;

public sealed class BudgetFormViewModel : IValidatableObject
{
    [Display(Name = "Danh mục chi")]
    [Required(ErrorMessage = "Vui lòng chọn danh mục chi.")]
    public int? CategoryId { get; set; }

    [Display(Name = "Năm")]
    [Required(ErrorMessage = "Vui lòng nhập năm.")]
    [Range(1, 9999, ErrorMessage = "Năm phải từ 1 đến 9999.")]
    public int? Year { get; set; }

    [Display(Name = "Tháng")]
    [Required(ErrorMessage = "Vui lòng chọn tháng.")]
    [Range(1, 12, ErrorMessage = "Tháng phải từ 1 đến 12.")]
    public int? Month { get; set; }

    [Display(Name = "Hạn mức (VND)")]
    [Required(ErrorMessage = "Vui lòng nhập hạn mức.")]
    public string? LimitAmount { get; set; }

    [BindNever]
    public decimal LimitAmountVnd { get; private set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!VndAmountParser.TryParsePositive(LimitAmount, out var amount))
        {
            yield return new ValidationResult(
                "Hạn mức phải lớn hơn 0 VND. Ví dụ 1.000.000.",
                [nameof(LimitAmount)]);
            yield break;
        }

        LimitAmountVnd = amount;
    }

    public static BudgetFormViewModel CreateDefault(
        int year,
        int month,
        int? categoryId = null,
        string? limitAmount = null) => new()
    {
        Year = year,
        Month = month,
        CategoryId = categoryId,
        LimitAmount = limitAmount
    };
}

public sealed class BudgetsIndexViewModel
{
    public required int Year { get; init; }
    public required int Month { get; init; }
    public required BudgetFormViewModel Form { get; init; }
    public required IReadOnlyList<BudgetProgressItemDto> Progress { get; init; }
    public string? SuccessMessage { get; init; }
    public string? PeriodError { get; init; }
    public bool IsEditing { get; init; }

    public string MonthLabel => $"{Month:D2}/{Year:D4}";
    public int BudgetCount => Progress.Count(item => item.HasBudget);
    public string FormattedTotalLimitAmount =>
        VndAmountParser.FormatExactSum(Progress.Select(item => item.LimitAmount ?? 0m));

    public IReadOnlyList<BudgetAlertItemDto> Alerts => Progress
        .Where(item => item.HasBudget && item.AlertLevel != BudgetAlertLevel.None)
        .OrderByDescending(item => item.AlertLevel)
        .ThenBy(item => item.CategoryName)
        .ThenBy(item => item.CategoryId)
        .Select(item => new BudgetAlertItemDto(
            item.CategoryId,
            item.CategoryName,
            Year,
            Month,
            item.LimitAmount!.Value,
            item.SpentAmount,
            item.UtilizationPercent,
            item.AlertLevel)
        {
            ExactSpent = item.ExactSpent
        })
        .ToList();

    public bool HasPreviousMonth => !(Year == 1 && Month == 1);
    public bool HasNextMonth => !(Year == 9999 && Month == 12);

    public (int Year, int Month) PreviousPeriod =>
        Month == 1 ? (Year - 1, 12) : (Year, Month - 1);

    public (int Year, int Month) NextPeriod =>
        Month == 12 ? (Year + 1, 1) : (Year, Month + 1);
}
