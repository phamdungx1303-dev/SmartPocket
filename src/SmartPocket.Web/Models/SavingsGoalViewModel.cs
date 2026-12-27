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

public sealed class SavingsGoalDepositForm : IValidatableObject
{
    public int SavingsGoalId { get; set; }

    [Display(Name = "Số tiền góp (VND)")]
    [Required(ErrorMessage = "Vui lòng nhập số tiền góp.")]
    public string? Amount { get; set; }

    public string? RequestKey { get; set; }

    [BindNever]
    public decimal AmountVnd { get; private set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        switch (VndAmountParser.ParsePositive(Amount, out var parsed))
        {
            case VndAmountParseStatus.PrecisionOverflow:
                yield return new ValidationResult(
                    "Số tiền góp vượt quá độ chính xác hỗ trợ (tối đa 28 chữ số có nghĩa hoặc 28 chữ số thập phân).",
                    [nameof(Amount)]);
                break;

            case VndAmountParseStatus.InvalidFormat:
                yield return new ValidationResult(
                    "Số tiền góp phải lớn hơn 0 VND. Ví dụ 400.000.", [nameof(Amount)]);
                break;

            case VndAmountParseStatus.Valid:
                AmountVnd = parsed;
                break;
        }

        if (SavingsGoalId <= 0)
        {
            yield return new ValidationResult(
                "Không tìm thấy mục tiêu tiết kiệm hợp lệ.", [nameof(SavingsGoalId)]);
        }

        if (string.IsNullOrWhiteSpace(RequestKey) || RequestKey.Trim().Length > 64)
        {
            yield return new ValidationResult(
                "Mã yêu cầu góp tiền không hợp lệ. Vui lòng tải lại trang và thử lại.", [nameof(RequestKey)]);
        }
    }
}

public sealed record SavingsGoalViewModel(
    SavingsGoalForm Form,
    IReadOnlyList<SavingsGoalItem> Goals,
    ExactDecimal AvailableBalance,
    IReadOnlyDictionary<int, string> DepositRequestKeys,
    SavingsGoalDepositForm? ActiveDeposit = null,
    string? DepositAmountError = null,
    string? DepositGeneralError = null);
