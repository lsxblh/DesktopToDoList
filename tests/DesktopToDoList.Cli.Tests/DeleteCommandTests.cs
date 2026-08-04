using DesktopToDoList.Cli.Commands;
using DesktopToDoList.Cli.Tests.Fakes;
using DesktopToDoList.Core.Model;
using DesktopToDoList.Core.Services;
using Xunit;

namespace DesktopToDoList.Cli.Tests;

/// <summary>
/// <c>todo delete</c> 命令的边界行为覆盖（v0.1 兜底删除）。产品原则：AI 只能删
/// 自己加的（agent 来源）、未解决的条目；删除即发即删、不可逆、无交互确认。
/// 只测外部可观察：退出码 / stdout / stderr / 是否落盘。
/// </summary>
public class DeleteCommandTests
{
    private static (DeleteCommand cmd, StringWriter stdout, StringWriter stderr, FakeStateStore store, TodoService service)
        NewCommand(AppState? initial = null)
    {
        var store = new FakeStateStore(initial);
        var service = new TodoService(store, new FakeAutostartManager());
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var cmd = new DeleteCommand(service, stdout, stderr);
        return (cmd, stdout, stderr, store, service);
    }

    private static AppState StateWith(params Item[] items)
    {
        var state = new AppState();
        foreach (var item in items) state.Items.Add(item);
        return state;
    }

    // JsonStateStore 序列化 Guid 为小写 D 格式；断言回显 id 时对齐。
    private static string JsonGuid(Guid id) => id.ToString("D").ToLowerInvariant();

    [Fact]
    public void Delete_AgentOpen_ExactGuid_SuccessWritesOkAndReturnsZero()
    {
        var item = new Item { Id = Guid.NewGuid(), Text = "agent 加的", Status = ItemStatus.Open, Source = ItemSource.Agent };
        var (cmd, stdout, stderr, store, service) = NewCommand(StateWith(item));

        var exit = cmd.Handle(item.Id.ToString("D"));

        Assert.Equal(0, exit);
        Assert.Contains("\"ok\": true", stdout.ToString());
        Assert.Contains($"\"id\": \"{JsonGuid(item.Id)}\"", stdout.ToString());
        Assert.Contains("\"source\": \"agent\"", stdout.ToString());
        Assert.Empty(stderr.ToString());
        Assert.Equal(1, store.SaveCount); // 删除落盘一次
        Assert.Empty(service.OpenItems);
    }

    [Fact]
    public void Delete_AgentOpen_UniquePrefix_Success()
    {
        var target = new Item { Id = Guid.NewGuid(), Text = "target", Status = ItemStatus.Open, Source = ItemSource.Agent };
        var other = new Item { Id = Guid.NewGuid(), Text = "other", Status = ItemStatus.Open, Source = ItemSource.Agent };
        var (cmd, stdout, stderr, store, service) = NewCommand(StateWith(target, other));
        var prefix = target.Id.ToString("N")[..8];

        var exit = cmd.Handle(prefix);

        Assert.Equal(0, exit);
        Assert.Contains($"\"id\": \"{JsonGuid(target.Id)}\"", stdout.ToString());
        Assert.Empty(stderr.ToString());
        Assert.Equal(1, store.SaveCount);
        Assert.Single(service.OpenItems);
        Assert.Equal(other.Id, service.OpenItems[0].Id);
    }

    [Fact]
    public void Delete_EmptyId_WritesArgEmptyAndReturnsOne()
    {
        var (cmd, stdout, stderr, store, _) = NewCommand();

        var exit = cmd.Handle("");

        Assert.Equal(1, exit);
        Assert.Contains("\"code\": \"E_ARG_EMPTY\"", stderr.ToString());
        Assert.Empty(stdout.ToString());
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Delete_UnknownId_WritesNotFoundAndReturnsOne()
    {
        var (cmd, stdout, stderr, store, _) = NewCommand(StateWith(new Item
        {
            Id = Guid.NewGuid(), Text = "在列表里", Status = ItemStatus.Open, Source = ItemSource.Agent
        }));

        var exit = cmd.Handle(Guid.NewGuid().ToString("D"));

        Assert.Equal(1, exit);
        Assert.Contains("\"code\": \"E_ID_NOT_FOUND\"", stderr.ToString());
        Assert.Empty(stdout.ToString());
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Delete_AmbiguousPrefix_WritesAmbiguousAndReturnsOne()
    {
        var a = new Guid("AAAAAAAA-0000-0000-0000-000000000001");
        var b = new Guid("AAAAAAAA-0000-0000-0000-000000000002");
        var (cmd, stdout, stderr, store, _) = NewCommand(StateWith(
            new Item { Id = a, Text = "A", Status = ItemStatus.Open, Source = ItemSource.Agent },
            new Item { Id = b, Text = "B", Status = ItemStatus.Open, Source = ItemSource.Agent }));

        var exit = cmd.Handle("aaaa");

        Assert.Equal(1, exit);
        Assert.Contains("\"code\": \"E_ID_AMBIGUOUS\"", stderr.ToString());
        Assert.Empty(stdout.ToString());
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Delete_ResolvedAgentItem_WritesNotOpenAndReturnsOne()
    {
        // 已解决条目是用户完成的东西：即使 agent 来源也不可删。
        var item = new Item { Id = Guid.NewGuid(), Text = "已解决的", Status = ItemStatus.Resolved, Source = ItemSource.Agent };
        var (cmd, stdout, stderr, store, _) = NewCommand(StateWith(item));

        var exit = cmd.Handle(item.Id.ToString("D"));

        Assert.Equal(1, exit);
        Assert.Contains("\"code\": \"E_NOT_OPEN\"", stderr.ToString());
        Assert.Empty(stdout.ToString());
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Delete_ManualOpenItem_WritesSourceMismatchAndReturnsOne()
    {
        // 手动（GUI）添加的条目：用户亲手写的，AI 无权删。
        var item = new Item { Id = Guid.NewGuid(), Text = "手动加的", Status = ItemStatus.Open, Source = ItemSource.Manual };
        var (cmd, stdout, stderr, store, _) = NewCommand(StateWith(item));

        var exit = cmd.Handle(item.Id.ToString("D"));

        Assert.Equal(1, exit);
        Assert.Contains("\"code\": \"E_SOURCE_MISMATCH\"", stderr.ToString());
        Assert.Empty(stdout.ToString());
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Delete_ReadFailure_WritesIoReadAndReturnsTwo()
    {
        var (cmd, stdout, stderr, store, _) = NewCommand(StateWith(new Item
        {
            Id = Guid.NewGuid(), Text = "x", Status = ItemStatus.Open, Source = ItemSource.Agent
        }));
        store.ReadFailure = () => new IOException("permission denied (read)");

        var exit = cmd.Handle(Guid.NewGuid().ToString("D"));

        Assert.Equal(2, exit);
        Assert.Contains("\"code\": \"E_IO_READ\"", stderr.ToString());
        Assert.Empty(stdout.ToString());
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Delete_WriteFailure_WritesIoWriteAndReturnsTwo()
    {
        var item = new Item { Id = Guid.NewGuid(), Text = "agent 加的", Status = ItemStatus.Open, Source = ItemSource.Agent };
        var (cmd, stdout, stderr, store, _) = NewCommand(StateWith(item));
        store.WriteFailure = () => new IOException("disk full");

        var exit = cmd.Handle(item.Id.ToString("D"));

        Assert.Equal(2, exit);
        Assert.Contains("\"code\": \"E_IO_WRITE\"", stderr.ToString());
        Assert.Empty(stdout.ToString());
        Assert.Equal(0, store.SaveCount);
    }
}
