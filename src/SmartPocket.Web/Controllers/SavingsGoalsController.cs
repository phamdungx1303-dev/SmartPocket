using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SavingsGoalsController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    SavingsGoalService goals) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        return View(new SavingsGoalViewModel(new SavingsGoalForm(), await goals.ListAsync(userId, cancellationToken)));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [Bind(Prefix = "Form")] SavingsGoalForm form, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            return View(nameof(Index), new SavingsGoalViewModel(form, await goals.ListAsync(userId, cancellationToken)));
        }

        await goals.CreateAsync(userId, form.Name!, form.TargetAmountVnd, form.Deadline!.Value, cancellationToken);
        TempData["SavingsGoalSuccess"] = "Đã tạo mục tiêu tiết kiệm.";
        return RedirectToAction(nameof(Index));
    }
}
