namespace DesktopToDoList.Core.Model;

/// <summary>
/// 设置 (Settings)：可扩展的配置模型（见 CONTEXT.md）。
/// 首版只含开机自启；将来的设置面板复用同一模型。
/// </summary>
public sealed class Settings
{
    /// <summary>开机自启：是否随 Windows 登录自动启动。默认开启（见 CONTEXT.md、US 27）。</summary>
    public bool Autostart { get; set; } = true;

    /// <summary>
    /// 是否已就「首次写入自启项」告知过用户（US 29）。首启闸门：默认 false，
    /// 首次启动应用默认自启、写注册表并弹一次说明后置 true，此后不再告知。
    /// </summary>
    public bool AutostartInformed { get; set; }
}
