using DesktopToDoList.Core.Services;

namespace DesktopToDoList.Cli.Tests.Fakes;

/// <summary>
/// Cli.Tests 自己的最小 fake autostart（不引 Core.Tests，理由见 FakeStateStore.cs）。
/// </summary>
public sealed class FakeAutostartManager : IAutostartManager
{
    public int EnableCount { get; private set; }
    public int DisableCount { get; private set; }
    public bool IsEnabled() => false;
    public bool Enable() { EnableCount++; return true; }
    public void Disable() => DisableCount++;
}
