using DesktopToDoList.Cli.Commands;
using DesktopToDoList.Cli.Tests.Fakes;
using DesktopToDoList.Core.Services;
using Xunit;

namespace DesktopToDoList.Cli.Tests;

/// <summary>
/// T1 占位测试：断言命令类存在、构造签名与 spec 决策 13 一致，业务方法抛
/// <see cref="NotImplementedException"/>（T2 落 add / list 的真业务）。
/// 走 <see cref="FakeStateStore"/> 构造 <see cref="TodoService"/> 注入，与 T2 测试用同一 fixture。
/// </summary>
public class CommandPlaceholderTests
{
    [Fact]
    public void AddCommand_Handle_ThrowsNotImplementedUntilT2()
    {
        var service = new TodoService(new FakeStateStore(), new FakeAutostartManager());
        var cmd = new AddCommand(service);

        Assert.Throws<NotImplementedException>(() => cmd.Handle("hello"));
    }

    [Fact]
    public void ListCommand_Handle_ThrowsNotImplementedUntilT2()
    {
        var service = new TodoService(new FakeStateStore(), new FakeAutostartManager());
        var cmd = new ListCommand(service);

        Assert.Throws<NotImplementedException>(() => cmd.Handle());
    }

    [Fact]
    public void Commands_RejectNullService()
    {
        // 构造接缝保护：null service 立刻报错，避免命令类在内部偷偷 new TodoService
        // 导致测试接缝失效（spec 决策 13 / 测试接缝 = TodoService）。
        Assert.Throws<ArgumentNullException>(() => new AddCommand(null!));
        Assert.Throws<ArgumentNullException>(() => new ListCommand(null!));
    }
}
