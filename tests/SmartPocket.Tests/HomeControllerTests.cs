using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SmartPocket.Web.Controllers;
using SmartPocket.Web.Models;

namespace SmartPocket.Tests;

public class HomeControllerTests
{
    [Fact]
    public void Index_ReturnsSmartPocketHomeView()
    {
        var controller = new HomeController();
        var result = Assert.IsType<ViewResult>(controller.Index());
        var model = Assert.IsType<HomeViewModel>(result.Model);
        Assert.Equal("SmartPocket", model.ProductName);
        Assert.Contains("sinh viên", model.Description);
    }

    [Fact]
    public void Health_ReturnsHttp200AndLivenessStatus()
    {
        var controller = new HomeController();
        var result = Assert.IsType<OkObjectResult>(controller.Health());
        var status = Assert.IsType<HealthStatus>(result.Value);
        Assert.Equal(StatusCodes.Status200OK, result.StatusCode.GetValueOrDefault());
        Assert.Equal("SmartPocket", status.Application);
        Assert.Equal("ok", status.Status);
    }

    [Fact]
    public void Error_ReturnsRequestIdentifierForSupport()
    {
        var controller = new HomeController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { TraceIdentifier = "request-test-01" }
            }
        };
        var result = Assert.IsType<ViewResult>(controller.Error());
        var model = Assert.IsType<ErrorViewModel>(result.Model);
        Assert.True(model.ShowRequestId);
        Assert.Equal(Activity.Current?.Id ?? "request-test-01", model.RequestId);
    }
}

