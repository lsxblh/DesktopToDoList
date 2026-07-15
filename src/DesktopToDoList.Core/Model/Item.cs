namespace DesktopToDoList.Core.Model;

/// <summary>
/// 条目 (Item)：一条待办，代表一件"暂时不懂、待搞懂"的事。应用里唯一的领域实体。
/// 术语见 CONTEXT.md。
/// </summary>
public sealed class Item
{
    /// <summary>唯一标识。</summary>
    public Guid Id { get; init; }

    /// <summary>文本内容。非空、不限长。</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>状态：未解决 / 已解决。</summary>
    public ItemStatus Status { get; set; } = ItemStatus.Open;

    /// <summary>
    /// 显式次序值。未解决列表按此升序显示，值越小越靠前（顶部）。
    /// 新增插入顶部（更小的次序值），拖拽重排更新此值。
    /// </summary>
    public double Order { get; set; }
}
