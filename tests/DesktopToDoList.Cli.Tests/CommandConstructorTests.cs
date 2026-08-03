using DesktopToDoList.Cli.Commands;
using DesktopToDoList.Cli.Tests.Fakes;
using DesktopToDoList.Core.Services;
using Xunit;

namespace DesktopToDoList.Cli.Tests;

/// <summary>
/// 命令类构造接缝保护（spec 决策 13 / 测试接缝 = TodoService）。
/// null service 立刻报错，避免命令类在内部偷偷 <c>new TodoService</c> 导致测试接缝失效。
/// T2 落真业务后 NotImplementedException 占位测试已删（命令不再抛 NotImplementedException）。
/// </summary>
public class CommandConstructorTests
{
    [Fact]
    public void Commands_RejectNullService()
    {
        Assert.Throws<ArgumentNullException>(() => new AddCommand(null!));
        Assert.Throws<ArgumentNullException>(() => new ListCommand(null!));
    }

    [Fact]
    public void AddCommand_DefaultsStdoutStderrToConsole()
    {
        // 构造函数不传 stdout/stderr 时必须 null-coalescing 到 Console.Out / Console.Error，
        // 不应 NRE。这是测试接缝完整性的最低要求（不传时仍能跑）。
        var service = new TodoService(new FakeStateStore(), new FakeAutostartManager());
        var cmd = new AddCommand(service);

        Assert.NotNull(cmd);
    }

    [Fact]
    public void ListCommand_DefaultsStdoutStderrToConsole()
    {
        var service = new TodoService(new FakeStateStore(), new FakeAutostartManager());
        var cmd = new ListCommand(service);

        Assert.NotNull(cmd);
    }
}
