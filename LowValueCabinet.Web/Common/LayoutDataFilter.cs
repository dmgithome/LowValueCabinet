using LowValueCabinet.Application.Common;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Web.Common;

/// <summary>
/// 为 Layout 提供全局 ViewData（如调试面板开关），
/// 避免在 _Layout.cshtml 中直接注入 DbContext。
/// </summary>
public class LayoutDataFilter : IAsyncActionFilter
{
    private readonly AppDbContext _db;

    public LayoutDataFilter(AppDbContext db)
    {
        _db = db;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var debugPanelEnabled = await _db.SystemConfigs
            .AsNoTracking()
            .Where(c => c.Key == SystemConfigKeys.UiDebugPanelEnabled)
            .Select(c => c.BoolValue)
            .FirstOrDefaultAsync() ?? false;
        var sidebarDesktopState = SidebarState.NormalizeDesktopState(
            context.HttpContext.Request.Cookies[SidebarState.DesktopCookieName]);

        if (context.Controller is Controller controller)
        {
            controller.ViewData["DebugPanelEnabled"] = debugPanelEnabled;
            controller.ViewData["SidebarDesktopState"] = sidebarDesktopState;
        }

        await next();
    }
}
