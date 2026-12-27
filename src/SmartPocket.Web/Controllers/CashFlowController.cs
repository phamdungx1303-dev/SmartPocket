using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartPocket.Web.Models;
using SmartPocket.Web.Services;

namespace SmartPocket.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CashFlowController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    ICashFlowReportService cashFlow) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] string? fromMonth,
        [FromQuery] string? toMonth,
        CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null)
        {
            await signIn.SignOutAsync();
            return Challenge();
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var (defaultFromYear, defaultFromMonth) = MonthlyCashFlowViewModel.ShiftMonthBack(
            today.Year, today.Month, MonthlyCashFlowViewModel.DefaultRangeMonths - 1);
        var defaultFrom = MonthlyCashFlowViewModel.FormatYearMonth(defaultFromYear, defaultFromMonth);
        var defaultTo = MonthlyCashFlowViewModel.FormatYearMonth(today.Year, today.Month);

        var hasFrom = !string.IsNullOrWhiteSpace(fromMonth);
        var hasTo = !string.IsNullOrWhiteSpace(toMonth);

        if (!hasFrom && !hasTo)
        {
            var defaultReport = await cashFlow.GetMonthlyComparisonAsync(
                userId, defaultFromYear, defaultFromMonth, today.Year, today.Month, cancellationToken);

            return View(new MonthlyCashFlowViewModel
            {
                FromMonth = defaultFrom,
                ToMonth = defaultTo,
                Report = defaultReport,
                Presets = MonthlyCashFlowViewModel.BuildPresets(today.Year, today.Month, defaultFrom, defaultTo)
            });
        }

        var displayedFrom = fromMonth?.Trim() ?? string.Empty;
        var displayedTo = toMonth?.Trim() ?? string.Empty;

        string? error = null;
        int parsedFromYear = 0, parsedFromMonth = 0, parsedToYear = 0, parsedToMonth = 0;

        if (!hasFrom || !hasTo)
        {
            error = "Vui lòng chọn cả tháng bắt đầu và tháng kết thúc.";
        }
        else if (!MonthlyCashFlowViewModel.TryParseYearMonth(displayedFrom, out parsedFromYear, out parsedFromMonth)
                 || !MonthlyCashFlowViewModel.TryParseYearMonth(displayedTo, out parsedToYear, out parsedToMonth))
        {
            error = "Khoảng tháng không hợp lệ. Vui lòng chọn theo định dạng YYYY-MM.";
        }
        else if ((parsedFromYear, parsedFromMonth).CompareTo((parsedToYear, parsedToMonth)) > 0)
        {
            error = "Tháng bắt đầu phải trước hoặc bằng tháng kết thúc.";
        }
        else if (MonthlyCashFlowViewModel.CountMonthsInclusive(
                     parsedFromYear, parsedFromMonth, parsedToYear, parsedToMonth)
                 > MonthlyCashFlowViewModel.MaxRangeMonths)
        {
            error = $"Khoảng thời gian tối đa là {MonthlyCashFlowViewModel.MaxRangeMonths} tháng.";
        }

        if (error is not null)
        {
            return View(new MonthlyCashFlowViewModel
            {
                FromMonth = displayedFrom,
                ToMonth = displayedTo,
                ValidationError = error,
                Presets = MonthlyCashFlowViewModel.BuildPresets(today.Year, today.Month, displayedFrom, displayedTo)
            });
        }

        var report = await cashFlow.GetMonthlyComparisonAsync(
            userId, parsedFromYear, parsedFromMonth, parsedToYear, parsedToMonth, cancellationToken);

        return View(new MonthlyCashFlowViewModel
        {
            FromMonth = displayedFrom,
            ToMonth = displayedTo,
            Report = report,
            Presets = MonthlyCashFlowViewModel.BuildPresets(today.Year, today.Month, displayedFrom, displayedTo)
        });
    }
}
