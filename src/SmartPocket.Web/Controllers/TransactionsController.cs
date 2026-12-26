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
    ITransactionService transactions) : Controller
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
        return expense is null ? NotFound() : View(expense);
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
        return View(viewName, model);
    }
}
