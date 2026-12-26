using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Data;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TransactionsController(
    UserManager<ApplicationUser> users,
    ICategoryService categories,
    ApplicationDbContext database) : Controller
{
    [HttpGet]
    public async Task<IActionResult> CreateExpense(CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
            return Challenge();

        var model = new TransactionViewModel { OccurredOn = DateOnly.FromDateTime(DateTime.Today) };
        return await ExpenseFormAsync(model, userId, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> CreateExpense(TransactionViewModel model, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
            return Challenge();

        if (!ModelState.IsValid)
            return await ExpenseFormAsync(model, userId, cancellationToken);

        var category = await categories.GetOwnedCategoryAsync(
            userId, model.CategoryId!.Value, TransactionType.Expense, cancellationToken);
        if (category is null)
        {
            ModelState.AddModelError(nameof(model.CategoryId), "Danh mục chi không hợp lệ.");
            return await ExpenseFormAsync(model, userId, cancellationToken);
        }

        var expense = new Transaction
        {
            UserId = userId,
            Type = TransactionType.Expense,
            CategoryId = category.Id,
            Amount = model.AmountVnd,
            OccurredOn = model.OccurredOn!.Value,
            Note = model.Note
        };
        database.Transactions.Add(expense);
        await database.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Expense), new { id = expense.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Expense(int id, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
            return Challenge();

        var expense = await database.Transactions.AsNoTracking()
            .Include(t => t.Category)
            .SingleOrDefaultAsync(t => t.Id == id && t.UserId == userId &&
                t.Type == TransactionType.Expense, cancellationToken);
        return expense is null ? NotFound() : View(expense);
    }

    private async Task<IActionResult> ExpenseFormAsync(
        TransactionViewModel model, string userId, CancellationToken cancellationToken)
    {
        model.SetCategories(await categories.GetDropdownOptionsAsync(
            userId, TransactionType.Expense, cancellationToken));
        return View(nameof(CreateExpense), model);
    }
}
