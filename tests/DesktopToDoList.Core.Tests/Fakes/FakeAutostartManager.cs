using DesktopToDoList.Core.Services;

namespace DesktopToDoList.Core.Tests.Fakes;

/// <summary>
/// 内存 fake 自启管理器：记录当前登记状态与 Enable/Disable 调用次数，
/// 供服务层测试断言「切换自启是否调用了自启接口、写/删注册表的时机」。
/// </summary>
public sealed class FakeAutostartManager : IAutostartManager
{
    private bool _enabled;
    private readonly bool _enableSucceeds;

    public FakeAutostartManager(bool initiallyEnabled = false, bool enableSucceeds = true)
    {
        _enabled = initiallyEnabled;
        _enableSucceeds = enableSucceeds;
    }

    /// <summary>Enable 被调用的次数。</summary>
    public int EnableCount { get; private set; }

    /// <summary>Disable 被调用的次数。</summary>
    public int DisableCount { get; private set; }

    public bool IsEnabled() => _enabled;

    public bool Enable()
    {
        EnableCount++;
        if (!_enableSucceeds)
        {
            return false; // 模拟拿不到路径等写入失败情形。
        }

        _enabled = true;
        return true;
    }

    public void Disable()
    {
        DisableCount++;
        _enabled = false;
    }
}
