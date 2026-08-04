namespace DesktopToDoList.Core.Model;

/// <summary>
/// 条目来源：手动（GUI）添加 vs agent（CLI）添加。
/// 仅供 CLI 判定删除权限（agent 只能删自己加的条目）与输出展示，GUI 不显示此字段。
/// </summary>
public enum ItemSource
{
    /// <summary>用户本人在 GUI 里添加。</summary>
    Manual,

    /// <summary>经 CLI 由 agent/自动化工具添加。</summary>
    Agent
}
