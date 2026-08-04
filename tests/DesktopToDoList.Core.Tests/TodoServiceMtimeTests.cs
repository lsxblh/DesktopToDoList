using System.Text.Json;
using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Services;
using DesktopToDoList.Core.Storage;
using DesktopToDoList.Core.Tests.Fakes;
using Xunit;

namespace DesktopToDoList.Core.Tests;

/// <summary>
/// T3（ADR-0004）：mtime 跟踪 + <see cref="TodoService.LoadIfStale"/> 的测试。
/// mtime 依赖真实文件系统，故用真临时文件 + <see cref="File.SetLastWriteTimeUtc"/> 显式
/// 操纵时间戳，避开 NTFS 100ms 粒度下「连续两次写同一文件 mtime 相同」的竞态（ADR-0004 §5）。
/// 覆盖：无数据路径跳过 / Load 记录 mtime / 文件未变不 reload / 外部改动 reload /
/// 文件被删不抛异常 / mutation 入口检测外部改动（防覆盖）/ 首次启动无 mtime / reload 后 mtime 不变。
/// </summary>
public class TodoServiceMtimeTests : IDisposable
{
    private readonly string _dir;
    private readonly string _path;

    public TodoServiceMtimeTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"todomtime_{Guid.NewGuid():N}");
        _path = Path.Combine(_dir, "todolist.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    /// <summary>构造一个带数据文件路径的 TodoService；initial 非 null 时先落盘该状态。</summary>
    private TodoService NewRealFileService(AppState? initial = null)
    {
        if (initial is not null)
        {
            new JsonStateStore(_path).Save(initial);
        }

        return new TodoService(new JsonStateStore(_path), new FakeAutostartManager(), _path);
    }

    /// <summary>造一个含未解决条目的状态（Order 依次递增，OpenItems 即数组顺序）。</summary>
    private static AppState StateWith(params string[] texts)
    {
        var state = new AppState();
        for (var i = 0; i < texts.Length; i++)
        {
            state.Items.Add(new Item
            {
                Id = Guid.NewGuid(),
                Text = texts[i],
                Status = ItemStatus.Open,
                Order = i
            });
        }

        return state;
    }

    /// <summary>模拟外部进程（CLI）写盘：原子写 + 显式推进 mtime，保证 LoadIfStale 能判出新。</summary>
    private static void SimulateExternalWrite(string path, AppState newState)
    {
        new JsonStateStore(path).Save(newState);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(1));
    }

    private static AppState LoadFrom(string path)
        => JsonSerializer.Deserialize<AppState>(File.ReadAllText(path), CoreJson.Options) ?? new AppState();

    // ---- ADR-0004 §测试策略 ----

    [Fact]
    public void LoadIfStale_NoDataPath_ReturnsFalse()
    {
        // 测试用 fake store（无数据文件路径）：mtime 检查自动跳过，永不 reload。
        var service = new TodoService(new FakeStateStore(), new FakeAutostartManager());

        Assert.False(service.LoadIfStale());
    }

    [Fact]
    public void Load_SetsMtime()
    {
        var service = NewRealFileService(StateWith("条目"));

        service.Load();

        // 若 mtime 未被记录，LoadIfStale 会因「无记录」而 reload 返回 true——false 即证明已记录。
        Assert.False(service.LoadIfStale());
    }

    [Fact]
    public void LoadIfStale_NoFileChange_ReturnsFalse()
    {
        var service = NewRealFileService(StateWith("条目"));
        service.Load();

        Assert.False(service.LoadIfStale());
        Assert.False(service.LoadIfStale()); // 再来一次仍 false
    }

    [Fact]
    public void LoadIfStale_FileChanged_ReloadsState()
    {
        var service = NewRealFileService(StateWith("内存里的旧条目"));
        service.Load();
        Assert.Equal(new[] { "内存里的旧条目" }, service.OpenItems.Select(i => i.Text));

        SimulateExternalWrite(_path, StateWith("外部新增条目"));

        var reloaded = service.LoadIfStale();

        Assert.True(reloaded);
        Assert.Equal(new[] { "外部新增条目" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void LoadIfStale_FileDoesNotExist_ReturnsFalse()
    {
        var service = NewRealFileService(StateWith("条目"));
        service.Load();
        File.Delete(_path);

        // 文件被删：不抛异常、不 reload（保持内存 state，等待文件重建后再判）。
        Assert.False(service.LoadIfStale());
        Assert.Single(service.OpenItems);
    }

    // ---- mutation 入口检测（防覆盖 CLI 写入） ----

    [Fact]
    public void MutationMethod_DetectsExternalChange()
    {
        // GUI 场景：Load 后外部 CLI 加了「外部条目」，GUI 再 add 一条 → 保存后两者都在，未被覆盖。
        var service = NewRealFileService(StateWith("旧条目"));
        service.Load();
        SimulateExternalWrite(_path, StateWith("外部条目"));

        var item = service.AddItem("GUI 新条目");

        Assert.NotNull(item);
        Assert.Equal(new[] { "GUI 新条目", "外部条目" }, service.OpenItems.Select(i => i.Text));

        // 落盘后的文件包含外部条目 + 新条目（AddItem 前先 reload，没把外部条目冲掉）。
        var onDisk = LoadFrom(_path);
        Assert.Equal(2, onDisk.Items.Count);
        Assert.Contains(onDisk.Items, i => i.Text == "外部条目");
        Assert.Contains(onDisk.Items, i => i.Text == "GUI 新条目");
    }

    [Fact]
    public void MutationMethod_NoExternalChange_UsesInMemoryState()
    {
        // 无外部改动：LoadIfStale 返回 false，直接基于内存 state 操作，不丢内存已有条目。
        var service = NewRealFileService(StateWith("旧条目"));
        service.Load();

        service.AddItem("新增");

        Assert.Equal(new[] { "新增", "旧条目" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void UndoDelete_AfterExternalWrite_NoDuplicateAndKeepsExternal()
    {
        // 对抗审查补的场景：GUI 删除 X（即删即落盘，磁盘与内存都无 X）→ CLI 写入 Y →
        // GUI 撤销删除。UndoDelete 入口 LoadIfStale 先 reload（读到含 Y 无 X 的磁盘），
        // 再把 X 原样加回——X 不应重复（DeleteItem 即删即落盘，磁盘本无 X，reload 不会
        // 带回它）、Y 不丢。
        var service = NewRealFileService(StateWith("A", "B"));
        service.Load();
        var x = service.AddItem("X")!;
        service.DeleteItem(x.Id);
        SimulateExternalWrite(_path, StateWith("A", "B", "Y")); // CLI 加 Y

        service.UndoDelete(x);

        // X 恰好一条（不重复）、外部 Y 保留。
        var texts = service.OpenItems.Select(i => i.Text).ToList();
        Assert.Single(texts, t => t == "X");
        Assert.Contains(texts, t => t == "Y");
        // 落盘后同样无重复、含外部条目。
        var onDisk = LoadFrom(_path);
        Assert.Single(onDisk.Items, i => i.Text == "X");
        Assert.Contains(onDisk.Items, i => i.Text == "Y");
    }

    // ---- 边界：首次启动 / reload 后 mtime ----

    [Fact]
    public void LoadIfStale_FirstLoad_NoMtimeYet_Reloads()
    {
        // 首次启动构造后未 Load（无 mtime 记录）：只要文件存在就 reload 一次，保证首帧最新。
        var service = NewRealFileService(StateWith("磁盘条目"));

        var reloaded = service.LoadIfStale();

        Assert.True(reloaded);
        Assert.Equal(new[] { "磁盘条目" }, service.OpenItems.Select(i => i.Text));
    }

    [Fact]
    public void LoadIfStale_AfterReload_MtimeUnchanged_NoReload()
    {
        var service = NewRealFileService(StateWith("A"));
        service.Load();
        SimulateExternalWrite(_path, StateWith("B"));

        Assert.True(service.LoadIfStale()); // 第一次判出新并 reload
        Assert.Equal("B", Assert.Single(service.OpenItems).Text);

        // reload 后 mtime 已更新为最新：无新改动时不重复 reload。
        Assert.False(service.LoadIfStale());
        Assert.Equal("B", Assert.Single(service.OpenItems).Text);
    }
}
