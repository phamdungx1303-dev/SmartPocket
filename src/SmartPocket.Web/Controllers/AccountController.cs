using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Controllers;

[Authorize]
public sealed class AccountController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn) : Controller
{
    [AllowAnonymous, HttpGet]
    public IActionResult Register(string? returnUrl) =>
        View(new RegisterViewModel { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = new ApplicationUser { UserName = model.UserName.Trim() };
        var result = await users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                var (field, message) = error.Code switch
                {
                    "DuplicateUserName" => (nameof(model.UserName), "Tên đăng nhập đã được sử dụng."),
                    "InvalidUserName" => (nameof(model.UserName), "Chỉ dùng chữ cái không dấu, số hoặc ký tự - . _ @ +."),
                    "PasswordTooShort" => (nameof(model.Password), "Mật khẩu cần ít nhất 6 ký tự."),
                    "PasswordRequiresDigit" => (nameof(model.Password), "Mật khẩu cần có chữ số."),
                    "PasswordRequiresLower" => (nameof(model.Password), "Mật khẩu cần có chữ thường."),
                    "PasswordRequiresUpper" => (nameof(model.Password), "Mật khẩu cần có chữ hoa."),
                    "PasswordRequiresNonAlphanumeric" => (nameof(model.Password), "Mật khẩu cần có ký tự đặc biệt."),
                    _ => (string.Empty, "Không thể tạo tài khoản. Vui lòng thử lại.")
                };
                ModelState.AddModelError(field, message);
            }
            return View(model);
        }

        await signIn.SignInAsync(user, isPersistent: false);
        return RedirectAfterSignIn(model.ReturnUrl);
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl) =>
        View(new LoginViewModel { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await signIn.PasswordSignInAsync(
            model.UserName.Trim(), model.Password, isPersistent: false, lockoutOnFailure: true);
        if (result.Succeeded)
            return RedirectAfterSignIn(model.ReturnUrl);

        ModelState.AddModelError(string.Empty, "Tên đăng nhập hoặc mật khẩu không đúng. Vui lòng thử lại.");
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Profile()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        return View(model: user.UserName);
    }

    private IActionResult RedirectAfterSignIn(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Profile));
}
