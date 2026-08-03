using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Storage;

namespace DesktopToDoList.Core.Tests.Fakes;

/// <summary>
/// 内存 fake 存储：记录 Save 调用次数与最近一次保存的状态，供服务层测试断言持久化调用形态。
/// 可经构造函数预置 Load 返回值以模拟已有数据。
/// 失败注入：<see cref="ReadFailure"/> / <see cref="WriteFailure"/> 非 null 时，每次对应调用
/// 都会调用该 func 抛异常；显式置回 null 恢复。沿用「持续失败」模式（与
/// <see cref="FakeAutostartManager"/> 的 enableSucceeds 开关一致），避免 one-shot 语义模糊。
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

    /// <summary>非 null 时每次 <see cref="Load"/> 都调它抛异常；null 表示正常返回。显式置回 null 恢复。</summary>
    public Func<Exception>? ReadFailure { get; set; }

    /// <summary>非 null 时每次 <see cref="Save"/> 都调它抛异常；null 表示正常返回。显式置回 null 恢复。</summary>
    public Func<Exception>? WriteFailure { get; set; }

    public AppState Load()
    {
        var failure = ReadFailure;
        if (failure is not null)
        {
            throw failure();
        }
        return _toLoad;
    }

    public void Save(AppState state)
    {
        var failure = WriteFailure;
        if (failure is not null)
        {
            throw failure();
        }
        SaveCount++;
        LastSaved = state;
    }
}
