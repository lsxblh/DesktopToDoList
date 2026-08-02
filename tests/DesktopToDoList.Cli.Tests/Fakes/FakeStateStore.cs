using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Storage;

namespace DesktopToDoList.Cli.Tests.Fakes;

/// <summary>
/// Cli.Tests 自己的最小 fake store —— 复刻 Core.Tests 的 FakeStateStore 失败注入语义。
/// <para>
/// 为什么不引 Core.Tests 做 ProjectReference：测试项目之间互引会让 dotnet test 启动
/// 两次 testhost、Core.Tests 内部的 IClassFixture 等也会被 Cli.Tests 误食。轻量内联
/// 重复一份比开 InternalsVisibleTo / 把 fakes 搬进 Core 都简单且影响面更小。
/// </para>
/// </summary>
public sealed class FakeStateStore : IStateStore
{
    private readonly AppState _toLoad;

    public FakeStateStore(AppState? initial = null)
    {
        _toLoad = initial ?? new AppState();
    }

    public int SaveCount { get; private set; }
    public AppState? LastSaved { get; private set; }
    public Func<Exception>? ReadFailure { get; set; }
    public Func<Exception>? WriteFailure { get; set; }

    public AppState Load()
    {
        var f = ReadFailure;
        if (f is not null) throw f();
        return _toLoad;
    }

    public void Save(AppState state)
    {
        var f = WriteFailure;
        if (f is not null) throw f();
        SaveCount++;
        LastSaved = state;
    }
}
