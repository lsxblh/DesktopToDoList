using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.IO;
using DesktopToDoList.Core.Services;

namespace DesktopToDoList.Cli.Commands;

/// <summary>
/// <c>todo add "&lt;text&gt;"</c> —— 在未解决列表顶部插入一条新条目。
/// MVP 范围内由 agent 调，业务实现在工单 2；本工单留接口与构造签名（见 spec 决策 13）。
/// </summary>
public sealed class AddCommand
{
    private readonly TodoService _service;
    private readonly TextWriter _stdout;
    private readonly TextWriter _stderr;

    public AddCommand(TodoService service, TextWriter? stdout = null, TextWriter? stderr = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _stdout = stdout ?? Console.Out;
        _stderr = stderr ?? Console.Error;
    }

    /// <summary>
    /// 处理一次 add 调用。T2 落地：调 <see cref="TodoService.AddItem"/>、序列化到 stdout
    /// 或写错误到 stderr 并返回非零退出码。本工单仅留签名。
    /// </summary>
    /// <returns>进程退出码（0 = 成功，1 = 业务参数错，2 = 基础设施错）。</returns>
    public int Handle(string text)
    {
        throw new NotImplementedException(
            "AddCommand.Handle is not implemented yet — see T2 (CLI add+list 业务实现).");
    }

    /// <summary>
    /// 装配到 <see cref="System.CommandLine"/> 的 <c>Command</c>，含 <c>text</c> 位置参数 + 帮助描述。
    /// 由 <see cref="Program"/> 在构造 RootCommand 时调用。
    /// </summary>
    public static Command Build(TodoService service)
    {
        var textArg = new Argument<string>("text")
        {
            Description = "新条目的文本内容。非空、不限长。"
        };

        var command = new Command("add", "在未解决列表顶部插入一条新条目。")
        {
            textArg
        };

        Handler.SetHandler(command, (InvocationContext context) =>
        {
            var text = context.ParseResult.GetValueForArgument(textArg) ?? string.Empty;
            var writer = new AddCommand(
                service,
                StandardStreamWriter.CreateTextWriter(context.Console.Out),
                StandardStreamWriter.CreateTextWriter(context.Console.Error));
            context.ExitCode = writer.Handle(text);
        });

        return command;
    }
}
