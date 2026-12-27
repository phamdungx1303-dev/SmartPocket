using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    ITransactionService transactions) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Expenses(int? year, int? month, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        var today = DateTime.Today;
        var selectedYear = year ?? today.Year;
        var selectedMonth = month ?? today.Month;
        var invalidPeriod = !ModelState.IsValid || selectedYear is < 1 or > 9999 || selectedMonth is < 1 or > 12;
        if (invalidPeriod)
        {
            selectedYear = today.Year;
            selectedMonth = today.Month;
        }

        var expenses = await transactions.GetMonthlyExpensesAsync(
            userId, selectedYear, selectedMonth, cancellationToken);
        return View(new ExpenseChartViewModel(selectedYear, selectedMonth, invalidPeriod, expenses));
    }
}
