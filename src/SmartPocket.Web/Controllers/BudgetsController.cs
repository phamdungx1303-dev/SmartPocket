using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BudgetsController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    ICategoryService categories,
    IBudgetService budgets) : Controller
{
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

    [HttpGet]
    public async Task<IActionResult> Index(
        int? year,
        int? month,
        int? editCategoryId,
        CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        string? periodError = null;

        var hasBindingError =
            (ModelState.TryGetValue(nameof(year), out var yearState) && yearState.Errors.Count > 0) ||
            (ModelState.TryGetValue(nameof(month), out var monthState) && monthState.Errors.Count > 0);

        var selectedYear = year ?? today.Year;
        var selectedMonth = month ?? today.Month;

        if (hasBindingError || selectedYear is < 1 or > 9999 || selectedMonth is < 1 or > 12)
        {
            periodError = "Tháng hoặc năm không hợp lệ. Đang hiển thị tháng hiện tại.";
            ModelState.Clear();
            selectedYear = today.Year;
            selectedMonth = today.Month;
        }
        else if (ModelState.TryGetValue(nameof(editCategoryId), out var editState) && editState.Errors.Count > 0)
        {
            ModelState.Remove(nameof(editCategoryId));
            editCategoryId = null;
        }

        var expenseCategories = await categories.GetDropdownOptionsAsync(
            userId, TransactionType.Expense, cancellationToken);
        var monthlyBudgets = await budgets.GetMonthlyBudgetsAsync(
            userId, selectedYear, selectedMonth, cancellationToken);

        var isEditing = false;
        var form = BudgetFormViewModel.CreateDefault(selectedYear, selectedMonth);
        if (editCategoryId.HasValue)
        {
            var matched = monthlyBudgets.FirstOrDefault(b => b.CategoryId == editCategoryId.Value);
            if (matched is not null)
            {
                isEditing = true;
                form = BudgetFormViewModel.CreateDefault(
                    selectedYear,
                    selectedMonth,
                    matched.CategoryId,
                    matched.LimitAmount.ToString("#,##0.############################", ViCulture));
            }
        }

        var model = new BudgetsIndexViewModel
        {
            Year = selectedYear,
            Month = selectedMonth,
            Form = form,
            ExpenseCategories = expenseCategories,
            Budgets = monthlyBudgets,
            SuccessMessage = TempData["BudgetSuccess"] as string,
            PeriodError = periodError,
            IsEditing = isEditing
        };

        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Save(
        BudgetFormViewModel form,
        CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var displayYear = form.Year is >= 1 and <= 9999 ? form.Year.Value : today.Year;
        var displayMonth = form.Month is >= 1 and <= 12 ? form.Month.Value : today.Month;

        if (!ModelState.IsValid)
        {
            return View(nameof(Index), await BuildViewModelAsync(
                userId, displayYear, displayMonth, form, cancellationToken));
        }

        var result = await budgets.UpsertAsync(
            userId,
            new UpsertBudgetInput(
                form.CategoryId!.Value,
                form.Year!.Value,
                form.Month!.Value,
                form.LimitAmountVnd),
            cancellationToken);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                result.Field ?? string.Empty,
                result.ErrorMessage ?? "Không thể lưu hạn mức.");

            return View(nameof(Index), await BuildViewModelAsync(
                userId, displayYear, displayMonth, form, cancellationToken));
        }

        var monthLabel = $"{form.Month.Value:D2}/{form.Year.Value:D4}";
        TempData["BudgetSuccess"] = result.IsUpdated
            ? $"Đã cập nhật hạn mức chi cho tháng {monthLabel}."
            : $"Đã lưu hạn mức chi cho tháng {monthLabel}.";

        return RedirectToAction(nameof(Index), new { year = form.Year.Value, month = form.Month.Value });
    }

    private async Task<BudgetsIndexViewModel> BuildViewModelAsync(
        string userId,
        int year,
        int month,
        BudgetFormViewModel form,
        CancellationToken cancellationToken)
    {
        var expenseCategories = await categories.GetDropdownOptionsAsync(
            userId, TransactionType.Expense, cancellationToken);
        var monthlyBudgets = await budgets.GetMonthlyBudgetsAsync(
            userId, year, month, cancellationToken);
        var isEditing = form.CategoryId.HasValue &&
            monthlyBudgets.Any(b => b.CategoryId == form.CategoryId.Value);

        return new BudgetsIndexViewModel
        {
            Year = year,
            Month = month,
            Form = form,
            ExpenseCategories = expenseCategories,
            Budgets = monthlyBudgets,
            IsEditing = isEditing
        };
    }
}
