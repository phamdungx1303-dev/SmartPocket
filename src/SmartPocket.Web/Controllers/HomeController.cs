using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Controllers;

[AllowAnonymous]
public class HomeController : Controller
{
    public IActionResult Index() =>
        View(new HomeViewModel("SmartPocket", "Quản lý tài chính cá nhân dành cho sinh viên"));

    [HttpGet("/health")]
    public IActionResult Health() =>
        Ok(new HealthStatus("SmartPocket", "ok"));

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}

