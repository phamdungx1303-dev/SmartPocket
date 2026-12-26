using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Controllers;

[Authorize]
public sealed class CategoriesController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    ICategoryService categoryService) : Controller
{
    private const string SuccessTempDataKey = "CategorySuccess";

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        var viewModel = await BuildIndexViewModelAsync(
            userId,
            CreateCategoryViewModel.CreateDefault(),
            TempData[SuccessTempDataKey] as string,
            cancellationToken);

        return View(viewModel);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateCategoryViewModel model,
        CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        if (!ModelState.IsValid || model.Type is null)
        {
            var invalidViewModel = await BuildIndexViewModelAsync(userId, model, null, cancellationToken);
            return View(nameof(Index), invalidViewModel);
        }

        var result = await categoryService.CreateAsync(
            userId,
            new CreateCategoryInput(model.Name, model.Type.Value, model.Icon, model.Color),
            cancellationToken);

        if (!result.Succeeded)
        {
            foreach (var (field, message) in result.Errors)
            {
                ModelState.AddModelError(field, message);
            }

            var errorViewModel = await BuildIndexViewModelAsync(userId, model, null, cancellationToken);
            return View(nameof(Index), errorViewModel);
        }

        TempData[SuccessTempDataKey] = $"Đã tạo danh mục \"{result.Category!.Name}\".";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        var category = await categoryService.GetOwnedCategoryAsync(userId, id, cancellationToken: cancellationToken);
        if (category is null)
        {
            return NotFound();
        }

        return View(category);
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Options(TransactionType type, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        if (!Enum.IsDefined(type))
        {
            return BadRequest();
        }

        var options = await categoryService.GetDropdownOptionsAsync(userId, type, cancellationToken);
        return Ok(options);
    }

    private async Task<CategoriesIndexViewModel> BuildIndexViewModelAsync(
        string userId,
        CreateCategoryViewModel form,
        string? successMessage,
        CancellationToken cancellationToken)
    {
        var allCategories = await categoryService.GetUserCategoriesAsync(userId, cancellationToken: cancellationToken);

        return new CategoriesIndexViewModel
        {
            Form = form,
            ExpenseCategories = allCategories.Where(c => c.Type == TransactionType.Expense).ToList(),
            IncomeCategories = allCategories.Where(c => c.Type == TransactionType.Income).ToList(),
            SuccessMessage = successMessage
        };
    }
}
