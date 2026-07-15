namespace DesktopToDoList.Core.Model;

/// <summary>条目状态：未解决 / 已解决（两态，见 CONTEXT.md）。</summary>
public enum ItemStatus
{
    /// <summary>未解决 (Open)：初始状态，显示在主列表。</summary>
    Open,

    /// <summary>已解决 (Resolved)：勾选后进入归档区。</summary>
    Resolved
}
