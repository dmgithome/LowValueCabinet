using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Web.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;

namespace LowValueCabinet.Tests;

public class SidebarStateTests
{
    [Theory]
    [InlineData(null, SidebarState.Expanded)]
    [InlineData("", SidebarState.Expanded)]
    [InlineData("expanded", SidebarState.Expanded)]
    [InlineData("collapsed", SidebarState.Collapsed)]
    [InlineData("COLLAPSED", SidebarState.Collapsed)]
    [InlineData("unexpected", SidebarState.Expanded)]
    public void NormalizeDesktopState_ReturnsExpectedValue(string? input, string expected)
    {
        var result = SidebarState.NormalizeDesktopState(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task OnActionExecutionAsync_CollapsedCookie_SetsSidebarDesktopStateForLayout()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;
        var filter = new LayoutDataFilter(context);
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.Cookie = $"{SidebarState.DesktopCookieName}={SidebarState.Collapsed}";

        var controller = new TestController();
        var actionContext = new ActionContext(httpContext, new RouteData(), new ControllerActionDescriptor());
        controller.ControllerContext = new ControllerContext(actionContext);

        var actionExecutingContext = new ActionExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller);

        var actionExecutedContext = new ActionExecutedContext(
            actionContext,
            new List<IFilterMetadata>(),
            controller);

        await filter.OnActionExecutionAsync(
            actionExecutingContext,
            () => Task.FromResult(actionExecutedContext));

        Assert.Equal(SidebarState.Collapsed, controller.ViewData["SidebarDesktopState"]);
        Assert.False((bool?)controller.ViewData["DebugPanelEnabled"] ?? true);
    }

    private static AppDbContext CreateDbContext(out SqliteConnection connection)
    {
        connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new AppDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    private sealed class TestController : Controller;
}
