using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TransactionsController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    ICategoryService categories,
    ITransactionService transactions,
    ITransactionCsvExportService csvExport,
    IBudgetService budgets) : Controller
{
    [HttpGet]
    public async Task<IActionResult> History(
        [FromQuery] HistoryViewModel model, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        model.Categories = await categories.GetUserCategoriesAsync(userId, cancellationToken: cancellationToken);
        if (model.CategoryId.HasValue && !model.Categories.Any(c => c.Id == model.CategoryId))
            ModelState.AddModelError(nameof(model.CategoryId), "Danh mục không hợp lệ.");

        if (ModelState.IsValid)
        {
            model.Transactions = await transactions.GetHistoryAsync(
                userId, model.FromDate, model.ToDate, model.CategoryId, cancellationToken);
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(int? year, int? month, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            return BadRequest("Tháng hoặc năm không hợp lệ.");
        }

        var today = DateTime.Today;
        var selectedYear = year ?? today.Year;
        var selectedMonth = month ?? today.Month;
        if (selectedYear is < 1 or > 9999 || selectedMonth is < 1 or > 12)
        {
            return BadRequest("Tháng hoặc năm không hợp lệ.");
        }

        var bytes = await csvExport.ExportMonthlyCsvAsync(userId, selectedYear, selectedMonth, cancellationToken);
        var fileName = $"smartpocket-giao-dich-{selectedYear:D4}-{selectedMonth:D2}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] int id, CancellationToken cancellationToken)
    {
        if (users.GetUserId(User) is not { } userId)
            return Challenge();

        var entry = await transactions.GetOwnedTransactionAsync(userId, id, cancellationToken: cancellationToken);
        if (entry is null)
            return NotFound();

        var model = new TransactionViewModel
        {
            Amount = entry.Amount.ToString("#,##0.############################", CultureInfo.GetCultureInfo("vi-VN")),
            OccurredOn = entry.OccurredOn,
            CategoryId = entry.CategoryId,
            Note = entry.Note
        };
        return await FormViewAsync(nameof(Edit), model, userId, entry.Type, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(
        [FromRoute] int id, [FromForm] TransactionViewModel model, CancellationToken cancellationToken)
    {
        if (users.GetUserId(User) is not { } userId)
            return Challenge();

        var entry = await transactions.GetOwnedTransactionAsync(userId, id, cancellationToken: cancellationToken);
        if (entry is null)
            return NotFound();

        if (!ModelState.IsValid)
            return await FormViewAsync(nameof(Edit), model, userId, entry.Type, cancellationToken);

        var input = new CreateTransactionInput(
            model.AmountVnd, model.OccurredOn!.Value, model.CategoryId!.Value, model.Note);
        if (!await transactions.UpdateAsync(userId, id, input, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.CategoryId), "Danh mục không hợp lệ.");
            return await FormViewAsync(nameof(Edit), model, userId, entry.Type, cancellationToken);
        }

        TempData["TransactionSuccess"] = "Đã cập nhật giao dịch.";
        return RedirectToAction(nameof(History));
    }

    [HttpGet]
    public async Task<IActionResult> Delete([FromRoute] int id, CancellationToken cancellationToken)
    {
        if (users.GetUserId(User) is not { } userId)
            return Challenge();

        var entry = await transactions.GetOwnedTransactionAsync(userId, id, cancellationToken: cancellationToken);
        return entry is null ? NotFound() : View(entry);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(
        [FromRoute] int id, [FromForm] bool confirm, CancellationToken cancellationToken)
    {
        if (users.GetUserId(User) is not { } userId)
            return Challenge();

        if (!confirm || !ModelState.IsValid)
            return BadRequest();

        if (!await transactions.DeleteAsync(userId, id, cancellationToken))
            return NotFound();

        TempData["TransactionSuccess"] = "Đã xóa giao dịch.";
        return RedirectToAction(nameof(History));
    }

    [HttpGet]
    public async Task<IActionResult> CreateExpense(CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        var model = new TransactionViewModel { OccurredOn = DateOnly.FromDateTime(DateTime.Today) };
        return await FormViewAsync(nameof(CreateExpense), model, userId, TransactionType.Expense, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> CreateExpense(TransactionViewModel model, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        if (!ModelState.IsValid)
            return await FormViewAsync(nameof(CreateExpense), model, userId, TransactionType.Expense, cancellationToken);

        var result = await transactions.CreateAsync(
            userId,
            TransactionType.Expense,
            new CreateTransactionInput(model.AmountVnd, model.OccurredOn!.Value, model.CategoryId!.Value, model.Note),
            cancellationToken);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(nameof(model.CategoryId), result.CategoryError!);
            return await FormViewAsync(nameof(CreateExpense), model, userId, TransactionType.Expense, cancellationToken);
        }

        return RedirectToAction(nameof(Expense), new { id = result.Transaction!.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Expense(int id, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        var expense = await transactions.GetOwnedTransactionAsync(
            userId, id, TransactionType.Expense, cancellationToken);
        if (expense is null)
            return NotFound();

        var budgetAlert = await budgets.GetCategoryAlertAsync(
            userId, expense.CategoryId, expense.OccurredOn.Year, expense.OccurredOn.Month, cancellationToken);
        return View(new ExpenseReceiptViewModel(expense, budgetAlert));
    }

    [HttpGet]
    public async Task<IActionResult> CreateIncome(CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        var model = new TransactionViewModel { OccurredOn = DateOnly.FromDateTime(DateTime.Today) };
        return await FormViewAsync(nameof(CreateIncome), model, userId, TransactionType.Income, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> CreateIncome(TransactionViewModel model, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        if (!ModelState.IsValid)
            return await FormViewAsync(nameof(CreateIncome), model, userId, TransactionType.Income, cancellationToken);

        var result = await transactions.CreateAsync(
            userId,
            TransactionType.Income,
            new CreateTransactionInput(model.AmountVnd, model.OccurredOn!.Value, model.CategoryId!.Value, model.Note),
            cancellationToken);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(nameof(model.CategoryId), result.CategoryError!);
            return await FormViewAsync(nameof(CreateIncome), model, userId, TransactionType.Income, cancellationToken);
        }

        return RedirectToAction(nameof(Income), new { id = result.Transaction!.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Income(int id, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        var income = await transactions.GetOwnedTransactionAsync(
            userId, id, TransactionType.Income, cancellationToken);
        if (income is null)
            return NotFound();

        var monthlyTotals = await transactions.GetMonthlyTotalsAsync(
            userId, income.OccurredOn.Year, income.OccurredOn.Month, cancellationToken);
        return View(new IncomeReceiptViewModel(income, monthlyTotals));
    }

    private async Task<IActionResult> FormViewAsync(
        string viewName,
        TransactionViewModel model,
        string userId,
        TransactionType type,
        CancellationToken cancellationToken)
    {
        model.SetCategories(await categories.GetDropdownOptionsAsync(userId, type, cancellationToken));
        model.Type = type;
        return View(viewName, model);
    }
}
