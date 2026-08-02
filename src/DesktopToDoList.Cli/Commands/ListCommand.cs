using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.IO;
using DesktopToDoList.Core.Services;

namespace DesktopToDoList.Cli.Commands;

/// <summary>
/// <c>todo list</c> —— 列出当前所有未解决条目，按 Order 升序（顶部在前）。
/// MVP 范围内由 agent 调，业务实现在工单 2；本工单留接口与构造签名（见 spec 决策 13）。
/// </summary>
public sealed class ListCommand
{
    private readonly TodoService _service;
    private readonly TextWriter _stdout;
    private readonly TextWriter _stderr;

    public ListCommand(TodoService service, TextWriter? stdout = null, TextWriter? stderr = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _stdout = stdout ?? Console.Out;
        _stderr = stderr ?? Console.Error;
    }

    /// <summary>
    /// 处理一次 list 调用。T2 落地：读 <see cref="TodoService.OpenItems"/>、序列化为
    /// JSON 数组到 stdout。本工单仅留签名。
    /// </summary>
    /// <returns>进程退出码（0 = 成功，2 = 基础设施错）。</returns>
    public int Handle()
    {
        throw new NotImplementedException(
            "ListCommand.Handle is not implemented yet — see T2 (CLI add+list 业务实现).");
    }

    /// <summary>
    /// 装配到 <see cref="System.CommandLine"/> 的 <c>Command</c>，由 <see cref="Program"/>
    /// 在构造 RootCommand 时调用。
    /// </summary>
    public static Command Build(TodoService service)
    {
        var command = new Command("list", "列出当前所有未解决条目（按 Order 升序）。");

        Handler.SetHandler(command, (InvocationContext context) =>
        {
            var writer = new ListCommand(
                service,
                StandardStreamWriter.CreateTextWriter(context.Console.Out),
                StandardStreamWriter.CreateTextWriter(context.Console.Error));
            context.ExitCode = writer.Handle();
        });

        return command;
    }
}
