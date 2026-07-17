namespace DesktopToDoList.Core.Services;

/// <summary>
/// 自启接口：读取/设置开机自启（见 PRD 分层、CONTEXT.md「开机自启」）。
/// 生产实现写用户级注册表 <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c>
/// （免管理员权限）；测试用内存 fake。属注入接口——区别于具体类 <c>DesktopSinker</c>。
/// </summary>
public interface IAutostartManager
{
    /// <summary>当前是否已登记开机自启（注册表中是否存在本应用的自启项）。</summary>
    bool IsEnabled();

    /// <summary>
    /// 登记开机自启：写入注册表自启项。返回是否真写入成功——拿不到可执行文件路径等
    /// 无法写入的情形返回 false，调用方据此判断是否真开启（而非仅凭意图）。
    /// </summary>
    bool Enable();

    /// <summary>取消开机自启：移除注册表自启项。</summary>
    void Disable();
}
