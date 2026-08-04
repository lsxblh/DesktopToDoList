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

    /// <summary>
    /// 解决时间（勾选为已解决时记下）。归档区按此降序显示——最近解决的在最上。
    /// 未解决时为 null；从归档恢复为未解决时清回 null。
    /// </summary>
    public DateTime? ResolvedAt { get; set; }

    /// <summary>
    /// 来源：GUI 手动添加（默认）或 CLI/agent 添加。GUI 不显示；CLI 据此限制删除权限。
    /// 旧数据文件无此字段 → 反序列化回 Manual。
    /// </summary>
    public ItemSource Source { get; set; } = ItemSource.Manual;
}
