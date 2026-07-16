namespace DesktopToDoList.Core.Model;

/// <summary>
/// 挂件出厂默认尺寸。窗口状态从未设置过尺寸时回落到此（见 CONTEXT.md「尺寸」）。
/// "设置面板"是将来的功能，首版无处修改设置尺寸，故实际总回落到这里。
/// </summary>
public static class WidgetDefaults
{
    /// <summary>出厂默认宽度。</summary>
    public const double Width = 320.0;

    /// <summary>出厂默认高度。</summary>
    public const double Height = 450.0;
}
