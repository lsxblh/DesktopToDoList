using DesktopToDoList.Cli.Commands;
using DesktopToDoList.Cli.Tests.Fakes;
using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Services;
using DesktopToDoList.Core.Storage;
using Xunit;

namespace DesktopToDoList.Cli.Tests;

/// <summary>
/// <c>todo list</c> 命令的边界行为覆盖（spec §H / T2 acceptance）。每个测试一个断言点。
/// <para>
/// <b>注意"空数据文件"测试</b>：FakeStateStore 默认返空 state，行为上等价于磁盘文件
/// 不存在（首次跑场景，决策 8）。若想专门覆盖 JsonStateStore 的"文件不存在"分支，
/// 应用真 JsonStateStore 指 temp 路径，但行为已由 Core.Tests 覆盖（见
/// <c>JsonStateStoreTests.Load_MissingFile_ReturnsEmptyState</c>），CLI 层不重复测。
/// </para>
/// </summary>
public class ListCommandTests
{
    private static (ListCommand cmd, StringWriter stdout, StringWriter stderr, FakeStateStore store, TodoService service)
        NewCommand(AppState? initial = null)
    {
        var store = new FakeStateStore(initial);
        var service = new TodoService(store, new FakeAutostartManager());
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var cmd = new ListCommand(service, stdout, stderr);
        return (cmd, stdout, stderr, store, service);
    }

    private static AppState StateWith(params Item[] items)
    {
        return new AppState
        {
            Items = items.ToList(),
            Window = new WindowState(),
            Settings = new Settings(),
        };
    }

    [Fact]
    public void List_MultipleItems_ReturnsOkArray()
    {
        var item1 = new Item { Id = Guid.NewGuid(), Text = "first", Status = ItemStatus.Open, Order = 0 };
        var item2 = new Item { Id = Guid.NewGuid(), Text = "second", Status = ItemStatus.Open, Order = 1 };
        var item3 = new Item { Id = Guid.NewGuid(), Text = "third", Status = ItemStatus.Open, Order = 2 };
        var (cmd, stdout, stderr, _, _) = NewCommand(StateWith(item1, item2, item3));

        var exit = cmd.Handle();

        Assert.Equal(0, exit);
        var output = stdout.ToString();
        Assert.Contains("\"ok\": true", output);
        // 三条都进数组
        Assert.Contains("\"first\"", output);
        Assert.Contains("\"second\"", output);
        Assert.Contains("\"third\"", output);
        // OpenItems 升序、order 字段 lowercase
        Assert.Contains("\"order\": 0", output);
        Assert.Contains("\"order\": 1", output);
        Assert.Contains("\"order\": 2", output);
        Assert.Empty(stderr.ToString());
    }

    [Fact]
    public void List_NoDataFile_ReturnsEmptyArray()
    {
        // FakeStateStore 默认返空 AppState（无 items），行为等价于磁盘文件首次创建
        // 前 / 用户刚清空所有条目。JsonStateStore 在文件不存在时也返空 state。
        var (cmd, stdout, stderr, _, _) = NewCommand();

        var exit = cmd.Handle();

        Assert.Equal(0, exit);
        Assert.Contains("\"ok\": true", stdout.ToString());
        Assert.Contains("\"data\": []", stdout.ToString());
        Assert.Empty(stderr.ToString());
    }

    [Fact]
    public void List_CorruptedJson_ReturnsEmptyArray()
    {
        // 磁盘文件是损坏 JSON：JsonStateStore 降级为空 state（ADR-0002 承诺），
        // TodoService.Load 拿到空 state，OpenItems 返空，CLI 透传为 data:[]。
        // 数据完整性怎么告知 agent 留 T3 ADR 拍（决策 3 / haiku 审查遗留）。
        var tempPath = Path.Combine(Path.GetTempPath(), $"todolist-corrupt-{Guid.NewGuid():N}.json");
        File.WriteAllText(tempPath, "{ this is not valid json");
        try
        {
            var store = new JsonStateStore(tempPath);
            var service = new TodoService(store, new FakeAutostartManager());
            var stdout = new StringWriter();
            var stderr = new StringWriter();
            var cmd = new ListCommand(service, stdout, stderr);

            var exit = cmd.Handle();

            Assert.Equal(0, exit);
            Assert.Contains("\"ok\": true", stdout.ToString());
            Assert.Contains("\"data\": []", stdout.ToString());
            Assert.Empty(stderr.ToString());
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    [Fact]
    public void List_ReadFailure_WritesIoReadAndReturnsTwo()
    {
        // 读盘失败（FakeStateStore.ReadFailure 抛）应被映射为 E_IO_READ + exit 2。
        var (cmd, stdout, stderr, store, _) = NewCommand();
        store.ReadFailure = () => new IOException("permission denied");

        var exit = cmd.Handle();

        Assert.Equal(2, exit);
        Assert.Contains("\"code\": \"E_IO_READ\"", stderr.ToString());
        Assert.Contains("permission denied", stderr.ToString());
        Assert.Empty(stdout.ToString());
    }
}
