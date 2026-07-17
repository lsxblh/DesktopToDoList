using DesktopToDoList.Core.Services;
using Microsoft.Win32;

namespace DesktopToDoList;

/// <summary>
/// 开机自启的生产实现（<see cref="IAutostartManager"/>）：写用户级注册表
/// <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c>，免管理员权限（见 CONTEXT.md、ADR 约定）。
/// 平台副作用落在 WPF 项目，Core 只持接口。
/// </summary>
public sealed class RegistryAutostartManager : IAutostartManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>注册表自启项名（Run 键下的值名）。</summary>
    private const string ValueName = "DesktopToDoList";

    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(ValueName) is not null;
    }

    public bool Enable()
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath))
        {
            return false; // 拿不到进程路径（理论上不会发生）时不写入残缺项，也不谎报成功。
        }

        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        // 路径可能含空格，加引号保证登录时能正确解析可执行文件。
        key.SetValue(ValueName, $"\"{exePath}\"");
        return true;
    }

    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
