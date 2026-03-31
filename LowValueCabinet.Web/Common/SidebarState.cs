namespace LowValueCabinet.Web.Common;

/// <summary>
/// 统一管理侧边栏桌面端/移动端状态常量与归一化逻辑。
/// </summary>
public static class SidebarState
{
    /// <summary>
    /// 桌面端侧边栏状态 Cookie 名称。
    /// </summary>
    public const string DesktopCookieName = "lvc_sidebar_desktop";

    /// <summary>
    /// 展开状态。
    /// </summary>
    public const string Expanded = "expanded";

    /// <summary>
    /// 折叠状态。
    /// </summary>
    public const string Collapsed = "collapsed";

    /// <summary>
    /// 移动端侧边栏打开状态。
    /// </summary>
    public const string MobileOpen = "open";

    /// <summary>
    /// 移动端侧边栏关闭状态。
    /// </summary>
    public const string MobileClosed = "closed";

    /// <summary>
    /// 归一化桌面端侧边栏状态。除 collapsed 外，其余值统一视为 expanded。
    /// </summary>
    public static string NormalizeDesktopState(string? state)
    {
        return string.Equals(state, Collapsed, StringComparison.OrdinalIgnoreCase)
            ? Collapsed
            : Expanded;
    }
}
