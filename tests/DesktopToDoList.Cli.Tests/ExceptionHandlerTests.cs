using System.CommandLine;
using System.CommandLine.Builder;
using System.CommandLine.IO;
using System.CommandLine.Parsing;
using DesktopToDoList.Cli;
using Xunit;

namespace DesktopToDoList.Cli.Tests;

/// <summary>
/// RootCommand 上 <c>UseExceptionHandler</c> 接管不可预期异常（spec 决策 14）。
/// 通过构造一个会抛的子命令 + 真实的 <see cref="CommandLineBuilder"/> 端到端验证：
/// 异常 → E_UNEXPECTED 到 stderr + exit 2。CLI 命令自己 catch 的 IO 异常不会到这里。
/// </summary>
public class ExceptionHandlerTests
{
    [Fact]
    public void UseExceptionHandler_UnexpectedException_WritesEUnexpectedAndExitsTwo()
    {
        var root = new RootCommand("test-root");
        var boom = new Command("boom", "故意抛异常的测试命令");
        boom.SetHandler(() => throw new InvalidOperationException("测试用的 boom"));
        root.AddCommand(boom);

        // 必须走 builder 的 parser，Command.Invoke 不会跑 builder 中间件
        // （UseExceptionHandler 等是挂在 builder / parser 上的）。
        var parser = new CommandLineBuilder(root)
            .UseExceptionHandler(CliExceptionHandler.Adapt)
            .Build();
        var console = new TestConsole();

        var exit = parser.Invoke("boom", console);

        Assert.Equal(2, exit);
        var stderr = console.Error.ToString();
        Assert.Contains("\"ok\": false", stderr);
        Assert.Contains("\"code\": \"E_UNEXPECTED\"", stderr);
        Assert.Contains("\"message\":", stderr);
        // message 里包含原异常 message，agent 调试用
        Assert.Contains("测试用的 boom", stderr);
        // stdout 必须是空的：异常路径不走成功响应
        var stdout = console.Out.ToString();
        Assert.True(string.IsNullOrEmpty(stdout), $"stdout 应为空但有内容: {stdout}");
    }

    [Fact]
    public void CliExceptionHandler_Handle_WritesExpectedShapeAndReturnsTwo()
    {
        // 直接调静态方法：测的是 JSON 输出形态 / 退出码，不依赖 CommandLineBuilder 装配。
        var stderr = new StringWriter();
        var exit = CliExceptionHandler.Handle(new InvalidOperationException("boom-direct"), stderr);

        Assert.Equal(2, exit);
        var output = stderr.ToString();
        Assert.Contains("\"ok\": false", output);
        Assert.Contains("\"code\": \"E_UNEXPECTED\"", output);
        Assert.Contains("\"message\": \"boom-direct\"", output);
    }
}
