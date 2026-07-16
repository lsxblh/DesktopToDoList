namespace DesktopToDoList.Core.Model;

/// <summary>
/// 窗口状态：挂件的位置与设置尺寸（见 CONTEXT.md / ADR-0001）。
/// 字段可空——null 表示"从未设置过"，由消费方回落到出厂默认（见 <see cref="WidgetDefaults"/>）。
/// 临时尺寸（拖右下角得到，仅本次会话有效）不在此持久化，重启即丢弃。
/// </summary>
public sealed class WindowState
{
    /// <summary>位置 X（屏幕坐标）。null = 从未定位过，交给消费方决定初始位置。</summary>
    public double? X { get; set; }

    /// <summary>位置 Y（屏幕坐标）。null = 从未定位过。</summary>
    public double? Y { get; set; }

    /// <summary>设置尺寸——宽。null = 从未在设置里改过，回落到出厂默认。</summary>
    public double? Width { get; set; }

    /// <summary>设置尺寸——高。null = 从未在设置里改过，回落到出厂默认。</summary>
    public double? Height { get; set; }
}
