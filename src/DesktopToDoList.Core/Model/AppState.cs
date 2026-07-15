namespace DesktopToDoList.Core.Model;

/// <summary>
/// 应用状态聚合：一次读写的全部持久化数据（见 ADR-0002、PRD 存储契约）。
/// items[] + window{} + settings{}。
/// </summary>
public sealed class AppState
{
    /// <summary>全部条目（含未解决与已解决）。</summary>
    public List<Item> Items { get; set; } = new();

    /// <summary>窗口状态（位置、设置尺寸）。</summary>
    public WindowState Window { get; set; } = new();

    /// <summary>设置。</summary>
    public Settings Settings { get; set; } = new();
}
