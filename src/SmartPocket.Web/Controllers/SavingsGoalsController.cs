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

        return View(await BuildViewModelAsync(userId, new SavingsGoalForm(), null, null, null, cancellationToken));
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
            return View(nameof(Index), await BuildViewModelAsync(userId, form, null, null, null, cancellationToken));
        }

        await goals.CreateAsync(userId, form.Name!, form.TargetAmountVnd, form.Deadline!.Value, cancellationToken);
        TempData["SavingsGoalSuccess"] = "Đã tạo mục tiêu tiết kiệm.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Deposit(
        [Bind(Prefix = "Deposit")] SavingsGoalDepositForm deposit, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            var amountError = ModelState["Deposit.Amount"]?.Errors.FirstOrDefault()?.ErrorMessage;
            var generalError = ModelState
                .Where(entry => entry.Key != "Deposit.Amount")
                .SelectMany(entry => entry.Value?.Errors ?? [])
                .Select(error => error.ErrorMessage)
                .FirstOrDefault();

            return View(
                nameof(Index),
                await BuildViewModelAsync(userId, new SavingsGoalForm(), deposit, amountError, generalError, cancellationToken));
        }

        var result = await goals.DepositAsync(
            userId, deposit.SavingsGoalId, deposit.AmountVnd, deposit.RequestKey!, cancellationToken);

        switch (result.Status)
        {
            case SavingsDepositStatus.Succeeded:
                TempData["SavingsGoalSuccess"] =
                    $"Đã góp {ExactDecimal.FromDecimal(deposit.AmountVnd).FormatVnd()} ₫ vào mục tiêu tiết kiệm.";
                return RedirectToAction(nameof(Index));

            case SavingsDepositStatus.DuplicateRequest:
                TempData["SavingsGoalNotice"] = result.ErrorMessage;
                return RedirectToAction(nameof(Index));

            case SavingsDepositStatus.InsufficientBalance:
            case SavingsDepositStatus.InvalidInput:
                ModelState.AddModelError("Deposit.Amount", result.ErrorMessage!);
                return View(
                    nameof(Index),
                    await BuildViewModelAsync(userId, new SavingsGoalForm(), deposit, result.ErrorMessage, null, cancellationToken));

            default:
                ModelState.AddModelError("Deposit.SavingsGoalId", result.ErrorMessage!);
                return View(
                    nameof(Index),
                    await BuildViewModelAsync(userId, new SavingsGoalForm(), deposit, null, result.ErrorMessage, cancellationToken));
        }
    }

    private async Task<SavingsGoalViewModel> BuildViewModelAsync(
        string userId,
        SavingsGoalForm form,
        SavingsGoalDepositForm? activeDeposit,
        string? depositAmountError,
        string? depositGeneralError,
        CancellationToken cancellationToken)
    {
        var goalList = await goals.ListAsync(userId, cancellationToken);
        var available = await goals.GetAvailableBalanceAsync(userId, cancellationToken);
        var requestKeys = goalList.ToDictionary(goal => goal.Id, _ => Guid.NewGuid().ToString("N"));

        return new SavingsGoalViewModel(
            form,
            goalList,
            available,
            requestKeys,
            activeDeposit,
            depositAmountError,
            depositGeneralError);
    }
}
