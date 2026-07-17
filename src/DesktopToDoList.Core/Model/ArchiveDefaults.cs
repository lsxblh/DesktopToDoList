namespace DesktopToDoList.Core.Model;

/// <summary>
/// 归档区自动清理的默认参数（见 tickets T9）。归档条目超过上限时，启动清理只保留
/// <see cref="MaxArchived"/> 条最近解决的、永久删除更旧的（不可撤销）。
/// 首版写死；将来的设置面板可把它归入 <see cref="Settings"/> 模型（见 PRD Out of Scope）。
/// </summary>
public static class ArchiveDefaults
{
    /// <summary>归档区保留的最大条数：只留最近解决的这么多条，更旧的在启动时清理。</summary>
    public const int MaxArchived = 20;
}
