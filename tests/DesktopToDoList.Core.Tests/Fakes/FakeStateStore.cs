using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Storage;

namespace DesktopToDoList.Core.Tests.Fakes;

/// <summary>
/// 内存 fake 存储：记录 Save 调用次数与最近一次保存的状态，供服务层测试断言持久化调用形态。
/// 可经构造函数预置 Load 返回值以模拟已有数据。
/// </summary>
public sealed class FakeStateStore : IStateStore
{
    private readonly AppState _toLoad;

    public FakeStateStore(AppState? initial = null)
    {
        _toLoad = initial ?? new AppState();
    }

    /// <summary>Save 被调用的次数。</summary>
    public int SaveCount { get; private set; }

    /// <summary>最近一次 Save 收到的状态（用于验证持久化内容）。</summary>
    public AppState? LastSaved { get; private set; }

    public AppState Load() => _toLoad;

    public void Save(AppState state)
    {
        SaveCount++;
        LastSaved = state;
    }
}
